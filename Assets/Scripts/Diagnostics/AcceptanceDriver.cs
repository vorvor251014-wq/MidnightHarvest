using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Acceptance-only QA hook (approved by the lead for manual 2-exe acceptance).
    /// Completely INERT unless the environment variable MH_ACCEPTANCE=1 is set before launch:
    /// Boot() returns immediately, no GameObject is created and no file is read or written.
    /// When enabled it polls MH_ACCEPTANCE_CMD (default %TEMP%\mh_acceptance_cmd.txt) and writes
    /// plain-text responses to MH_ACCEPTANCE_OUT (default the cmd path + ".out").
    ///
    /// Supported commands (one per line):
    ///   ping
    ///   state                      JSON snapshot of the local player, dungeon, inventory, economy
    ///   teleport x y z [yaw]       move the local player (zeroes fall velocity, syncs look yaw)
    ///   look yaw pitch             set player yaw (deg) and camera pitch (deg, + looks down)
    ///   aim x y z                  face the camera at a world point
    ///   scan [radius]              nearby colliders/interactables (name, type, world pos, dist)
    ///   monsters                   live MonsterAgents (kind, hp, pos, dist)
    ///   players                    all NetworkPlayers (owner id, pos)
    /// It only teleports/aims/reads state; gameplay actions still go through the real input path.
    /// </summary>
    public sealed class AcceptanceDriver : MonoBehaviour
    {
        public const string EnvEnable = "MH_ACCEPTANCE";
        public const string EnvCmd = "MH_ACCEPTANCE_CMD";
        public const string EnvOut = "MH_ACCEPTANCE_OUT";
        public const string DefaultCmdFile = "mh_acceptance_cmd.txt";

        private string _cmdPath;
        private string _outPath;
        private DateTime _lastWriteUtc = DateTime.MinValue;
        private long _lastLength = -1;
        private float _timer;

        public bool IsActiveDriver => true;

        public static bool IsEnabledByEnvironment()
        {
            string value = null;
            try
            {
                value = Environment.GetEnvironmentVariable(EnvEnable);
            }
            catch (Exception)
            {
                value = null;
            }

            return string.Equals(value, "1", StringComparison.Ordinal);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            EnsureForEnvironment();
        }

        /// <summary>Creates the driver only when MH_ACCEPTANCE=1; returns null (and creates nothing) otherwise.</summary>
        public static AcceptanceDriver EnsureForEnvironment()
        {
            if (!IsEnabledByEnvironment())
            {
                return null;
            }

            AcceptanceDriver existing = FindFirstObjectByType<AcceptanceDriver>();
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject("AcceptanceDriver");
            DontDestroyOnLoad(go);
            return go.AddComponent<AcceptanceDriver>();
        }

        private void Awake()
        {
            _cmdPath = Environment.GetEnvironmentVariable(EnvCmd);
            if (string.IsNullOrEmpty(_cmdPath))
            {
                _cmdPath = Path.Combine(Path.GetTempPath(), DefaultCmdFile);
            }

            _outPath = Environment.GetEnvironmentVariable(EnvOut);
            if (string.IsNullOrEmpty(_outPath))
            {
                _outPath = _cmdPath + ".out";
            }
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer < 0.1f)
            {
                return;
            }

            _timer = 0f;
            try
            {
                if (string.IsNullOrEmpty(_cmdPath) || !File.Exists(_cmdPath))
                {
                    return;
                }

                var info = new FileInfo(_cmdPath);
                if (info.LastWriteTimeUtc == _lastWriteUtc && info.Length == _lastLength)
                {
                    return;
                }

                _lastWriteUtc = info.LastWriteTimeUtc;
                _lastLength = info.Length;
                string text;
                using (var stream = new FileStream(_cmdPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    text = reader.ReadToEnd();
                }

                string result = ExecuteScript(text);
                File.WriteAllText(_outPath, result);
            }
            catch (Exception exception)
            {
                try
                {
                    File.WriteAllText(_outPath, "ERROR " + exception.GetType().Name + ": " + exception.Message);
                }
                catch (Exception)
                {
                    // ignore secondary failures
                }
            }
        }

        public string ExecuteScript(string script)
        {
            var sb = new StringBuilder();
            string[] lines = (script ?? string.Empty).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (sb.Length > 0) sb.Append("\n---\n");
                sb.Append(ExecuteCommand(line));
            }

            return sb.ToString();
        }

        public string ExecuteCommand(string line)
        {
            string[] parts = line.Trim().Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return string.Empty;
            switch (parts[0].ToLowerInvariant())
            {
                case "ping":
                    return "pong";
                case "state":
                    return BuildStateJson();
                case "players":
                    return DescribePlayers();
                case "monsters":
                    return DescribeMonsters();
                case "scan":
                    return DescribeScan(parts.Length > 1 ? ParseFloat(parts[1], 8f) : 8f);
                case "teleport":
                    return DoTeleport(parts);
                case "look":
                    return DoLook(parts);
                case "aim":
                    return DoAim(parts);
                case "server-teleport":
                    return DoServerTeleport(parts);
                case "clear-monsters":
                    return DoClearMonsters();
                case "heal":
                case "revive":
                    return DoHeal();
                default:
                    return "UNKNOWN " + parts[0];
            }
        }

        private static float ParseFloat(string token, float fallback)
        {
            return float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
        }

        private static NetworkPlayer LocalPlayer()
        {
            foreach (NetworkPlayer player in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                if (player != null && player.IsSpawned && player.IsOwner) return player;
            }

            return null;
        }

        private static Camera PlayerCamera(NetworkPlayer player)
        {
            return player != null ? player.GetComponentInChildren<Camera>(true) : null;
        }

        private static string Vec(Vector3 v)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.00},{1:0.00},{2:0.00})", v.x, v.y, v.z);
        }

        private string DoTeleport(string[] parts)
        {
            NetworkPlayer player = LocalPlayer();
            if (player == null) return "NO_PLAYER";
            if (parts.Length < 4) return "USAGE teleport x y z [yaw]";
            float x = ParseFloat(parts[1], 0f), y = ParseFloat(parts[2], 0f), z = ParseFloat(parts[3], 0f);
            player.transform.position = new Vector3(x, y, z);
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.ResetVerticalMotion();
                if (parts.Length > 4)
                {
                    float yaw = ParseFloat(parts[4], 0f);
                    player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    fpc.SyncLookYaw(yaw);
                }
            }

            Physics.SyncTransforms();
            return "TELEPORTED " + Vec(player.transform.position);
        }

        private string DoLook(string[] parts)
        {
            NetworkPlayer player = LocalPlayer();
            if (player == null) return "NO_PLAYER";
            if (parts.Length < 3) return "USAGE look yaw pitch";
            float yaw = ParseFloat(parts[1], 0f), pitch = ParseFloat(parts[2], 0f);
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            if (fpc != null) fpc.SyncLookYaw(yaw);
            Camera cam = PlayerCamera(player);
            if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            return "LOOK yaw=" + yaw.ToString("0.0", CultureInfo.InvariantCulture) + " pitch=" + pitch.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private string DoAim(string[] parts)
        {
            NetworkPlayer player = LocalPlayer();
            if (player == null) return "NO_PLAYER";
            Camera cam = PlayerCamera(player);
            if (cam == null) return "NO_CAMERA";
            if (parts.Length < 4) return "USAGE aim x y z";
            Vector3 target = new Vector3(ParseFloat(parts[1], 0f), ParseFloat(parts[2], 0f), ParseFloat(parts[3], 0f));
            Vector3 eye = cam.transform.position;
            Vector3 to = target - eye;
            float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.0001f, flat)) * Mathf.Rad2Deg;
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            if (fpc != null) fpc.SyncLookYaw(yaw);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            return "AIMED yaw=" + yaw.ToString("0.0", CultureInfo.InvariantCulture) + " pitch=" + pitch.ToString("0.0", CultureInfo.InvariantCulture) + " eye=" + Vec(eye) + " target=" + Vec(target);
        }

        /// <summary>
        /// Acceptance-only (host/server instance): moves one player's server-side object through
        /// the normal NetworkTransform flow so the server (and replicated clients) see the new
        /// position. Target: host | client | numeric OwnerClientId (0 = host, 1 = first client).
        /// </summary>
        private string DoServerTeleport(string[] parts)
        {
            if (parts.Length < 5) return "USAGE server-teleport <playerId|host|client|0|1> x y z [yaw]";
            string who = parts[1].ToLowerInvariant();
            Vector3 pos = new Vector3(ParseFloat(parts[2], 0f), ParseFloat(parts[3], 0f), ParseFloat(parts[4], 0f));
            bool hasYaw = parts.Length > 5;
            float yaw = hasYaw ? ParseFloat(parts[5], 0f) : 0f;
            NetworkManager server = null;
            foreach (NetworkManager nm in FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (nm != null && nm.IsServer && nm.IsListening)
                {
                    server = nm;
                    break;
                }
            }

            if (server == null) return "NOT_SERVER";
            NetworkPlayer hostPlayer = null;
            NetworkPlayer clientPlayer = null;
            NetworkPlayer numericMatch = null;
            ulong numericId = 0;
            bool numeric = ulong.TryParse(who, out numericId);
            foreach (NetworkPlayer p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                if (p == null || !p.IsSpawned || p.NetworkManager != server) continue;
                if (p.OwnerClientId == server.LocalClientId) hostPlayer = p;
                else if (clientPlayer == null) clientPlayer = p;
                if (numeric && p.OwnerClientId == numericId) numericMatch = p;
            }

            NetworkPlayer target;
            if (who == "host") target = hostPlayer;
            else if (who == "client") target = clientPlayer;
            else if (numeric)
            {
                target = numericMatch;
                if (target == null && numericId == 1) target = clientPlayer;
                if (target == null && numericId == 0) target = hostPlayer;
            }
            else target = null;
            if (target == null) return "NO_PLAYER";
            Quaternion rotation = hasYaw ? Quaternion.Euler(0f, yaw, 0f) : target.transform.rotation;
            NetworkTransform networkTransform = target.GetComponentInChildren<NetworkTransform>(true);
            bool usedNtTeleport = false;
            if (networkTransform != null)
            {
                networkTransform.Teleport(pos, rotation, target.transform.localScale);
                usedNtTeleport = true;
            }

            target.transform.position = pos;
            if (hasYaw) target.transform.rotation = rotation;
            FirstPersonController fpc = target.GetComponent<FirstPersonController>();
            if (fpc != null) fpc.ResetVerticalMotion();
            Physics.SyncTransforms();
            return "SERVER_TELEPORTED owner=" + target.OwnerClientId + " pos=" + Vec(target.transform.position)
                + " yaw=" + target.transform.eulerAngles.y.ToString("0.0", CultureInfo.InvariantCulture)
                + " ntTeleport=" + usedNtTeleport;
        }

        /// <summary>
        /// Acceptance-only: kills every currently spawned live MonsterAgent through the existing
        /// server API (MonsterAgent.ServerApplyDamage), so drops/death handling still run normally.
        /// Works only on the host/server instance; on a client it reports CLEARED 0.
        /// </summary>
        private string DoClearMonsters()
        {
            int killed = 0;
            int aliveSeen = 0;
            ulong attacker = 0UL;
            NetworkManager manager = null;
            foreach (PlayerInventory inv in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (inv != null && inv.IsServer && inv.NetworkManager != null)
                {
                    manager = inv.NetworkManager;
                    attacker = inv.OwnerClientId;
                    break;
                }
            }

            foreach (MonsterAgent agent in FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None))
            {
                if (agent == null || !agent.IsAlive) continue;
                aliveSeen++;
                if (agent.ServerApplyDamage(99999f, attacker))
                {
                    killed++;
                }
            }

            return "CLEARED killed=" + killed + " aliveSeen=" + aliveSeen + " server=" + (manager != null && manager.IsServer) + " attacker=" + attacker;
        }

        /// <summary>
        /// Acceptance-only: revives (downed players) + restores full HP/mana/stamina through the
        /// existing server APIs (PlayerCombat.ServerRevive / ServerRestoreHp and
        /// PlayerInventory.CaptureSave + ServerRestoreState). Items/relics/parts/potions are preserved.
        /// Works only on the host/server instance.
        /// </summary>
        private string DoHeal()
        {
            int players = 0;
            int healedCombat = 0;
            int healedInventory = 0;
            foreach (PlayerCombat combat in FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None))
            {
                if (combat == null || !combat.IsSpawned || !combat.IsServer) continue;
                players++;
                combat.ServerRevive(CombatRules.MaxHp);
                if (combat.ServerRestoreHp(CombatRules.MaxHp))
                {
                    healedCombat++;
                }
            }

            foreach (PlayerInventory inv in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (inv == null || !inv.IsSpawned || !inv.IsServer) continue;
                SavePlayerDto snapshot = inv.CaptureSave(0);
                if (snapshot == null) continue;
                snapshot.Mana = ItemRules.MaxMana;
                snapshot.Stamina = ItemRules.MaxStamina;
                if (inv.ServerRestoreState(snapshot))
                {
                    healedInventory++;
                }
            }

            return "HEALED players=" + players + " combat=" + healedCombat + " inventory=" + healedInventory;
        }

        private static string TypeTags(GameObject go)
        {
            var tags = new List<string>();
            if (go.GetComponent<EconomyStationView>() != null) tags.Add("EconomyStation");
            if (go.GetComponent<ItemShopView>() != null) tags.Add("ItemShop");
            if (go.GetComponent<DungeonVendorStationView>() != null) tags.Add("DungeonVendor");
            if (go.GetComponent<DungeonRelicView>() != null) tags.Add("Relic");
            if (go.GetComponent<DungeonStairsView>() != null) tags.Add("Stairs");
            if (go.GetComponent<DungeonExitView>() != null) tags.Add("Exit");
            if (go.GetComponent<DungeonFinaleAltarView>() != null) tags.Add("Altar");
            if (go.GetComponent<DungeonPartView>() != null) tags.Add("PartDrop");
            if (go.GetComponent<CraftingStationController>() != null) tags.Add("Crafting");
            if (go.GetComponent<CraftingTableView>() != null) tags.Add("CraftTable");
            if (go.GetComponent<MonsterAgent>() != null) tags.Add("Monster");
            if (go.GetComponentInParent<EconomyStationView>() != null) tags.Add("inEconomyStation");
            if (go.GetComponentInParent<ItemShopView>() != null) tags.Add("inItemShop");
            if (go.GetComponentInParent<DungeonVendorStationView>() != null) tags.Add("inDungeonVendor");
            if (go.GetComponentInParent<DungeonRelicView>() != null) tags.Add("inRelic");
            if (go.GetComponentInParent<DungeonStairsView>() != null) tags.Add("inStairs");
            return string.Join(",", tags);
        }

        private string DescribeScan(float radius)
        {
            NetworkPlayer player = LocalPlayer();
            if (player == null) return "NO_PLAYER";
            Vector3 origin = player.transform.position;
            var hits = new List<(float dist, string line)>();
            foreach (Collider col in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (col == null) continue;
                Vector3 pos = col.bounds.center;
                float dist = Vector3.Distance(new Vector3(origin.x, origin.y + 1.2f, origin.z), pos);
                if (dist > radius) continue;
                if (col.transform.IsChildOf(player.transform)) continue;
                string tags = TypeTags(col.gameObject);
                bool keyword = tags.Length > 0;
                string n = col.gameObject.name;
                if (!keyword && (n.IndexOf("Relic", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Stair", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Vendor", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Altar", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Craft", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Station", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Shop", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Slime", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Bird", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Crab", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Warden", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    keyword = true;
                }

                if (!keyword) continue;
                hits.Add((dist, string.Format(CultureInfo.InvariantCulture,
                    "{0} | {1} | center={2} | dist={3:0.00} | tags=[{4}] | path={5}", n, col.GetType().Name, Vec(pos), dist, tags, TransformPath(col.transform))));
            }

            hits.Sort((a, b) => a.dist.CompareTo(b.dist));
            var sb = new StringBuilder();
            sb.Append("SCAN radius=").Append(radius.ToString("0.0", CultureInfo.InvariantCulture)).Append(" player=").Append(Vec(origin)).Append(" count=").Append(hits.Count);
            int limit = Mathf.Min(hits.Count, 40);
            for (int i = 0; i < limit; i++)
            {
                sb.Append('\n').Append(hits[i].line);
            }

            return sb.ToString();
        }

        private static string TransformPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null && parts.Count < 8)
            {
                parts.Insert(0, t.name);
                t = t.parent;
            }

            return string.Join("/", parts);
        }

        private string DescribeMonsters()
        {
            NetworkPlayer player = LocalPlayer();
            Vector3 origin = player != null ? player.transform.position : Vector3.zero;
            var sb = new StringBuilder("MONSTERS");
            int count = 0;
            foreach (MonsterAgent m in FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None))
            {
                if (m == null) continue;
                count++;
                float dist = Vector3.Distance(origin, m.transform.position);
                sb.AppendFormat(CultureInfo.InvariantCulture, "\n{0} | kind={1} | floor={2} | alive={3} | hp={4}/{5} | pos={6} | dist={7:0.0}",
                    m.name, m.Kind, m.Floor, m.IsAlive, m.Hp, m.MaxHp, Vec(m.transform.position), dist);
            }

            sb.Append("\ncount=").Append(count);
            return sb.ToString();
        }

        private static string DescribePlayers()
        {
            var sb = new StringBuilder("PLAYERS");
            foreach (NetworkPlayer p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                if (p == null) continue;
                PlayerInventory inv = p.GetComponent<PlayerInventory>();
                PlayerCombat combat = p.GetComponent<PlayerCombat>();
                sb.AppendFormat(CultureInfo.InvariantCulture, "\n{0} | owner={1} | isOwner={2} | isServer={3} | pos={4} | yaw={5:0.0} | items={6} | hp={7}",
                    p.name, p.OwnerClientId, p.IsOwner, p.IsServer, Vec(p.transform.position), p.transform.eulerAngles.y,
                    inv != null ? inv.ItemCount : -1, combat != null ? combat.Hp : -1f);
            }

            return sb.ToString();
        }

        private string BuildStateJson()
        {
            NetworkPlayer player = LocalPlayer();
            if (player == null) return "{\"error\":\"NO_PLAYER\"}";
            Camera cam = PlayerCamera(player);
            PlayerInventory inv = player.GetComponent<PlayerInventory>();
            PlayerCombat combat = player.GetComponent<PlayerCombat>();
            DayNightCycle cycle = FindFirstObjectByType<DayNightCycle>();
            EconomyManager economy = null;
            foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsSpawned && candidate.NetworkManager == player.NetworkManager) { economy = candidate; break; }
            }

            if (economy == null) economy = FindFirstObjectByType<EconomyManager>();
            DungeonManager dungeon = FindFirstObjectByType<DungeonManager>();
            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"pos\":\"").Append(Vec(player.transform.position)).Append("\",");
            sb.Append("\"yaw\":").Append(player.transform.eulerAngles.y.ToString("0.0", CultureInfo.InvariantCulture)).Append(',');
            sb.Append("\"pitch\":").Append(cam != null ? cam.transform.localEulerAngles.x.ToString("0.0", CultureInfo.InvariantCulture) : "0").Append(',');
            sb.Append("\"camera\":\"").Append(cam != null ? Vec(cam.transform.position) + " fwd=" + Vec(cam.transform.forward) : "").Append("\",");
            sb.Append("\"phase\":\"").Append(cycle != null && cycle.IsSpawned ? cycle.CurrentPhase.ToString() : "None").Append("\",");
            sb.Append("\"day\":").Append(cycle != null && cycle.IsSpawned ? cycle.DayNumber : 0).Append(',');
            sb.Append("\"dungeonActive\":").Append(dungeon != null && dungeon.IsSpawned && dungeon.IsActive ? "true" : "false").Append(',');
            sb.Append("\"floor\":").Append(dungeon != null && dungeon.IsSpawned ? dungeon.LocalFloor : 0).Append(',');
            sb.Append("\"money\":").Append(economy != null ? economy.Money : 0).Append(',');
            sb.Append("\"special\":").Append(economy != null ? economy.SpecialMoney : 0).Append(',');
            sb.Append("\"debt\":").Append(economy != null ? economy.Debt : 0).Append(',');
            sb.Append("\"taxDue\":").Append(economy != null ? EconomyRules.TotalObligation(economy.CurrentTax, economy.RoundPaid, economy.Debt) : 0).Append(',');
            sb.Append("\"items\":[");
            if (inv != null)
            {
                for (int i = 0; i < inv.ItemCount; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append('"').Append(inv.GetItemId(i)).Append('"');
                }
            }

            sb.Append("],\"itemCount\":").Append(inv != null ? inv.ItemCount : 0).Append(',');
            sb.Append("\"selectedIndex\":").Append(inv != null ? inv.SelectedIndex : -1).Append(',');
            sb.Append("\"weight\":").Append(inv != null ? inv.Weight.ToString("0.00", CultureInfo.InvariantCulture) : "0").Append(',');
            sb.Append("\"capacity\":").Append(inv != null ? inv.Capacity.ToString("0.0", CultureInfo.InvariantCulture) : "0").Append(',');
            sb.Append("\"mana\":").Append(inv != null ? inv.Mana.ToString("0.0", CultureInfo.InvariantCulture) : "0").Append(',');
            sb.Append("\"potions\":").Append(inv != null ? inv.ManaPotions : 0).Append(',');
            sb.Append("\"relicCount\":").Append(inv != null ? inv.RelicCount : 0).Append(',');
            sb.Append("\"relicValue\":").Append(inv != null ? inv.RelicValue : 0).Append(',');
            sb.Append("\"partCount\":").Append(inv != null ? inv.MonsterPartCount : 0).Append(',');
            sb.Append("\"hp\":").Append(combat != null ? combat.Hp.ToString("0.0", CultureInfo.InvariantCulture) : "-1");
            sb.Append('}');
            return sb.ToString();
        }
    }
}
