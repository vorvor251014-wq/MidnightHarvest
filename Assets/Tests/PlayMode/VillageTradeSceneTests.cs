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
    /// End-to-end village trade in the real Coop_Test scene: the host player walks up to the rice
    /// buyer stall in the village, presses E (virtual Input System keyboard, never the user's
    /// physical keyboard), the existing ShopWindow opens and selling goes through the
    /// server-authoritative economy. Every SaveManager is given an in-memory store before the host
    /// starts so the player's real save files are never read or written.
    /// </summary>
    public class VillageTradeSceneTests : InputTestFixture
    {
        private const ushort TestPort = 47971;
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
        public IEnumerator VillageRiceBuyer_PressE_OpensShopWindow_AndSellPaysOnServer()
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

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort), "Host starts in Coop_Test.");

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            Assert.IsNotNull(economyBootstrap, "EconomyBootstrap missing from Coop_Test.");
            Assert.IsNotNull(farmBootstrap, "FarmBootstrap missing from Coop_Test.");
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

            // Three rice in the team store: selling all of it pays 3 x 10 = 30 on the server.
            SaveFarmDto store = farm.CaptureSave();
            store.RiceStock = 3;
            Assert.IsTrue(farm.ServerRestoreState(store));
            yield return null;
            int moneyBefore = economy.Money;
            Assert.AreEqual(3, economy.RiceStock);

            // Stand on the village approach facing the rice buyer (-Z).
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -44.4f), Quaternion.Euler(0f, 180f, 0f));
            Camera cam = player.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(cam);
            cam.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            yield return WaitUntil(() => interactor.CurrentPrompt.IsActionable
                && interactor.CurrentPrompt.Station == EconomyStationKind.RiceBuyer, 3f);
            Assert.AreEqual("Rice buyer: [E] Sell 3 rice (+30)", interactor.CurrentPrompt.Text);

            // E on the virtual keyboard goes through EconomyInteractor.Update, not TryInteract().
            Press(_keyboard.eKey);
            yield return WaitUntil(() => interactor.IsShopOpen && interactor.CurrentShopWindow != null && interactor.CurrentShopWindow.IsOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;

            ShopWindow window = interactor.CurrentShopWindow;
            Assert.AreEqual(moneyBefore, economy.Money, "E only opens the trade window; no sale yet.");
            Assert.AreEqual(3, economy.RiceStock, "E must not sell the rice immediately.");
            Assert.AreEqual("Rice Buyer", window.TitleText, "The existing rice-buyer ShopWindow flow is reused.");
            Assert.IsFalse(fpc.IsCursorLocked, "Shop window unlocks the cursor.");
            Assert.IsTrue(fpc.IsInputBlocked, "Shop window blocks movement input.");
            Assert.AreEqual(1, window.RowCount);
            Assert.AreEqual("Sell", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.IsRowEnabled(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Sell 3 rice"), "Row label: " + window.GetRowLabel(0));

            // The shop heading uses the display font while keeping the original Text message.
            Transform titleTransform = window.transform.Find(ShopWindow.CanvasName + "/" + ShopWindow.PanelName + "/" + ShopWindow.TitleTextName);
            Assert.IsNotNull(titleTransform);
            Text titleLabel = titleTransform.GetComponent<Text>();
            Assert.IsNotNull(titleLabel);
            DisplayTextLabel titleFont = titleLabel.GetComponent<DisplayTextLabel>();
            Assert.IsNotNull(titleFont);
            Assert.IsTrue(titleFont.UsingGlyphs);
            Assert.AreEqual("Rice Buyer", titleLabel.text);

            window.ClickRow(0);
            yield return WaitUntil(() => economy.Money == moneyBefore + 30 && farm.RiceStock == 0, 3f);
            yield return null;
            Assert.IsTrue(window.IsOpen, "Window stays open after selling.");
            Assert.IsFalse(window.IsRowEnabled(0), "No rice left -> Sell row disabled.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("No rice"), "Row label refreshes: " + window.GetRowLabel(0));

            window.ClickClose();
            yield return WaitUntil(() => !interactor.IsShopOpen, 2f);
            yield return null;
            Assert.IsFalse(window.IsOpen);
            Assert.IsFalse(fpc.IsInputBlocked, "Closing the shop restores player input.");
            Assert.IsTrue(fpc.IsCursorLocked, "Closing the shop relocks the cursor.");
        }
    }
}
