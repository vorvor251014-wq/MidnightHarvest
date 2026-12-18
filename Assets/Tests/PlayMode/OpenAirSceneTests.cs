using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Owner decision: the home/farm zone of Coop_Test is an open-air area (no room walls, no
    /// ceiling) with the Dr.animal outdoor art prefabs (grass ground, boundary colliders, tree
    /// ring, sun/moon/stars + OutdoorSkyController). The dungeon rooms stay closed 12x12 rooms.
    /// </summary>
    public class OpenAirSceneTests
    {
        [UnityTest]
        public IEnumerator CoopScene_HomeZoneIsOpenAir_WithOutdoorArtAndBoundary_NoWallsOrCeiling()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject structure = GameObject.Find("Environment/Structure");
            Assert.IsNotNull(structure, "Environment/Structure missing from Coop_Test.");
            Assert.IsNull(GameObject.Find("Environment/Structure/Ceiling"), "Open-air home zone must not have a ceiling.");
            foreach (string wall in new[] { "Wall_North", "Wall_South", "Wall_East", "Wall_West" })
            {
                Assert.IsNull(GameObject.Find("Environment/Structure/" + wall), "Open-air home zone must not have " + wall + ".");
            }

            GameObject floor = GameObject.Find("Environment/Structure/Floor");
            Assert.IsNotNull(floor, "Floor collider must stay.");
            Bounds floorBounds = floor.GetComponent<Renderer>().bounds;
            Assert.AreEqual(0f, floorBounds.max.y, 0.05f, "Floor surface stays at y = 0 so every gameplay transform is unchanged.");

            // Outdoor art root (Dr.animal): ground, boundary, tree ring, lighting rig.
            GameObject outdoor = GameObject.Find("Outdoor");
            Assert.IsNotNull(outdoor, "Outdoor root missing from Coop_Test.");
            foreach (string child in new[] { "Outdoor_Ground", "Outdoor_Boundary", "Outdoor_TreeRing", "Outdoor_ForestBelt", "Outdoor_Lighting" })
            {
                Assert.IsNotNull(outdoor.transform.Find(child), "Outdoor/" + child + " missing.");
            }

            // Ground top sits just above the old floor and is big (120 x 120).
            GameObject ground = outdoor.transform.Find("Outdoor_Ground").gameObject;
            Renderer[] groundRenderers = ground.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(groundRenderers.Length, 20, "Outdoor_Ground renders grass tiles + hills.");
            Bounds groundBounds = groundRenderers[0].bounds;
            for (int i = 1; i < groundRenderers.Length; i++)
            {
                groundBounds.Encapsulate(groundRenderers[i].bounds);
            }

            Assert.GreaterOrEqual(groundBounds.size.x, 100f);
            Assert.GreaterOrEqual(groundBounds.size.z, 100f);
            // Hills rise at the horizon; the play-area grass tiles under the yard must sit at y ~0.005
            // (just above the old floor top y = 0) so the walking surface is unchanged.
            int yardTiles = 0;
            foreach (Renderer r in groundRenderers)
            {
                Bounds rb = r.bounds;
                if (Mathf.Abs(rb.center.x) < 6f && Mathf.Abs(rb.center.z) < 6f)
                {
                    yardTiles++;
                    Assert.AreEqual(0.005f, rb.max.y, 0.05f, "Yard grass top stays at floor level: " + r.name);
                }
            }

            Assert.Greater(yardTiles, 0, "Expected grass tiles under the yard centre.");
            Assert.AreEqual(0, ground.GetComponentsInChildren<Collider>(true).Length, "Outdoor_Ground has no colliders (Floor stays the walk collider).");

            // Boundary: 4 invisible box colliders at the old wall lines (+-10.25, inner face +-10.0).
            BoxCollider[] boundary = outdoor.transform.Find("Outdoor_Boundary").GetComponentsInChildren<BoxCollider>(true);
            Assert.AreEqual(4, boundary.Length, "Outdoor_Boundary provides the 4 invisible wall colliders.");
            foreach (BoxCollider box in boundary)
            {
                Vector3 c = box.transform.position;
                bool ns = Mathf.Abs(c.z) > 10.1f && Mathf.Abs(c.x) < 0.1f;
                bool ew = Mathf.Abs(c.x) > 10.1f && Mathf.Abs(c.z) < 0.1f;
                Assert.IsTrue(ns || ew, "Boundary collider at the old wall lines: " + c);
            }

            // Lighting rig + sky controller.
            OutdoorSkyController sky = Object.FindFirstObjectByType<OutdoorSkyController>();
            Assert.IsNotNull(sky, "OutdoorSkyController missing from Coop_Test.");
            Light sunLight = null;
            Light moonLight = null;
            foreach (Light light in outdoor.transform.Find("Outdoor_Lighting").GetComponentsInChildren<Light>(true))
            {
                if (light.name == "Sun") sunLight = light;
                if (light.name == "Moon") moonLight = light;
            }

            Assert.IsNotNull(sunLight, "Outdoor_Lighting needs the directional Sun.");
            Assert.IsNotNull(moonLight, "Outdoor_Lighting needs the directional Moon.");
            Assert.AreEqual(LightType.Directional, sunLight.type);
            Assert.AreEqual(LightType.Directional, moonLight.type);

            // Old room lights stay as objects (CoopSceneTests finds them) but are switched off.
            foreach (string lightName in new[] { "Light_CeilingWarm", "Light_AccentCyan", "Light_AccentEmber" })
            {
                GameObject roomLightGo = GameObject.Find("Lighting/" + lightName);
                Assert.IsNotNull(roomLightGo, "Lighting/" + lightName + " object must stay.");
                Assert.IsFalse(roomLightGo.GetComponent<Light>().enabled, lightName + " is replaced by the outdoor lighting rig.");
            }

            GameObject pillars = GameObject.Find("Environment/Pillars");
            Assert.IsNotNull(pillars);
            foreach (Transform pillar in pillars.transform)
            {
                Assert.IsFalse(pillar.gameObject.activeSelf, "Old room pillars are deactivated in the open-air yard.");
            }

            DayNightAtmosphere atmosphere = Object.FindFirstObjectByType<DayNightAtmosphere>();
            Assert.IsNotNull(atmosphere, "DayNightAtmosphere missing from Coop_Test.");
            Assert.AreEqual(0, atmosphere.ConfiguredLightCount, "Ambient/fog presets only; sun/moon/stars are driven by OutdoorSkyController.");

            GameObject homestead = GameObject.Find("HomesteadProps");
            if (homestead != null)
            {
                foreach (Transform child in homestead.transform)
                {
                    Assert.IsFalse(child.name.StartsWith("Prop_WallWainscot"), "Wall trims were removed together with the walls: " + child.name);
                }
            }

            // Gameplay points are unchanged (floor level, origin layout).
            Assert.IsNotNull(GameObject.Find("Farm/Field_0/Plots/Plot_0"), "Free Field_0 first square stays reachable in the open-air yard.");
            Assert.IsNotNull(GameObject.Find("Economy/Stations/Station_SeedShop"));
            Assert.IsNotNull(GameObject.Find("ItemShop/Stations/Station_ManaPotion"));
            Assert.IsNotNull(GameObject.Find("CraftingTable"));
            Assert.IsNotNull(GameObject.Find("Villagers/Villager_SeedAndRiceMerchant"));
        }

        [UnityTest]
        public IEnumerator Scene_GreyboxCrates_AreDisguised_CollidersAndTransformsUnchanged()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject props = GameObject.Find("Environment/Props");
            Assert.IsNotNull(props, "Environment/Props missing.");
            int active = 0;
            foreach (Transform crate in props.transform)
            {
                if (!crate.gameObject.activeSelf)
                {
                    continue;
                }

                active++;
                Assert.IsNotNull(crate.GetComponent<BoxCollider>(), crate.name + " must keep its original BoxCollider.");
                Transform art = crate.Find("CrateArt");
                Assert.IsNotNull(art, crate.name + " must carry the disguised CrateArt visual group.");
                Assert.Greater(art.childCount, 0, crate.name + " CrateArt has no detail parts.");
                Assert.AreEqual(0, art.GetComponentsInChildren<Collider>(true).Length, crate.name + " CrateArt must be visual only (no colliders).");
                Assert.IsFalse(art.gameObject.activeSelf && art.GetComponent<Renderer>() != null, "CrateArt is a group root, not a renderer.");
            }

            Assert.AreEqual(10, active, "The 10 active yard crates/steps are disguised (3 inactive barn props stay off).");
        }

        [UnityTest]
        public IEnumerator Scene_Stations_AreDisguised_WithStationArt_CollidersUnchanged()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            int count = 0;
            foreach (string rootPath in new[] { "Economy/Stations", "ItemShop/Stations" })
            {
                GameObject root = GameObject.Find(rootPath);
                Assert.IsNotNull(root, rootPath + " missing.");
                foreach (Transform station in root.transform)
                {
                    count++;
                    Assert.IsNotNull(station.GetComponent<BoxCollider>(), station.name + " must keep its BoxCollider.");
                    Transform art = station.Find("StationArt");
                    Assert.IsNotNull(art, station.name + " must carry the disguised StationArt visual group.");
                    Assert.Greater(art.childCount, 0, station.name + " StationArt has no detail parts.");
                    Assert.AreEqual(0, art.GetComponentsInChildren<Collider>(true).Length, station.name + " StationArt must be visual only (no colliders).");
                }
            }

            Assert.AreEqual(7, count, "2 economy + 5 item stations disguised (tax stall moved to the castle guard).");

            GameObject table = GameObject.Find("CraftingTable");
            Assert.IsNotNull(table);
            Assert.IsNotNull(table.GetComponent<BoxCollider>(), "CraftingTable must keep its BoxCollider.");
            Transform craftArt = table.transform.Find("CraftArt");
            Assert.IsNotNull(craftArt, "CraftingTable must carry the disguised CraftArt visual group.");
            Assert.Greater(craftArt.childCount, 0);
            Assert.AreEqual(0, craftArt.GetComponentsInChildren<Collider>(true).Length, "CraftArt must be visual only (no colliders).");
        }

        [Test]
        public void DungeonRooms_StayClosedRooms_NotTouchedByOpenAirHome()
        {
            // The dungeon room prefabs keep a ceiling and four walls (closed 12x12 rooms) as separate resources.
            foreach (string room in new[] { "Room_Start", "Room_Combat", "Room_Stairs", "Room_Treasure", "Room_Entrance", "Room_Finale" })
            {
                GameObject prefab = Resources.Load<GameObject>("Dungeon/Rooms/" + room);
                Assert.IsNotNull(prefab, "Missing dungeon room prefab " + room);
                var names = new System.Collections.Generic.HashSet<string>();
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    names.Add(t.name);
                }

                foreach (string part in new[] { "Ceiling", "Wall_N", "Wall_S", "Wall_E", "Wall_W" })
                {
                    Assert.IsTrue(names.Contains(part), room + " must stay a closed room (missing " + part + ").");
                }
            }
        }
    }
}
