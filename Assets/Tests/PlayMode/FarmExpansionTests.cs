using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Field expansion (owner's 11-field design): Field 1 is free with 24 squares (4x6); Fields
    /// 2..11 are locked 4x4 fields (16 squares each) bought one field at a time with team money
    /// (120, 180, ... 660). Locked squares reject farming and open the Farm Expansion ShopWindow
    /// instead; buying a field unlocks all 16 of its squares, spends team money server-authoritatively
    /// (EconomyManager.ServerSpendMoney), is saved/restored and resets with the farm on a new round.
    /// </summary>
    public class FarmExpansionTests
    {
        private const ushort TestPort = 47891;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(int startingMoney = EconomyRules.StartingMoney, int unlockedFields = -1, bool spawnEconomy = true)
        {
            Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None),
                "Synthetic farm tests must not start a host beside a scene SaveManager that can write real saves.");
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            if (playerPrefab != null)
            {
                _manager.AddNetworkPrefab(playerPrefab);
            }

            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true, FarmRules.TemporaryDailySeedSupply, FarmRules.TemporaryDailyFertilizerSupply, unlockedFields);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            if (spawnEconomy)
            {
                _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
                _economy = _economyGo.GetComponent<EconomyManager>();
                _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
                _economyGo.GetComponent<NetworkObject>().Spawn(true);
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [Test]
        public void Rules_FieldLayout_IndexMapping_And_UnlockCosts()
        {
            Assert.AreEqual(11, FarmRules.FieldCount);
            Assert.AreEqual(24, FarmRules.FirstFieldSquares, "Field 1: 4x6 = 24 free squares.");
            Assert.AreEqual(16, FarmRules.LockedFieldSquares, "Fields 2..11: 4x4 = 16 squares each.");
            Assert.AreEqual(184, FarmRules.TotalSquareCount, "24 + 10 x 16.");
            Assert.AreEqual(1, FarmRules.InitialUnlockedFieldCount, "Only Field 1 is free.");

            // Square -> field mapping: Field 1 = 0..23, Field 2 = 24..39, ... Field 11 = 168..183.
            Assert.AreEqual(0, FarmRules.FieldIndexForSquare(0));
            Assert.AreEqual(0, FarmRules.FieldIndexForSquare(23));
            Assert.AreEqual(1, FarmRules.FieldIndexForSquare(24));
            Assert.AreEqual(1, FarmRules.FieldIndexForSquare(39));
            Assert.AreEqual(2, FarmRules.FieldIndexForSquare(40));
            Assert.AreEqual(10, FarmRules.FieldIndexForSquare(183));
            Assert.AreEqual(-1, FarmRules.FieldIndexForSquare(184));
            Assert.AreEqual(0, FarmRules.FieldStartSquare(0));
            Assert.AreEqual(24, FarmRules.FieldStartSquare(1));
            Assert.AreEqual(40, FarmRules.FieldStartSquare(2));
            Assert.AreEqual(168, FarmRules.FieldStartSquare(10));
            Assert.AreEqual(24, FarmRules.SquareCountForField(0));
            Assert.AreEqual(16, FarmRules.SquareCountForField(5));
            Assert.AreEqual(0, FarmRules.LocalSquareIndex(24));
            Assert.AreEqual(15, FarmRules.LocalSquareIndex(39));
            Assert.AreEqual(0, FarmRules.LocalSquareIndex(40));

            // Unlocked square counts per field count.
            Assert.AreEqual(24, FarmRules.UnlockedSquaresForFields(1));
            Assert.AreEqual(40, FarmRules.UnlockedSquaresForFields(2));
            Assert.AreEqual(184, FarmRules.UnlockedSquaresForFields(11));
            Assert.AreEqual(11, FarmRules.FieldsForSquareCount(184));
            Assert.AreEqual(1, FarmRules.FieldsForSquareCount(8));

            // Prices rise per field: Field 2 = 120, Field 3 = 180, ... Field 11 = 660.
            Assert.AreEqual(0, FarmRules.FieldUnlockCost(0), "Field 1 is free.");
            Assert.AreEqual(120, FarmRules.FieldUnlockCost(1));
            Assert.AreEqual(180, FarmRules.FieldUnlockCost(2));
            Assert.AreEqual(240, FarmRules.FieldUnlockCost(3));
            Assert.AreEqual(600, FarmRules.FieldUnlockCost(9));
            Assert.AreEqual(660, FarmRules.FieldUnlockCost(10));
            Assert.AreEqual(120, FarmRules.UnlockCostForFieldCount(1));
            Assert.AreEqual(180, FarmRules.UnlockCostForFieldCount(2));
            Assert.AreEqual(0, FarmRules.UnlockCostForFieldCount(11));

            // Labels use field / square vocabulary.
            Assert.AreEqual("Field 1/11", FarmRules.FieldLabel(0));
            Assert.AreEqual("Field 2/11 (16 squares)", FarmRules.FieldSquaresLabel(1));
            Assert.AreEqual("Field 1 · Square 1", FarmRules.PlotLabel(0));
            Assert.AreEqual("Field 1 · Square 24", FarmRules.PlotLabel(23));
            Assert.AreEqual("Field 2 · Square 1", FarmRules.PlotLabel(24));
            Assert.AreEqual("Field 2 · Square 16", FarmRules.PlotLabel(39));
            Assert.AreEqual("Field 11 · Square 16", FarmRules.PlotLabel(183));
            Assert.AreEqual("Buy Field 2/11 (16 squares) - 120", FarmRules.ExpansionRowLabel(1, 120));
            Assert.AreEqual("Money: 140   |   Fields 1 / 11   |   Squares 24 / 184", FarmRules.ExpansionInfoLine(140, 1, 24, 184));
        }

        [Test]
        public void Rules_ResolveLockedPrompt_DayShowsBuyNextField_NightShowsClosed()
        {
            FarmPrompt day = FarmRules.ResolveLockedPrompt(24, 1, true);
            Assert.IsTrue(day.HasTarget);
            Assert.AreEqual(24, day.PlotIndex);
            Assert.AreEqual(FarmAction.None, day.Action);
            Assert.AreEqual(FarmActionResult.PlotLocked, day.Status);
            Assert.IsFalse(day.IsActionable, "Farming actions never run on a locked field.");
            Assert.AreEqual("Field 2/11 locked — [E] Buy Field 2/11 (16 squares): 120", day.Text);

            // A square of a later field still points at the NEXT field to buy.
            FarmPrompt later = FarmRules.ResolveLockedPrompt(40, 1, true);
            Assert.AreEqual(FarmActionResult.PlotLocked, later.Status);
            Assert.AreEqual("Field 3/11 locked — next Field 2/11 (16 squares): 120", later.Text);

            FarmPrompt afterOne = FarmRules.ResolveLockedPrompt(40, 2, true);
            Assert.AreEqual("Field 3/11 locked — [E] Buy Field 3/11 (16 squares): 180", afterOne.Text);

            FarmPrompt night = FarmRules.ResolveLockedPrompt(24, 1, false);
            Assert.AreEqual(FarmActionResult.FarmClosed, night.Status);
            Assert.AreEqual("Field 2/11 locked - farm closed at night", night.Text);
            Assert.IsFalse(night.IsActionable);
            Assert.IsFalse(FarmRules.ResolveLockedPrompt(-1, 1, true).HasTarget);
        }

        [UnityTest]
        public IEnumerator Host_StartsOneFieldUnlocked_RejectsLockedFields_AndExposesNextCost()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(184, _farm.PlotCount);
            Assert.AreEqual(11, _farm.FieldCount);
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "Only Field 1 (24 squares) is free at start.");
            Assert.AreEqual(24, _farm.UnlockedPlotCount);
            Assert.AreEqual(160, _farm.LockedPlotCount, "Fields 2..11 hold 10 x 16 = 160 locked squares.");
            Assert.AreEqual(1, _farm.NextUnlockFieldIndex);
            Assert.AreEqual(24, _farm.NextUnlockPlotIndex, "First locked square is Field 2's first square.");
            Assert.AreEqual(120, _farm.NextUnlockCost);
            Assert.IsTrue(_farm.CanExpand);
            for (int i = 0; i < 184; i++)
            {
                Assert.AreEqual(i < 24, _farm.IsPlotUnlocked(i), "Square " + i + " unlock state.");
            }

            Assert.IsTrue(_farm.IsFieldUnlocked(0));
            Assert.IsFalse(_farm.IsFieldUnlocked(1));
            Assert.IsFalse(_farm.IsFieldUnlocked(10));
            Assert.IsFalse(_farm.IsPlotUnlocked(24));
            Assert.IsFalse(_farm.IsPlotUnlocked(39));
            Assert.IsFalse(_farm.IsPlotUnlocked(40));
            Assert.IsFalse(_farm.IsPlotUnlocked(183));
            Assert.IsFalse(_farm.IsPlotUnlocked(184), "Out-of-range squares are never unlocked.");

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor), "Field 1 squares farm as usual.");
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(23, actor), "The last Field 1 square is free too.");
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(23, actor), "Water the second Field 1 square.");
            Assert.AreEqual(FarmActionResult.PlotLocked, _farm.ServerInteract(24, actor), "Locked field rejects farming.");
            Assert.AreEqual(FarmActionResult.PlotLocked, _farm.ServerApplyAction(39, FarmAction.Sow, actor));
            Assert.AreEqual(FarmActionResult.PlotLocked, _farm.ServerApplyAction(183, FarmAction.Sow, actor));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(24));
            Assert.AreEqual(8, _farm.SeedStock, "A rejected locked-field action must not consume seeds (10 start - 2 sown).");
        }

        [UnityTest]
        public IEnumerator Host_UnlockNextPlot_SpendsTeamMoney_UnlocksWholeField_ServerAuthoritative()
        {
            StartHost(startingMoney: 40);
            yield return null;
            ulong actor = _manager.LocalClientId;

            // 40 < 120: rejected, nothing changes.
            Assert.AreEqual(FarmActionResult.NotEnoughMoney, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(1, _farm.UnlockedFieldCount);
            Assert.AreEqual(40, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(140, _economy.Money);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(2, _farm.UnlockedFieldCount, "Field 2 bought.");
            Assert.AreEqual(40, _farm.UnlockedPlotCount, "Buying Field 2 unlocks all 16 of its squares at once (24 + 16).");
            Assert.AreEqual(20, _economy.Money, "120 was spent from team money.");
            for (int i = 24; i < 40; i++)
            {
                Assert.IsTrue(_farm.IsPlotUnlocked(i), "Field 2 square " + i + " is usable after buying Field 2.");
            }
            Assert.IsFalse(_farm.IsPlotUnlocked(40), "Field 3 is still locked.");
            Assert.AreEqual(2, _farm.NextUnlockFieldIndex);
            Assert.AreEqual(40, _farm.NextUnlockPlotIndex);
            Assert.AreEqual(180, _farm.NextUnlockCost, "Price steps up for the next field.");

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(24, actor), "Newly unlocked field square can be farmed.");

            // 20 < 180: next field rejected.
            Assert.AreEqual(FarmActionResult.NotEnoughMoney, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(2, _farm.UnlockedFieldCount);
            Assert.AreEqual(20, _economy.Money);

            // Enough money for the remaining 9 fields: 180 + 240 + ... + 660 = 9 * (180 + 660) / 2 = 3780.
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(5000));
            Assert.AreEqual(5020, _economy.Money);
            for (int step = 0; step < 9; step++)
            {
                Assert.AreEqual(2 + step, _farm.UnlockedFieldCount);
                Assert.AreEqual(180 + step * 60, _farm.NextUnlockCost, "Price grows by 60 for each further field.");
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor));
            }
            Assert.AreEqual(11, _farm.UnlockedFieldCount);
            Assert.AreEqual(184, _farm.UnlockedPlotCount, "All 11 fields open = all 184 squares.");
            Assert.IsFalse(_farm.CanExpand);
            Assert.AreEqual(-1, _farm.NextUnlockFieldIndex);
            Assert.AreEqual(-1, _farm.NextUnlockPlotIndex);
            Assert.AreEqual(0, _farm.NextUnlockCost);
            Assert.AreEqual(5020 - 3780, _economy.Money);
            Assert.AreEqual(FarmActionResult.AllPlotsUnlocked, _farm.ServerUnlockNextPlot(actor), "All fields open: no more purchases.");
            Assert.AreEqual(5020 - 3780, _economy.Money, "No money is taken once everything is unlocked.");
            Assert.IsTrue(_farm.IsPlotUnlocked(183), "The last square of Field 11 is unlocked.");
        }

        [UnityTest]
        public IEnumerator Host_Unlock_WithoutEconomy_IsRejected()
        {
            StartHost(spawnEconomy: false);
            yield return null;
            Assert.AreEqual(FarmActionResult.NoEconomy, _farm.ServerUnlockNextPlot(_manager.LocalClientId), "Expansion needs the team economy.");
            Assert.AreEqual(1, _farm.UnlockedFieldCount);
            Assert.IsTrue(_farm.IsPlotUnlocked(0));
        }

        [UnityTest]
        public IEnumerator Host_Unlock_RejectedWhenFarmSeizedOrClosed()
        {
            StartHost(startingMoney: 500);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(1, _farm.UnlockedFieldCount);
            Assert.AreEqual(500, _economy.Money, "No money spent when the farm is closed.");
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(24, actor), "Locked field at closed farm reports farm closed.");
            Assert.IsTrue(_farm.ServerSetSeized(false));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(2, _farm.UnlockedFieldCount);
            Assert.AreEqual(380, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_SaveRestore_KeepsUnlockedFields_ResetRestoresInitialBoard()
        {
            StartHost(startingMoney: 500);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor));
            Assert.AreEqual(3, _farm.UnlockedFieldCount);
            Assert.AreEqual(56, _farm.UnlockedPlotCount, "Fields 1..3 = 24 + 16 + 16 squares.");
            _farm.ServerInteract(40, actor); // sow on the first square of the newly bought Field 3

            SaveFarmDto saved = _farm.CaptureSave();
            Assert.AreEqual(3, saved.UnlockedFieldCount, "Save snapshot stores the unlocked field count.");
            Assert.AreEqual(56, saved.UnlockedPlotCount, "Derived unlocked squares are saved too.");
            Assert.AreEqual(184, saved.Plots.Length);
            Assert.AreEqual(FarmPlotStage.Seeded, saved.Plots[40].Stage);

            // Wipe the board and restore: unlocked fields + plots come back.
            Assert.IsTrue(_farm.ServerResetFarm());
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "ServerResetFarm resets to Field 1 only (24 squares).");
            Assert.AreEqual(24, _farm.UnlockedPlotCount);
            Assert.IsFalse(_farm.IsPlotUnlocked(40));

            Assert.IsTrue(_farm.ServerRestoreState(saved));
            Assert.AreEqual(3, _farm.UnlockedFieldCount, "Restore brings the bought fields back.");
            Assert.AreEqual(56, _farm.UnlockedPlotCount);
            Assert.IsTrue(_farm.IsPlotUnlocked(40));
            Assert.IsTrue(_farm.IsPlotUnlocked(55));
            Assert.IsFalse(_farm.IsPlotUnlocked(56), "Field 4 stays locked.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(40).Stage);

            // Old pre-field flat-board saves (no UnlockedFieldCount): migrate to Field 1 only.
            // 1) Legacy 8-plot save with crops in plots 0..7 -> squares 0..7 of Field 1, all kept.
            var legacyPlots = new SavePlotDto[8];
            for (int i = 0; i < legacyPlots.Length; i++)
            {
                legacyPlots[i] = i < saved.Plots.Length ? saved.Plots[i] : new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false };
            }
            legacyPlots[5] = new SavePlotDto { Stage = FarmPlotStage.Watered, Fertilized = true };
            var legacy8 = new SaveFarmDto { SeedStock = saved.SeedStock, FertilizerStock = saved.FertilizerStock, RiceStock = saved.RiceStock, UnlockedFieldCount = 0, UnlockedPlotCount = 5, Plots = legacyPlots };
            Assert.IsTrue(_farm.ServerRestoreState(legacy8));
            Assert.AreEqual(184, _farm.PlotCount);
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "Legacy save unlocks Field 1 only.");
            Assert.AreEqual(24, _farm.UnlockedPlotCount, "Field 1 is free with all 24 squares.");
            Assert.IsTrue(_farm.IsPlotUnlocked(23));
            Assert.IsFalse(_farm.IsPlotUnlocked(24), "Fields 2..11 stay locked.");
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(5).Stage);
            Assert.IsTrue(_farm.GetPlot(5).Fertilized);
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(24));

            // 2) Old 26-square save (crops up to square 25): only squares 0..23 belong to Field 1.
            var old26 = new SavePlotDto[26];
            for (int i = 0; i < old26.Length; i++) old26[i] = new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false };
            old26[20] = new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = true };
            old26[24] = new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = false };
            old26[25] = new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = false };
            var legacy26 = new SaveFarmDto { SeedStock = 1, UnlockedFieldCount = 0, Plots = old26 };
            Assert.IsTrue(_farm.ServerRestoreState(legacy26));
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "Old 26-square save migrates to Field 1 only.");
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(20).Stage, "Old crop in square 20 stays in Field 1.");
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(24), "Old entries past Field 1 are dropped (locked field stays empty).");
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(25));

            // Current v2 save: field count is clamped to the board.
            saved.UnlockedFieldCount = 99;
            Assert.IsTrue(_farm.ServerRestoreState(saved));
            Assert.AreEqual(11, _farm.UnlockedFieldCount);
            saved.UnlockedFieldCount = -3;
            Assert.IsTrue(_farm.ServerRestoreState(saved));
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "Invalid field counts fall back to Field 1.");
        }

        [UnityTest]
        public IEnumerator Host_ServerSetUnlockedFields_ClampsAndDrivesSave()
        {
            StartHost();
            yield return null;
            Assert.IsTrue(_farm.ServerSetUnlockedFields(3));
            Assert.AreEqual(3, _farm.UnlockedFieldCount);
            Assert.AreEqual(56, _farm.UnlockedPlotCount);
            Assert.IsTrue(_farm.ServerSetUnlockedFields(-5));
            Assert.AreEqual(1, _farm.UnlockedFieldCount, "Field 1 always stays usable.");
            Assert.AreEqual(24, _farm.UnlockedPlotCount);
            Assert.IsTrue(_farm.ServerSetUnlockedFields(999));
            Assert.AreEqual(11, _farm.UnlockedFieldCount);
            Assert.AreEqual(184, _farm.UnlockedPlotCount);
        }
    }
}
