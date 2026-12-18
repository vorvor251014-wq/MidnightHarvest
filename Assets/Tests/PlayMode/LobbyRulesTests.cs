using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class LobbyRulesTests
    {
        [TearDown]
        public void TearDown()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        [Test]
        public void Labels_And_Constants_MatchPinnedValues()
        {
            Assert.AreEqual(0UL, LobbyRules.HostClientId);
            Assert.AreEqual(4, LobbyRules.MaxPlayers);
            Assert.AreEqual(5, LobbyRules.VolumeChannelCount);
            Assert.AreEqual(5f, LobbyRules.GameOverAutoReturnSeconds, 0.0001f);
            Assert.AreEqual(ulong.MaxValue, LobbyRules.InvalidClientId);
            Assert.AreEqual("Create Room", LobbyRules.CreateRoomLabel);
            Assert.AreEqual("Settings", LobbyRules.SettingsLabel);
            Assert.AreEqual("Quit Game", LobbyRules.QuitLabel);
            Assert.AreEqual("Start", LobbyRules.StartLabel);
            Assert.AreEqual("Return to Lobby", LobbyRules.ReturnToLobbyLabel);
            CollectionAssert.AreEqual(new[] { "Master", "Music", "Ambience", "SFX", "UI" }, LobbyRules.VolumeLabels);
            Assert.AreEqual((byte)0, (byte)LobbyPhase.Lobby);
            Assert.AreEqual((byte)1, (byte)LobbyPhase.Playing);
            Assert.AreEqual((byte)2, (byte)LobbyPhase.GameOver);
            Assert.AreEqual((byte)0, (byte)LobbyActionResult.Ok);
            Assert.AreEqual((byte)1, (byte)LobbyActionResult.NotServer);
            Assert.AreEqual((byte)2, (byte)LobbyActionResult.NotInLobby);
            Assert.AreEqual((byte)3, (byte)LobbyActionResult.MissingManagers);
        }

        [Test]
        public void FormatPlayerLine_And_PlayerList()
        {
            Assert.AreEqual("Player 1 (Host) (You)", LobbyRules.FormatPlayerLine(0, true, true));
            Assert.AreEqual("Player 2", LobbyRules.FormatPlayerLine(1, false, false));
            Assert.AreEqual("Player 3 (You)", LobbyRules.FormatPlayerLine(2, false, true));
            Assert.AreEqual("Player 1 (Host)", LobbyRules.FormatPlayerLine(-3, true, false));

            Assert.AreEqual(LobbyRules.PlayerListEmptyText, LobbyRules.FormatPlayerList(null, 0));
            Assert.AreEqual(LobbyRules.PlayerListEmptyText, LobbyRules.FormatPlayerList(new List<ulong>(), 0));
            var ids = new List<ulong> { 0UL, 3UL };
            Assert.AreEqual("Player 1 (Host) (You)\nPlayer 2", LobbyRules.FormatPlayerList(ids, 0));
            Assert.AreEqual("Player 1 (Host)\nPlayer 2 (You)", LobbyRules.FormatPlayerList(ids, 3));
            Assert.AreEqual("Player 1 (Host)\nPlayer 2", LobbyRules.FormatPlayerList(ids, 9));
        }

        [Test]
        public void FormatLobbyStatus_GameOverTitle_And_Countdown()
        {
            Assert.AreEqual("Players: 1/4 - Press Start when everyone is ready.", LobbyRules.FormatLobbyStatus(1, true));
            Assert.AreEqual("Players: 2/4 - Waiting for host to start...", LobbyRules.FormatLobbyStatus(2, false));
            Assert.AreEqual("Players: 0/4 - Waiting for host to start...", LobbyRules.FormatLobbyStatus(-5, false));
            Assert.AreEqual("Players: 4/4 - Press Start when everyone is ready.", LobbyRules.FormatLobbyStatus(99, true));

            Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", LobbyRules.FormatGameOverTitle(GameOverReason.DebtCeiling));
            Assert.AreEqual("GAME OVER - Farm seized (tax overdue)", LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds));
            Assert.AreEqual("", LobbyRules.FormatGameOverTitle(GameOverReason.None));
            Assert.IsFalse(LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds).Contains("[R]"));

            Assert.AreEqual("Returning to Lobby in 4.9s", LobbyRules.FormatGameOverCountdown(4.94f));
            Assert.AreEqual("Returning to Lobby in 0.0s", LobbyRules.FormatGameOverCountdown(-2f));
            Assert.AreEqual("Returning to Lobby in 0.0s", LobbyRules.FormatGameOverCountdown(float.NaN));

            Assert.AreEqual("80%", LobbyRules.FormatVolumePercent(0.8f));
            Assert.AreEqual("50%", LobbyRules.FormatVolumePercent(0.5f));
            Assert.AreEqual("100%", LobbyRules.FormatVolumePercent(2f));
            Assert.AreEqual("0%", LobbyRules.FormatVolumePercent(-1f));

            Assert.AreEqual(PlayerSlots.SpawnPosition(0), LobbyRules.LobbySpawnPosition(0));
            Assert.AreEqual(PlayerSlots.SpawnPosition(2), LobbyRules.LobbySpawnPosition(2));
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).x, LobbyRules.LobbySpawnPosition(1).x, 0.0001f);
            Assert.AreEqual(PlayerSlots.SpawnRotation(0).eulerAngles.y, LobbyRules.LobbySpawnYaw(0), 0.001f);
            Assert.AreEqual(PlayerSlots.SpawnRotation(3).eulerAngles.y, LobbyRules.LobbySpawnYaw(3), 0.001f);
        }

        [Test]
        public void VolumeChannels_ReadWriteDefaults_And_KeepCountdownTickUntouched()
        {
            AudioSettingsStore.ResetAll();
            AudioSettingsStore.CountdownTickEnabled = false;
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, LobbyRules.GetChannelVolume(0), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, LobbyRules.GetChannelVolume(1), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, LobbyRules.GetChannelVolume(2), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, LobbyRules.GetChannelVolume(3), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, LobbyRules.GetChannelVolume(4), 0.0001f);
            Assert.AreEqual(0f, LobbyRules.GetChannelVolume(-1), 0.0001f);
            Assert.AreEqual(0f, LobbyRules.GetChannelVolume(5), 0.0001f);

            LobbyRules.SetChannelVolume(0, 0.25f);
            LobbyRules.SetChannelVolume(1, 1.7f);
            LobbyRules.SetChannelVolume(2, -0.5f);
            LobbyRules.SetChannelVolume(3, 0.4f);
            LobbyRules.SetChannelVolume(4, 0f);
            LobbyRules.SetChannelVolume(5, 0.9f); // out of range: ignored
            Assert.AreEqual(0.25f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(1f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(0f, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(0.4f, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsFalse(AudioSettingsStore.CountdownTickEnabled, "Volume helpers must not touch CountdownTick.");

            LobbyRules.ResetChannelVolumesToDefaults();
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey), "Reset uses setters (keys stay present), not ResetAll.");
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.UiKey));
            Assert.IsFalse(AudioSettingsStore.CountdownTickEnabled);
        }
    }
}
