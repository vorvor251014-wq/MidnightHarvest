using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure lobby rules, pinned UI copy and the mapping from the five settings rows to
    /// AudioSettingsStore (lusiO's audio contract, Plan 6.5). No networking state here.
    /// </summary>
    public static class LobbyRules
    {
        public const ulong HostClientId = 0UL;
        public const ulong InvalidClientId = ulong.MaxValue;
        public const int MaxPlayers = ConnectionApprovalPolicy.MaxPlayers;
        public const float GameOverAutoReturnSeconds = 5f;
        public const int VolumeChannelCount = 5;

        // Labels (English: LegacyRuntime.ttf has no Thai glyphs).
        public const string CreateRoomLabel = "Create Room";
        public const string JoinLabel = "Join";
        public const string LeaveLabel = "Leave";
        public const string SettingsLabel = "Settings";
        public const string QuitLabel = "Quit Game";
        // Main menu (user sketch): title banner on top, SOLO / COOP / SETTINGS / QUIT stacked on the left.
        public const string MainSoloLabel = "SOLO";
        public const string MainCoopLabel = "COOP";
        public const string MainSettingsLabel = "SETTINGS";
        public const string MainQuitLabel = "QUIT";
        public const string CoopPanelTitleText = "CO-OP";
        public const string BackLabel = "Back";
        public const string LeaveRoomLabel = "Leave Room";
        public const string SoloFailedStatus = "Could not start a solo run. Close the other game window and try again.";
        public const string StartLabel = "Start";
        public const string ReturnToLobbyLabel = "Return to Lobby";
        public const string ContinueLabel = SaveRules.ContinueLabel;
        public const string NewGameLabel = SaveRules.NewGameLabel;
        public const string MainTitleText = "MIDNIGHT HARVEST";
        public const string LobbyTitleText = "LOBBY";
        public const string SettingsTitleText = "Audio Settings";
        public const string ResetDefaultsLabel = "Reset to Defaults";
        public const string CloseLabel = "Close";
        public const string WaitingForHostText = "Waiting for host to start...";
        public const string HostReadyHintText = "Press Start when everyone is ready.";
        public const string GameOverReturningText = "Returning to Lobby...";
        public const string GameOverHostHintText = "Press Return to Lobby to continue.";
        public const string PlayerListEmptyText = "No players in room.";

        public static readonly string[] VolumeLabels = { "Master", "Music", "Ambience", "SFX", "UI" };

        public static string FormatPlayerLine(int index, bool isHost, bool isLocal)
        {
            int number = (index < 0 ? 0 : index) + 1;
            var sb = new StringBuilder();
            sb.Append("Player ");
            sb.Append(number.ToString(CultureInfo.InvariantCulture));
            if (isHost)
            {
                sb.Append(" (Host)");
            }

            if (isLocal)
            {
                sb.Append(" (You)");
            }

            return sb.ToString();
        }

        public static string FormatPlayerList(IReadOnlyList<ulong> clientIds, ulong localClientId)
        {
            if (clientIds == null || clientIds.Count == 0)
            {
                return PlayerListEmptyText;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < clientIds.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }

                ulong id = clientIds[i];
                sb.Append(FormatPlayerLine(i, id == HostClientId, id == localClientId));
            }

            return sb.ToString();
        }

        public static string FormatLobbyStatus(int playerCount, bool isHost)
        {
            int clamped = Mathf.Clamp(playerCount, 0, MaxPlayers);
            string hint = isHost ? HostReadyHintText : WaitingForHostText;
            return string.Format(CultureInfo.InvariantCulture, "Players: {0}/{1} - {2}", clamped, MaxPlayers, hint);
        }

        public static string FormatGameOverTitle(GameOverReason reason)
        {
            switch (reason)
            {
                case GameOverReason.DebtCeiling:
                    return "GAME OVER - Farm seized (debt limit reached)";
                case GameOverReason.OverdueRounds:
                    return "GAME OVER - Farm seized (tax overdue)";
                case GameOverReason.Wipe:
                    return "GAME OVER - Party wiped in the dungeon";
                default:
                    return string.Empty;
            }
        }

        public static string FormatGameOverCountdown(float secondsRemaining)
        {
            float safe = float.IsNaN(secondsRemaining) || float.IsInfinity(secondsRemaining) ? 0f : Mathf.Max(0f, secondsRemaining);
            return string.Format(CultureInfo.InvariantCulture, "Returning to Lobby in {0:0.0}s", safe);
        }

        public static string FormatVolumePercent(float value)
        {
            int percent = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        public static Vector3 LobbySpawnPosition(int index)
        {
            return DungeonRules.HomeSpawnPosition(index);
        }

        public static float LobbySpawnYaw(int index)
        {
            return DungeonRules.HomeSpawnYaw(index);
        }

        public static float GetChannelVolume(int channel)
        {
            switch (channel)
            {
                case 0:
                    return AudioSettingsStore.Master;
                case 1:
                    return AudioSettingsStore.Music;
                case 2:
                    return AudioSettingsStore.Ambience;
                case 3:
                    return AudioSettingsStore.Sfx;
                case 4:
                    return AudioSettingsStore.Ui;
                default:
                    return 0f;
            }
        }

        public static void SetChannelVolume(int channel, float value)
        {
            float clamped = Mathf.Clamp01(value);
            switch (channel)
            {
                case 0:
                    AudioSettingsStore.Master = clamped;
                    break;
                case 1:
                    AudioSettingsStore.Music = clamped;
                    break;
                case 2:
                    AudioSettingsStore.Ambience = clamped;
                    break;
                case 3:
                    AudioSettingsStore.Sfx = clamped;
                    break;
                case 4:
                    AudioSettingsStore.Ui = clamped;
                    break;
            }
        }

        public static void ResetChannelVolumesToDefaults()
        {
            AudioSettingsStore.Master = AudioSettingsStore.DefaultMaster;
            AudioSettingsStore.Music = AudioSettingsStore.DefaultMusic;
            AudioSettingsStore.Ambience = AudioSettingsStore.DefaultAmbience;
            AudioSettingsStore.Sfx = AudioSettingsStore.DefaultSfx;
            AudioSettingsStore.Ui = AudioSettingsStore.DefaultUi;
        }
    }
}
