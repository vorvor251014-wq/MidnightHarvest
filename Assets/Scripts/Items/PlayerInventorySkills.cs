using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Plan 8 server-authoritative item skills of PlayerInventory: the full area forms of Storm
    /// Staff (HarvestAll), Water Sprayer (WaterAll) and Mana Root Ring (WaterNearbyPulse) that
    /// also hit nearby friends and monsters, plus the crafted monster-skill charms (ManaSiphon,
    /// GustBurst, CompostParts). Lives in its own partial file so PlayerInventory.cs stays small.
    /// </summary>
    public sealed partial class PlayerInventory
    {
        public event Action<ulong, ItemEffectKind, int> SkillAreaApplied;

        /// <summary>Server-only stamina drain (skills hitting friends). Clamps at zero.</summary>
        public float ServerDrainStamina(float amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0f)
            {
                return 0f;
            }

            float drained = Mathf.Min(_stamina.Value, amount);
            _stamina.Value = Mathf.Max(0f, _stamina.Value - drained);
            if (drained > 0f)
            {
                _timeSinceDrain = 0f;
            }

            return drained;
        }

        private ItemActionResult ServerUseManaSiphon(ItemDefinition item)
        {
            float radius = item.Radius;
            if (radius <= 0f)
            {
                return ItemActionResult.NothingToDo;
            }

            Vector3 origin = transform.position;
            float totalDrained = 0f;
            int targets = 0;
            foreach (PlayerInventory other in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (other == null || other == this || !other.IsSpawned)
                {
                    continue;
                }

                if (!ItemRules.InSkillRadius(origin, other.transform.position, radius))
                {
                    continue;
                }

                float drained = other.ServerDrainMana(ItemRules.ManaSiphonDrain);
                if (drained <= 0f)
                {
                    continue;
                }

                totalDrained += drained;
                targets++;
            }

            if (targets == 0)
            {
                return ItemActionResult.NothingToDo;
            }

            float afterCost = Mathf.Max(0f, _mana.Value - item.ManaCost);
            _mana.Value = Mathf.Min(ItemRules.MaxMana, afterCost + ItemRules.SiphonGain(totalDrained));
            SkillAreaApplied?.Invoke(OwnerClientId, item.Effect, targets);
            return ItemActionResult.Ok;
        }

        private ItemActionResult ServerUseGustBurst(ItemDefinition item)
        {
            float radius = item.Radius;
            if (radius <= 0f)
            {
                return ItemActionResult.NothingToDo;
            }

            int affected = PushOtherPlayers(radius, ItemRules.GustPushDistance, ItemRules.GustStaminaDrain);
            if (affected == 0)
            {
                return ItemActionResult.NothingToDo;
            }

            _mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost);
            SkillAreaApplied?.Invoke(OwnerClientId, item.Effect, affected);
            return ItemActionResult.Ok;
        }

        private ItemActionResult ServerUseCompostParts(ItemDefinition item)
        {
            var bagsByKind = new int[CraftContext.PartKindCount];
            int totalBags = 0;
            for (int k = 1; k < CraftContext.PartKindCount; k++)
            {
                MonsterPartKind kind = (MonsterPartKind)k;
                int bags = CraftRules.CompostBags(kind, CountOfPart(kind));
                bagsByKind[k] = bags;
                totalBags += bags;
            }

            if (totalBags <= 0)
            {
                return ItemActionResult.NothingToDo;
            }

            FarmManager farm = EnsureFarm();
            if (farm == null)
            {
                return ItemActionResult.NoFarm;
            }

            if (!farm.IsFarmOpen)
            {
                return ItemActionResult.FarmClosed;
            }

            if (!farm.ServerAddFertilizer(totalBags))
            {
                return ItemActionResult.NoFarm;
            }

            for (int k = 1; k < CraftContext.PartKindCount; k++)
            {
                int bags = bagsByKind[k];
                if (bags <= 0)
                {
                    continue;
                }

                MonsterPartKind kind = (MonsterPartKind)k;
                ServerRemoveMonsterPart(kind, bags * CraftRules.CompostCost(kind));
            }

            _mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost);
            SkillAreaApplied?.Invoke(OwnerClientId, item.Effect, totalBags);
            return ItemActionResult.Ok;
        }

        /// <summary>Plan 8 area effects applied after a successful HarvestAll / WaterAll cast.</summary>
        private void ApplyAreaSkill(ItemEffectKind effect)
        {
            int affected = 0;
            switch (effect)
            {
                case ItemEffectKind.HarvestAll:
                    affected += PushOtherPlayers(ItemRules.StormRadius, ItemRules.StormPushDistance, ItemRules.StormPlayerStaminaDrain);
                    affected += ApplyMonsterArea(ItemRules.StormRadius, ItemRules.StormMonsterDamage, 1f, 0f);
                    break;
                case ItemEffectKind.WaterAll:
                    affected += PushOtherPlayers(ItemRules.SprayerRadius, ItemRules.SprayerPushDistance, ItemRules.SprayerPlayerStaminaDrain);
                    affected += ApplyMonsterArea(ItemRules.SprayerRadius, 0f, ItemRules.SprayerSlowMultiplier, ItemRules.SprayerSoakSeconds);
                    break;
                default:
                    return;
            }

            if (affected > 0)
            {
                SkillAreaApplied?.Invoke(OwnerClientId, effect, affected);
            }
        }

        /// <summary>Plan 8 Mana Root Ring: roots monsters and tugs friends when a pulse waters.</summary>
        private void ApplyRingRoots(ItemDefinition item)
        {
            float radius = item.Radius;
            if (radius <= 0f)
            {
                return;
            }

            int affected = ApplyMonsterArea(radius, 0f, ItemRules.RingRootMultiplier, ItemRules.RingRootSeconds);
            affected += PushOtherPlayers(radius, 0f, ItemRules.RingFriendStaminaDrain);
            if (affected > 0)
            {
                SkillAreaApplied?.Invoke(OwnerClientId, item.Effect, affected);
            }
        }

        private int PushOtherPlayers(float radius, float pushDistance, float staminaDrain)
        {
            if (radius <= 0f)
            {
                return 0;
            }

            Vector3 casterPos = transform.position;
            Vector3 casterForward = transform.forward;
            DungeonManager dungeon = FindSpawnedDungeon();
            int affected = 0;
            foreach (PlayerInventory other in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (other == null || other == this || !other.IsSpawned)
                {
                    continue;
                }

                if (dungeon != null && dungeon.IsActive
                    && dungeon.TryGetPlayer(other.OwnerClientId, out DungeonPlayerEntry entry)
                    && entry.Status == DungeonPlayerStatus.Body)
                {
                    continue;
                }

                Vector3 targetPos = other.transform.position;
                if (!ItemRules.InSkillRadius(casterPos, targetPos, radius))
                {
                    continue;
                }

                if (staminaDrain > 0f)
                {
                    other.ServerDrainStamina(staminaDrain);
                }

                if (pushDistance > 0f)
                {
                    Vector3 pushed = ItemRules.PushPosition(casterPos, casterForward, targetPos, pushDistance);
                    NetworkObject otherNetworkObject = other.NetworkObject;
                    DungeonAgent agent = otherNetworkObject != null ? otherNetworkObject.GetComponent<DungeonAgent>() : null;
                    if (agent != null && agent.IsSpawned)
                    {
                        agent.ServerTeleportTo(pushed, other.transform.eulerAngles.y);
                    }
                    else
                    {
                        other.transform.position = pushed;
                        Physics.SyncTransforms();
                    }
                }

                affected++;
            }

            return affected;
        }

        private int ApplyMonsterArea(float radius, float damage, float slowMultiplier, float slowSeconds)
        {
            if (radius <= 0f)
            {
                return 0;
            }

            Vector3 casterPos = transform.position;
            int affected = 0;
            foreach (MonsterAgent monster in FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None))
            {
                if (monster == null || !monster.IsSpawned || !monster.IsAlive)
                {
                    continue;
                }

                if (!ItemRules.InSkillRadius(casterPos, monster.transform.position, radius))
                {
                    continue;
                }

                if (slowMultiplier < 1f && slowSeconds > 0f)
                {
                    monster.ServerApplySlow(slowMultiplier, slowSeconds);
                }

                affected++;
                if (damage > 0f)
                {
                    monster.ServerApplyDamage(damage, OwnerClientId);
                }
            }

            return affected;
        }

        private DungeonManager FindSpawnedDungeon()
        {
            foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
