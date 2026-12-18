using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class ItemSceneTests
    {
        private const ushort TestPort = 47916;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening)
                {
                    candidate.Shutdown();
                }
            }

            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null)
                {
                    UnityEngine.Object.Destroy(candidate.gameObject);
                }
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasItemWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            PlayerHud hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            Assert.IsNotNull(hud, "PlayerHud missing from Coop_Test.");
            Canvas canvas = hud.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.IsFalse(canvas.enabled, "Player HUD must stay hidden before a host starts.");
            Assert.IsNull(hud.BoundInventory);

            string[] names = { "Station_ManaPotion", "Station_WaterSprayer", "Station_StormStaff", "Station_ManaRootRing", "Station_BagUpgrade" };
            ShopOfferKind[] kinds = { ShopOfferKind.ManaPotion, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.BagUpgrade };
            string[] ids = { "", "water_sprayer", "storm_staff", "mana_root_ring", "" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject stationGo = GameObject.Find("ItemShop/Stations/" + names[i]);
                Assert.IsNotNull(stationGo, "Missing ItemShop/Stations/" + names[i]);
                ItemShopView view = stationGo.GetComponent<ItemShopView>();
                Assert.IsNotNull(view, names[i] + " needs ItemShopView for raycast interaction.");
                Assert.AreEqual(kinds[i], view.OfferKind);
                Assert.AreEqual(ids[i], view.ItemId);
                Assert.IsNotNull(stationGo.GetComponent<BoxCollider>(), "Each item station needs a BoxCollider for the FPS raycast.");
            }

            Assert.AreEqual(5, UnityEngine.Object.FindObjectsByType<ItemShopView>(FindObjectsSortMode.None).Length);
            Assert.IsNotNull(ItemDatabase.Find("water_sprayer"));
            Assert.IsNotNull(ItemDatabase.Find("storm_staff"));
            Assert.IsNotNull(ItemDatabase.Find("mana_root_ring"));

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            GameObject playerPrefab = nm.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(playerPrefab.GetComponent<NetworkPlayer>());
            Assert.IsNotNull(playerPrefab.GetComponent<FirstPersonController>());
            Assert.IsNotNull(playerPrefab.GetComponent<FarmInteractor>());
            Assert.IsNotNull(playerPrefab.GetComponent<EconomyInteractor>());
            Assert.IsNotNull(playerPrefab.GetComponent<PlayerInventory>(), "NetworkPlayer prefab must carry PlayerInventory.");
            Assert.IsNotNull(playerPrefab.GetComponent<ItemInteractor>(), "NetworkPlayer prefab must carry ItemInteractor.");

            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>(), "EconomyBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>(), "FarmBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>(), "DayNightBootstrap must stay in Coop_Test.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<PlayerInventory>(), "PlayerInventory only exists after a player spawns.");

            // Teammate audio wiring (block in CoopTestSceneBuilder) must survive the scene rebuild.
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsPlayerWithInventory_BindsPlayerHud_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            PlayerHud hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            Assert.IsNotNull(hud);
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));

            yield return WaitUntil(() =>
            {
                NetworkPlayer p = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (p == null || !p.IsOwner) return false;
                PlayerInventory found = p.GetComponent<PlayerInventory>();
                return found != null && found.IsSpawned && hud.BoundInventory == found;
            }, 5f);

            NetworkPlayer localPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            PlayerInventory inv = localPlayer.GetComponent<PlayerInventory>();
            ItemInteractor itemInteractor = localPlayer.GetComponent<ItemInteractor>();
            Assert.IsNotNull(itemInteractor);
            Canvas canvas = hud.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Assert.IsTrue(canvas.enabled);
            Text manaText = GameObject.Find("PlayerCanvas/PlayerPanel/ManaText").GetComponent<Text>();
            Text staminaText = GameObject.Find("PlayerCanvas/PlayerPanel/StaminaText").GetComponent<Text>();
            Text weightText = GameObject.Find("PlayerCanvas/PlayerPanel/WeightText").GetComponent<Text>();
            Text handText = GameObject.Find("PlayerCanvas/PlayerPanel/HandText").GetComponent<Text>();
            Text potionText = GameObject.Find("PlayerCanvas/PlayerPanel/PotionText").GetComponent<Text>();
            Text hintText = GameObject.Find("PlayerCanvas/PlayerPanel/HintText").GetComponent<Text>();
            yield return null;
            yield return null;

            Assert.AreEqual(100f, inv.Mana, 0.5f);
            Assert.AreEqual(100f, inv.Stamina, 0.5f);
            Assert.AreEqual("Mana: 100/100", manaText.text);
            Assert.AreEqual("Stamina: 100/100", staminaText.text);
            Assert.AreEqual("Weight: 0.0/10.0", weightText.text);
            Assert.AreEqual("Hand: (none)", handText.text);
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.AreEqual("No items", hintText.text);

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(farmBootstrap);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned
                && farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            Assert.AreEqual(40, economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, inv.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 30 -> 10
            Assert.AreEqual(10, economy.Money);
            yield return null;
            Assert.AreEqual("Weight: 8.0/10.0", weightText.text);
            Assert.AreEqual("Hand: Storm Staff", handText.text);
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", hintText.text);

            ulong actor = nm.LocalClientId;
            Assert.IsTrue(farm.ServerAddSeeds(2));
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, farm.ServerStartNewDay());
            Assert.AreEqual(FarmPlotStage.Grown, farm.GetPlot(0).Stage);
            Assert.AreEqual(ItemActionResult.Ok, inv.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Empty, farm.GetPlot(0).Stage);
            Assert.AreEqual(4, farm.RiceStock);
            Assert.AreEqual(70f, inv.Mana, 0.5f);
            yield return null;
            Assert.That(ParsedFirstNumber(manaText.text), Is.InRange(ItemRules.RoundToInt(inv.Mana) - 1, ItemRules.RoundToInt(inv.Mana) + 1));
            Assert.IsTrue(manaText.text.StartsWith("Mana: ") && manaText.text.EndsWith("/100"));

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "Player HUD must hide after the host leaves.");
            Assert.IsNull(hud.BoundInventory);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<PlayerInventory>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
        }

        private static int ParsedFirstNumber(string line)
        {
            int start = line.IndexOf(": ", StringComparison.Ordinal) + 2;
            int slash = line.IndexOf('/', start);
            return int.Parse(line.Substring(start, slash - start), System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
