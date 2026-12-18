using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// End-to-end tax payment at the castle guard in the real Coop_Test scene: the host player
    /// presses E (virtual Input System keyboard) in front of the guard's TaxStation collider,
    /// the existing ShopWindow opens for the Tax Collector and "Pay" settles the tax through the
    /// server-authoritative economy. No other tax point exists (checked in EconomySceneTests /
    /// CastleSceneTests). All SaveManagers use an in-memory store, so real save files stay untouched.
    /// </summary>
    public class CastleTradeSceneTests : InputTestFixture
    {
        private const ushort TestPort = 47972;
        private Keyboard _keyboard;
        private Mouse _mouse;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CastleGuard_PressE_OpensTaxShopWindow_AndPaySettlesTaxOnServer()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            int isolatedManagers = 0;
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
                isolatedManagers++;
            }
            Assert.Greater(isolatedManagers, 0, "Coop_Test must carry its SaveManager.");

            GameObject guard = GameObject.Find("Villagers/Villager_CastleGuard");
            Assert.IsNotNull(guard, "Castle guard missing from Coop_Test.");
            GameObject taxStation = GameObject.Find("Villagers/Villager_CastleGuard/TaxStation");
            Assert.IsNotNull(taxStation, "TaxStation child missing on the castle guard.");
            Assert.IsNull(GameObject.Find("Economy/Stations/Station_TaxCollector"), "Old tax stall must stay removed: one payment point only.");

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort), "Host starts in Coop_Test.");

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(farmBootstrap);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            yield return WaitUntil(() => economy.BoundFarm == farm, 3f);
            yield return null;

            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            Assert.IsNotNull(player);
            EconomyInteractor interactor = player.GetComponent<EconomyInteractor>();
            Assert.IsNotNull(interactor, "NetworkPlayer prefab needs EconomyInteractor.");
            Assert.IsTrue(interactor.IsOwner, "Local host player owns its interactor.");
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc);
            yield return WaitUntil(() => interactor.BoundEconomy == economy && interactor.CursorAllowsInteraction, 3f);

            // Enough money for round 1's 100 tax: 40 starting money + 80 = 120, leaving 20 after paying.
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddMoney(80));
            yield return null;
            Assert.AreEqual(120, economy.Money);
            Assert.AreEqual(100, economy.CurrentTax);
            Assert.IsFalse(economy.RoundPaid);

            // Stand in the yard in front of the right gate pier, facing the guard (+Z).
            player.transform.SetPositionAndRotation(new Vector3(2.2f, 0.05f, 41.4f), Quaternion.Euler(0f, 0f, 0f));
            Camera cam = player.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(cam);
            cam.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            yield return WaitUntil(() => interactor.CurrentPrompt.IsActionable
                && interactor.CurrentPrompt.Station == EconomyStationKind.TaxCollector, 3f);
            Assert.AreEqual("Tax collector: [E] Pay 100", interactor.CurrentPrompt.Text);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => interactor.IsShopOpen && interactor.CurrentShopWindow != null && interactor.CurrentShopWindow.IsOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;

            ShopWindow window = interactor.CurrentShopWindow;
            Assert.AreEqual(120, economy.Money, "E only opens the tax window; nothing is paid yet.");
            Assert.IsFalse(economy.RoundPaid, "Tax stays unpaid until the Pay button is pressed.");
            Assert.AreEqual("Tax Collector", window.TitleText, "The existing ShopWindow flow opens for the guard.");
            Assert.IsFalse(fpc.IsCursorLocked, "Shop window unlocks the cursor.");
            Assert.IsTrue(fpc.IsInputBlocked, "Shop window blocks movement input.");
            Assert.AreEqual(1, window.RowCount);
            Assert.AreEqual("Pay", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.IsRowEnabled(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Pay 100"), "Row label: " + window.GetRowLabel(0));

            Transform titleTransform = window.transform.Find(ShopWindow.CanvasName + "/" + ShopWindow.PanelName + "/" + ShopWindow.TitleTextName);
            Assert.IsNotNull(titleTransform);
            Text titleLabel = titleTransform.GetComponent<Text>();
            Assert.IsNotNull(titleLabel);
            DisplayTextLabel titleFont = titleLabel.GetComponent<DisplayTextLabel>();
            Assert.IsNotNull(titleFont);
            Assert.IsTrue(titleFont.UsingGlyphs);
            Assert.AreEqual("Tax Collector", titleLabel.text);

            window.ClickRow(0);
            yield return WaitUntil(() => economy.Money == 20 && economy.RoundPaid, 3f);
            yield return null;
            Assert.AreEqual(0, economy.Debt);
            Assert.IsTrue(window.IsOpen, "Window stays open after paying.");
            Assert.IsFalse(window.IsRowEnabled(0), "Tax already paid -> Pay row disabled.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("Nothing due"), "Row label refreshes: " + window.GetRowLabel(0));

            window.ClickClose();
            yield return WaitUntil(() => !interactor.IsShopOpen, 2f);
            yield return null;
            Assert.IsFalse(window.IsOpen);
            Assert.IsFalse(fpc.IsInputBlocked, "Closing the shop restores player input.");
            Assert.IsTrue(fpc.IsCursorLocked, "Closing the shop relocks the cursor.");
        }
    }
}
