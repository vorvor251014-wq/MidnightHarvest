using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure save rules/constants for Midnight Harvest (Plan 9): schema version, file names, pinned
    /// copy, sanitising of deserialised DTOs (clamps, enum checks, unknown item ids) and slot
    /// mapping helpers. No file I/O or networking state here.
    /// </summary>
    public static class SaveRules
    {
        public const int CurrentVersion = 2;
        public const int OldestSupportedVersion = 1;
        public const string FolderName = "MidnightHarvest";
        public const string SaveFileName = "save.json";
        public const string ProfileFileName = "profile.json";
        public const string CorruptFileName = "save.corrupt.json";
        public const float DefaultAutosaveDebounceSeconds = 2f;
        public const float DefaultPollIntervalSeconds = 0.5f;
        public const int MaxPlayers = LobbyRules.MaxPlayers;

        // Labels (English: LegacyRuntime.ttf has no Thai glyphs).
        public const string ContinueLabel = "Continue";
        public const string NewGameLabel = "New Game";
        public const string ContinueSummaryFormat = "Saved run: Day {0} - Round {1} - Money {2} - Tax due Day {3}";
        public const string RoyalBladeUnlockedLine = "Hidden ending unlocked: The Royal Blade";

        public static bool IsSupportedVersion(int version)
        {
            return version >= OldestSupportedVersion && version <= CurrentVersion;
        }

        public static SaveFileDto SanitizeSave(SaveFileDto raw)
        {
            if (raw == null || !IsSupportedVersion(raw.Version) || raw.Economy == null || raw.Farm == null)
            {
                return null;
            }

            return new SaveFileDto
            {
                // Old files (v1) are upgraded in memory to the current schema on load.
                Version = CurrentVersion,
                SavedAtUtc = raw.SavedAtUtc ?? string.Empty,
                DayNumber = Math.Max(1, raw.DayNumber),
                RoundNumber = Math.Max(1, raw.RoundNumber),
                Economy = SanitizeEconomy(raw.Economy),
                Farm = SanitizeFarm(raw.Farm),
                Players = SanitizePlayers(raw.Players),
            };
        }

        public static ProfileDto SanitizeProfile(ProfileDto raw)
        {
            if (raw == null || !IsSupportedVersion(raw.Version))
            {
                return new ProfileDto
                {
                    Version = CurrentVersion,
                    RoyalBladeUnlocked = false,
                    HighestDayReached = 0,
                    LastEnding = GameEnding.None,
                    LastEndingHolderNumber = 0,
                    LastEndingUtc = string.Empty,
                };
            }

            return new ProfileDto
            {
                Version = CurrentVersion,
                RoyalBladeUnlocked = raw.RoyalBladeUnlocked,
                HighestDayReached = Math.Max(0, raw.HighestDayReached),
                LastEnding = Enum.IsDefined(typeof(GameEnding), raw.LastEnding) ? raw.LastEnding : GameEnding.None,
                LastEndingHolderNumber = Math.Max(0, raw.LastEndingHolderNumber),
                LastEndingUtc = raw.LastEndingUtc ?? string.Empty,
            };
        }

        public static string FormatContinueSummary(SaveFileDto save)
        {
            if (save == null)
            {
                return string.Empty;
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                ContinueSummaryFormat,
                save.DayNumber,
                save.RoundNumber,
                save.Economy != null ? save.Economy.Money : 0,
                save.Economy != null ? save.Economy.DueDay : 0);
        }

        public static string FormatProfileLine(ProfileDto profile)
        {
            return profile != null && profile.RoyalBladeUnlocked ? RoyalBladeUnlockedLine : string.Empty;
        }

        public static SavePlayerDto FindPlayerRecord(SavePlayerDto[] players, int slot)
        {
            if (players == null)
            {
                return null;
            }

            for (int i = 0; i < players.Length; i++)
            {
                SavePlayerDto record = players[i];
                if (record != null && record.Slot == slot)
                {
                    return record;
                }
            }

            return null;
        }

        public static int ResolveSlotForClient(IReadOnlyList<ulong> sortedClientIds, ulong clientId)
        {
            if (sortedClientIds == null)
            {
                return -1;
            }

            for (int i = 0; i < sortedClientIds.Count; i++)
            {
                if (sortedClientIds[i] == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        private static SaveEconomyDto SanitizeEconomy(SaveEconomyDto raw)
        {
            return new SaveEconomyDto
            {
                Money = Math.Max(0, raw.Money),
                Debt = Math.Max(0, raw.Debt),
                SpecialMoney = Math.Max(0, raw.SpecialMoney),
                Round = Math.Max(1, raw.Round),
                DueDay = raw.DueDay >= 1 ? raw.DueDay : EconomyRules.InitialDueDay,
                RoundPaid = raw.RoundPaid,
                OverdueRounds = Math.Max(0, raw.OverdueRounds),
            };
        }

        private static SaveFarmDto SanitizeFarm(SaveFarmDto raw)
        {
            // v2 field model: a save carries UnlockedFieldCount (fields 2..11 bought with money).
            // Older saves (v1: 8/16/26-plot flat board, no UnlockedFieldCount) migrate to Field 1
            // only: the free 24-square field owning squares 0..23; the old crops in squares 0..23
            // are kept and Fields 2..11 stay locked.
            bool legacy = raw.UnlockedFieldCount <= 0;
            int maxPlots = legacy ? FarmRules.FirstFieldSquares : FarmRules.MaxPlotCount;
            var plots = new List<SavePlotDto>();
            if (raw.Plots != null)
            {
                for (int i = 0; i < raw.Plots.Length && plots.Count < maxPlots; i++)
                {
                    SavePlotDto plot = raw.Plots[i];
                    if (plot == null)
                    {
                        // Square positions are meaningful: a missing entry must not shift later crops.
                        plots.Add(new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false });
                        continue;
                    }

                    FarmPlotStage stage = Enum.IsDefined(typeof(FarmPlotStage), plot.Stage) ? plot.Stage : FarmPlotStage.Empty;
                    plots.Add(new SavePlotDto { Stage = stage, Fertilized = plot.Fertilized });
                }
            }

            int fields = legacy ? FarmRules.InitialUnlockedFieldCount : Mathf.Clamp(raw.UnlockedFieldCount, 1, FarmRules.FieldCount);
            int unlockedSquares = Mathf.Min(maxPlots, FarmRules.UnlockedSquaresForFields(fields));
            return new SaveFarmDto
            {
                SeedStock = Math.Max(0, raw.SeedStock),
                FertilizerStock = Math.Max(0, raw.FertilizerStock),
                RiceStock = Math.Max(0, raw.RiceStock),
                UnlockedFieldCount = fields,
                UnlockedPlotCount = unlockedSquares,
                Plots = plots.ToArray(),
            };
        }

        private static SavePlayerDto[] SanitizePlayers(SavePlayerDto[] raw)
        {
            var clean = new List<SavePlayerDto>();
            var usedSlots = new HashSet<int>();
            if (raw == null)
            {
                return clean.ToArray();
            }

            for (int i = 0; i < raw.Length; i++)
            {
                SavePlayerDto player = raw[i];
                if (player == null || player.Slot < 0 || player.Slot >= MaxPlayers || !usedSlots.Add(player.Slot))
                {
                    continue;
                }

                clean.Add(SanitizePlayer(player));
            }

            clean.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            return clean.ToArray();
        }

        private static SavePlayerDto SanitizePlayer(SavePlayerDto raw)
        {
            var itemIds = new List<string>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            if (raw.ItemIds != null)
            {
                for (int i = 0; i < raw.ItemIds.Count; i++)
                {
                    string id = raw.ItemIds[i];
                    if (string.IsNullOrWhiteSpace(id) || !seenIds.Add(id))
                    {
                        continue;
                    }

                    if (ItemDatabase.IndexOf(id) < 0)
                    {
                        continue;
                    }

                    itemIds.Add(id);
                }
            }

            int selectedIndex;
            if (itemIds.Count == 0 || raw.SelectedIndex < 0)
            {
                selectedIndex = -1;
            }
            else
            {
                selectedIndex = Math.Min(raw.SelectedIndex, itemIds.Count - 1);
            }

            float mana = IsFinite(raw.Mana) ? Mathf.Clamp(raw.Mana, 0f, ItemRules.MaxMana) : ItemRules.MaxMana;
            float stamina = IsFinite(raw.Stamina) ? Mathf.Clamp(raw.Stamina, 0f, ItemRules.MaxStamina) : ItemRules.MaxStamina;
            float hp = !IsFinite(raw.Hp) || raw.Hp <= 0f ? CombatRules.MaxHp : Mathf.Clamp(raw.Hp, 1f, CombatRules.MaxHp);

            var relicFloors = new List<int>();
            if (raw.RelicFloors != null)
            {
                for (int i = 0; i < raw.RelicFloors.Count; i++)
                {
                    relicFloors.Add(Mathf.Clamp(raw.RelicFloors[i], 1, DungeonRules.FloorCount));
                }
            }

            var parts = new List<SavePartDto>();
            if (raw.Parts != null)
            {
                for (int i = 0; i < raw.Parts.Count; i++)
                {
                    SavePartDto part = raw.Parts[i];
                    if (part == null || part.Kind == MonsterPartKind.None || part.Count <= 0
                        || !Enum.IsDefined(typeof(MonsterPartKind), part.Kind))
                    {
                        continue;
                    }

                    SavePartDto existing = null;
                    for (int k = 0; k < parts.Count; k++)
                    {
                        if (parts[k].Kind == part.Kind)
                        {
                            existing = parts[k];
                            break;
                        }
                    }

                    if (existing != null)
                    {
                        existing.Count = Math.Min(ushort.MaxValue, existing.Count + part.Count);
                    }
                    else
                    {
                        parts.Add(new SavePartDto { Kind = part.Kind, Count = Math.Min(ushort.MaxValue, part.Count) });
                    }
                }
            }

            return new SavePlayerDto
            {
                Slot = raw.Slot,
                ItemIds = itemIds,
                SelectedIndex = selectedIndex,
                Mana = mana,
                Stamina = stamina,
                ManaPotions = Math.Max(0, raw.ManaPotions),
                BagLevel = Mathf.Clamp(raw.BagLevel, 0, ItemRules.MaxBagLevel),
                Hp = hp,
                RelicFloors = relicFloors,
                Parts = parts,
            };
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
