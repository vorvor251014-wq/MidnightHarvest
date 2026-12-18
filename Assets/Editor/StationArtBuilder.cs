using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Art pass for the Coop_Test shop stations and the home crafting table (Full Scene Completion):
    /// turns the flat coloured "Body" boxes of Economy/Stations (SeedShop, RiceBuyer,
    /// TaxCollector), ItemShop/Stations (ManaPotion, WaterSprayer, StormStaff, ManaRootRing,
    /// BagUpgrade) and CraftingTable into wooden market stalls / a workbench.
    ///
    /// Keeps every GameObject name, transform, BoxCollider and gameplay component untouched:
    /// swaps the Body renderer material and adds a visible-only child group ("StationArt" /
    /// "CraftArt") with zero colliders. Idempotent.
    ///
    /// Cindy calls StationArtBuilder.DisguiseStations() once in CoopTestSceneBuilder after the
    /// stations / crafting table are created. Dr.animal does not edit CoopTestSceneBuilder.cs.
    /// </summary>
    public static class StationArtBuilder
    {
        public const string StationsMatsDir = "Assets/Materials/Stations";

        private class Mats
        {
            public Material wood, woodDark, woodAccent, iron, ironTrim, rope, stencil, ink;
            public Material canvas, brass, glowWarm, glowBlue;
            public Material seed, rice, tax, manaPotion, waterSprayer, stormStaff, manaRootRing, bagUpgrade;
        }

        private static Mats _mats;

        [MenuItem("ChromaDemo/Art/Stations/Rebuild Station Materials")]
        public static void BuildMaterials()
        {
            Directory.CreateDirectory(StationsMatsDir);
            AssetDatabase.Refresh();
            _mats = null;
            EnsureMaterials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StationArtBuilder] Built station materials in " + StationsMatsDir);
        }

        [MenuItem("ChromaDemo/Art/Stations/Disguise Active Scene Stations")]
        public static void DisguiseMenu()
        {
            int n = DisguiseStations();
            Debug.Log("[StationArtBuilder] Disguised " + n + " stations/crafting tables in the active scene (save the scene to keep it).");
        }

        /// <summary>Finds Economy/Stations, ItemShop/Stations and CraftingTable in the active scene.</summary>
        public static int DisguiseStations()
        {
            int count = 0;
            Transform eco = FindPath("Economy/Stations");
            if (eco != null) foreach (Transform t in eco) { DisguiseStation(t, true); count++; }
            Transform item = FindPath("ItemShop/Stations");
            if (item != null) foreach (Transform t in item) { DisguiseStation(t, false); count++; }
            GameObject craft = GameObject.Find("CraftingTable");
            if (craft != null) { DisguiseCraftingTable(craft.transform); count++; }
            return count;
        }

        private static Transform FindPath(string path)
        {
            string[] parts = path.Split('/');
            GameObject go = GameObject.Find(parts[0]);
            if (go == null) return null;
            Transform t = go.transform;
            for (int i = 1; i < parts.Length; i++)
            {
                t = t.Find(parts[i]);
                if (t == null) return null;
            }
            return t;
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null)
        {
            string path = StationsMatsDir + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material LoadCrate(string name)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Crates/" + name + ".mat");
            if (m == null)
            {
                CrateArtBuilder.BuildMaterials();
                m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Crates/" + name + ".mat");
            }
            return m;
        }

        private static Mats EnsureMaterials()
        {
            if (_mats != null) return _mats;
            Directory.CreateDirectory(StationsMatsDir);
            _mats = new Mats
            {
                wood = LoadCrate("M_Crate_Wood"),
                woodDark = LoadCrate("M_Crate_WoodDark"),
                woodAccent = LoadCrate("M_Crate_WoodAccent"),
                iron = LoadCrate("M_Crate_Iron"),
                ironTrim = LoadCrate("M_Crate_IronTrim"),
                rope = LoadCrate("M_Crate_Rope"),
                stencil = LoadCrate("M_Crate_Stencil"),
                ink = LoadCrate("M_Crate_StencilInk"),
                canvas = Mat("M_Station_Canvas", new Color(0.86f, 0.80f, 0.62f), 0.05f),
                brass = Mat("M_Station_Brass", new Color(0.80f, 0.62f, 0.28f), 0.55f, 0.65f),
                glowWarm = Mat("M_Station_GlowWarm", new Color(1.0f, 0.86f, 0.52f), 0.1f, 0f, new Color(1.9f, 1.35f, 0.65f)),
                glowBlue = Mat("M_Station_GlowBlue", new Color(0.62f, 0.84f, 1.0f), 0.1f, 0f, new Color(0.65f, 1.15f, 1.55f)),
                seed = Mat("M_Station_Seed", new Color(0.30f, 0.62f, 0.35f), 0.05f),
                rice = Mat("M_Station_Rice", new Color(0.85f, 0.68f, 0.18f), 0.05f),
                tax = Mat("M_Station_Tax", new Color(0.70f, 0.22f, 0.18f), 0.05f),
                manaPotion = Mat("M_Station_ManaPotion", new Color(0.20f, 0.45f, 0.85f), 0.35f, 0f, new Color(0.12f, 0.30f, 0.85f)),
                waterSprayer = Mat("M_Station_WaterSprayer", new Color(0.20f, 0.70f, 0.75f), 0.3f, 0f, new Color(0.08f, 0.45f, 0.5f)),
                stormStaff = Mat("M_Station_StormStaff", new Color(0.55f, 0.30f, 0.80f), 0.3f, 0f, new Color(0.50f, 0.25f, 0.85f)),
                manaRootRing = Mat("M_Station_ManaRootRing", new Color(0.25f, 0.65f, 0.45f), 0.3f, 0f, new Color(0.18f, 0.62f, 0.42f)),
                bagUpgrade = Mat("M_Station_BagUpgrade", new Color(0.55f, 0.42f, 0.25f), 0.1f),
            };
            return _mats;
        }

        // ------------------------------------------------------------------ primitive helpers

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool shadows = true)
            => Part(PrimitiveType.Cube, p, n, pos, size, mat, euler, shadows);
        private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
            => Part(PrimitiveType.Cylinder, p, n, pos, scale, mat, euler, shadows);
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
            => Part(PrimitiveType.Sphere, p, n, pos, scale, mat, euler, shadows);

        private static Transform ArtGroup(Transform owner, string groupName, Quaternion localRot)
        {
            Transform old = owner.Find(groupName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var art = new GameObject(groupName).transform;
            art.SetParent(owner, false);
            art.localPosition = Vector3.zero;
            art.localRotation = localRot;
            art.localScale = Vector3.one;
            return art;
        }

        private static void SetBodyMaterial(Transform owner, Material mat)
        {
            Transform body = owner.Find("Body");
            if (body == null) return;
            Renderer r = body.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ stations

        private static void DisguiseStation(Transform station, bool economy)
        {
            Mats m = EnsureMaterials();
            string name = station.name;
            if (economy)
            {
                SetBodyMaterial(station, m.woodDark);
                Transform art = ArtGroup(station, "StationArt", Quaternion.identity); // front = +Z (customers stand north)
                Material accent = m.seed;
                if (name.Contains("Rice")) accent = m.rice;
                else if (name.Contains("Tax")) accent = m.tax;
                BuildEconomyStall(art, accent, name, m);
            }
            else
            {
                SetBodyMaterial(station, m.woodDark);
                Transform art = ArtGroup(station, "StationArt", Quaternion.Euler(0f, 180f, 0f)); // front = -Z (customers stand south)
                BuildItemStall(art, name, m);
            }
        }

        // Economy counter: 1.2 x 1.4 x 0.8 box, front +Z. Counter top, sign board, striped awning, themed goods.
        private static void BuildEconomyStall(Transform art, Material accent, string name, Mats m)
        {
            // plinth + counter top slab + corner posts
            Box(art, "Plinth", new Vector3(0f, 0.07f, 0f), new Vector3(1.26f, 0.14f, 0.86f), m.woodAccent);
            Box(art, "CounterTop", new Vector3(0f, 1.46f, 0.02f), new Vector3(1.36f, 0.09f, 0.94f), m.wood);
            Box(art, "CounterEdge", new Vector3(0f, 1.40f, 0.42f), new Vector3(1.3f, 0.05f, 0.03f), m.stencil);
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(art, "Post_F" + xi, new Vector3(xi * 0.58f, 0.74f, 0.37f), new Vector3(0.08f, 1.42f, 0.08f), m.woodDark);
                Box(art, "Post_B" + xi, new Vector3(xi * 0.58f, 0.74f, -0.37f), new Vector3(0.08f, 1.42f, 0.08f), m.woodDark);
            }
            // front panel battens
            Box(art, "FrontBat_T", new Vector3(0f, 1.16f, 0.405f), new Vector3(1.1f, 0.10f, 0.025f), m.wood);
            Box(art, "FrontBat_B", new Vector3(0f, 0.30f, 0.405f), new Vector3(1.1f, 0.10f, 0.025f), m.wood);
            Box(art, "FrontKick", new Vector3(0f, 0.16f, 0.41f), new Vector3(1.08f, 0.08f, 0.022f), m.iron);

            // sign board above the counter (posts + framed plank + accent medallion)
            for (int xi = -1; xi <= 1; xi += 2)
                Box(art, "SignPost_" + xi, new Vector3(xi * 0.42f, 1.72f, -0.2f), new Vector3(0.07f, 0.56f, 0.07f), m.woodDark);
            Box(art, "SignBoard", new Vector3(0f, 1.92f, -0.2f), new Vector3(1.14f, 0.36f, 0.07f), m.wood);
            Box(art, "SignTrim", new Vector3(0f, 2.11f, -0.2f), new Vector3(1.2f, 0.05f, 0.09f), m.brass);
            Box(art, "SignPlate", new Vector3(0f, 1.92f, -0.158f), new Vector3(0.98f, 0.24f, 0.02f), m.stencil);
            Cyl(art, "SignMedallion", new Vector3(-0.34f, 1.92f, -0.142f), new Vector3(0.22f, 0.018f, 0.22f), accent, new Vector3(90f, 0f, 0f));
            Box(art, "SignInk_Bar", new Vector3(0.16f, 1.95f, -0.14f), new Vector3(0.42f, 0.045f, 0.012f), m.ink);
            Box(art, "SignInk_Dot", new Vector3(0.28f, 1.87f, -0.14f), new Vector3(0.14f, 0.04f, 0.012f), m.ink);

            // striped sloped awning over the front edge
            string[] stripeMats = { "a", "c", "a", "c", "a" };
            const int stripes = 5;
            float sw = 1.32f / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float x = -0.66f + sw * (i + 0.5f);
                Material sm = (i % 2 == 0) ? accent : m.canvas;
                Box(art, "Awning_" + i, new Vector3(x, 1.80f, 0.16f), new Vector3(sw, 0.035f, 0.66f), sm, new Vector3(-16f, 0f, 0f), false);
            }
            Box(art, "Awning_Valance", new Vector3(0f, 1.70f, 0.475f), new Vector3(1.32f, 0.11f, 0.028f), accent, default, false);
            Box(art, "Awning_Rail", new Vector3(0f, 1.86f, -0.14f), new Vector3(1.34f, 0.05f, 0.05f), m.woodDark);

            // goods on the counter (top y = 1.505)
            float gy = 1.51f;
            if (name.Contains("Seed"))
            {
                // seed sacks + paper packets + sprout
                Sph(art, "SeedSack_1", new Vector3(-0.36f, gy + 0.12f, 0.12f), new Vector3(0.26f, 0.24f, 0.24f), m.rope);
                Sph(art, "SeedSack_2", new Vector3(-0.12f, gy + 0.10f, 0.20f), new Vector3(0.21f, 0.20f, 0.20f), m.rope);
                Box(art, "SeedPacket_1", new Vector3(0.16f, gy + 0.07f, 0.16f), new Vector3(0.16f, 0.16f, 0.02f), m.stencil, new Vector3(-18f, 20f, 0f));
                Box(art, "SeedPacket_2", new Vector3(0.30f, gy + 0.07f, 0.10f), new Vector3(0.16f, 0.16f, 0.02f), m.seed, new Vector3(-18f, -10f, 0f));
                Sph(art, "Sprout_Stem", new Vector3(-0.05f, gy + 0.22f, 0.05f), new Vector3(0.035f, 0.10f, 0.035f), m.seed);
                Sph(art, "Sprout_LeafL", new Vector3(-0.10f, gy + 0.28f, 0.05f), new Vector3(0.10f, 0.045f, 0.07f), m.seed);
                Sph(art, "Sprout_LeafR", new Vector3(0.00f, gy + 0.28f, 0.05f), new Vector3(0.10f, 0.045f, 0.07f), m.seed);
            }
            else if (name.Contains("Rice"))
            {
                // woven baskets with rice mounds + scooped sack
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? -0.32f : 0.02f;
                    Cyl(art, "Basket_" + i, new Vector3(x, gy + 0.10f, 0.12f), new Vector3(0.30f, 0.10f, 0.30f), m.rope);
                    Cyl(art, "BasketRim_" + i, new Vector3(x, gy + 0.20f, 0.12f), new Vector3(0.33f, 0.02f, 0.33f), m.woodDark);
                    Sph(art, "RiceMound_" + i, new Vector3(x, gy + 0.21f, 0.12f), new Vector3(0.26f, 0.14f, 0.26f), m.stencil);
                }
                Sph(art, "RiceSack", new Vector3(0.36f, gy + 0.11f, 0.06f), new Vector3(0.24f, 0.24f, 0.24f), m.rope);
                Box(art, "RiceSackDip", new Vector3(0.36f, gy + 0.22f, 0.06f), new Vector3(0.12f, 0.04f, 0.12f), m.rice, new Vector3(0f, 20f, 8f), false);
            }
            else
            {
                // tax collector: strongbox, ledger, ink pot, brass coin stack
                Box(art, "Strongbox", new Vector3(-0.30f, gy + 0.11f, 0.08f), new Vector3(0.34f, 0.22f, 0.26f), m.woodAccent);
                Box(art, "StrongboxBand", new Vector3(-0.30f, gy + 0.11f, 0.08f), new Vector3(0.35f, 0.05f, 0.27f), m.brass, default, false);
                Box(art, "StrongboxLid", new Vector3(-0.30f, gy + 0.23f, 0.08f), new Vector3(0.32f, 0.04f, 0.24f), m.woodDark);
                Box(art, "Ledger", new Vector3(0.16f, gy + 0.035f, 0.14f), new Vector3(0.36f, 0.07f, 0.26f), m.stencil, new Vector3(0f, -12f, 0f));
                Box(art, "LedgerSpine", new Vector3(0.16f, gy + 0.04f, 0.015f), new Vector3(0.37f, 0.075f, 0.03f), m.tax, new Vector3(0f, -12f, 0f), false);
                Cyl(art, "InkPot", new Vector3(0.42f, gy + 0.06f, 0.16f), new Vector3(0.10f, 0.06f, 0.10f), m.iron);
                Cyl(art, "CoinStack", new Vector3(0.34f, gy + 0.035f, -0.04f), new Vector3(0.14f, 0.035f, 0.14f), m.brass, default, false);
                Cyl(art, "CoinStack2", new Vector3(0.34f, gy + 0.085f, -0.04f), new Vector3(0.13f, 0.02f, 0.13f), m.brass, default, false);
            }
        }

        // Item stall: 1.0 x 1.2 x 0.8 box, front +Z (art is rotated 180 deg for the north-wall row).
        private static void BuildItemStall(Transform art, string name, Mats m)
        {
            Material accent = m.manaPotion;
            if (name.Contains("WaterSprayer")) accent = m.waterSprayer;
            else if (name.Contains("StormStaff")) accent = m.stormStaff;
            else if (name.Contains("ManaRootRing")) accent = m.manaRootRing;
            else if (name.Contains("BagUpgrade")) accent = m.bagUpgrade;

            Box(art, "Plinth", new Vector3(0f, 0.07f, 0f), new Vector3(1.06f, 0.14f, 0.86f), m.woodAccent);
            Box(art, "CounterTop", new Vector3(0f, 1.26f, 0.02f), new Vector3(1.16f, 0.08f, 0.94f), m.wood);
            Box(art, "CounterEdge", new Vector3(0f, 1.20f, 0.42f), new Vector3(1.1f, 0.045f, 0.03f), m.stencil);
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(art, "Post_F" + xi, new Vector3(xi * 0.47f, 0.64f, 0.37f), new Vector3(0.07f, 1.24f, 0.07f), m.woodDark);
                Box(art, "Post_B" + xi, new Vector3(xi * 0.47f, 0.64f, -0.37f), new Vector3(0.07f, 1.24f, 0.07f), m.woodDark);
            }
            Box(art, "FrontBat_T", new Vector3(0f, 1.02f, 0.405f), new Vector3(0.94f, 0.09f, 0.025f), m.wood);
            Box(art, "FrontBat_B", new Vector3(0f, 0.26f, 0.405f), new Vector3(0.94f, 0.09f, 0.025f), m.wood);
            Box(art, "FrontKick", new Vector3(0f, 0.14f, 0.41f), new Vector3(0.92f, 0.07f, 0.022f), m.iron);

            // canopy posts (rear) + striped sloped awning + front valance + sign plate
            for (int xi = -1; xi <= 1; xi += 2)
                Box(art, "CanopyPost_" + xi, new Vector3(xi * 0.44f, 1.66f, -0.33f), new Vector3(0.065f, 0.84f, 0.065f), m.woodDark);
            const int stripes = 5;
            float sw = 1.14f / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float x = -0.57f + sw * (i + 0.5f);
                Material sm = (i % 2 == 0) ? accent : m.canvas;
                Box(art, "Awning_" + i, new Vector3(x, 2.02f, 0.05f), new Vector3(sw, 0.03f, 0.80f), sm, new Vector3(-17f, 0f, 0f), false);
            }
            Box(art, "Awning_Valance", new Vector3(0f, 1.89f, 0.47f), new Vector3(1.14f, 0.10f, 0.026f), accent, default, false);
            Box(art, "SignPlate", new Vector3(0f, 2.16f, -0.31f), new Vector3(0.72f, 0.24f, 0.045f), m.stencil);
            Box(art, "SignTrim", new Vector3(0f, 2.30f, -0.31f), new Vector3(0.78f, 0.035f, 0.07f), m.brass);
            Box(art, "SignInk_Bar", new Vector3(0f, 2.16f, -0.283f), new Vector3(0.44f, 0.05f, 0.012f), m.ink);

            // warm hanging lantern under the canopy front
            Box(art, "LanternHook", new Vector3(0.44f, 1.72f, 0.12f), new Vector3(0.03f, 0.03f, 0.28f), m.iron, default, false);
            Box(art, "LanternBody", new Vector3(0.44f, 1.60f, 0.25f), new Vector3(0.10f, 0.14f, 0.10f), m.glowWarm, default, false);

            // themed goods on the counter (top y = 1.30)
            float gy = 1.30f;
            if (name.Contains("ManaPotion"))
            {
                float[] xs = { -0.28f, 0.0f, 0.28f };
                for (int i = 0; i < xs.Length; i++)
                {
                    float h = i == 1 ? 0.26f : 0.21f;
                    Cyl(art, "Potion_" + i, new Vector3(xs[i], gy + h * 0.5f + 0.02f, 0.10f), new Vector3(0.16f, h * 0.5f, 0.16f), m.manaPotion);
                    Cyl(art, "PotionNeck_" + i, new Vector3(xs[i], gy + h + 0.06f, 0.10f), new Vector3(0.06f, 0.04f, 0.06f), m.manaPotion);
                    Sph(art, "PotionCork_" + i, new Vector3(xs[i], gy + h + 0.11f, 0.10f), new Vector3(0.06f, 0.05f, 0.06f), m.rope, default, false);
                    Sph(art, "PotionGlow_" + i, new Vector3(xs[i], gy + h * 0.5f + 0.02f, 0.10f), new Vector3(0.11f, 0.09f, 0.11f), m.glowBlue, default, false);
                }
            }
            else if (name.Contains("WaterSprayer"))
            {
                Cyl(art, "Tank", new Vector3(-0.20f, gy + 0.16f, 0.10f), new Vector3(0.26f, 0.15f, 0.26f), m.waterSprayer);
                Sph(art, "TankTop", new Vector3(-0.20f, gy + 0.32f, 0.10f), new Vector3(0.26f, 0.14f, 0.26f), m.ironTrim);
                Box(art, "Handle", new Vector3(-0.20f, gy + 0.42f, 0.10f), new Vector3(0.05f, 0.14f, 0.20f), m.iron);
                Box(art, "Nozzle", new Vector3(-0.02f, gy + 0.30f, 0.14f), new Vector3(0.30f, 0.045f, 0.045f), m.brass);
                Sph(art, "SprayHead", new Vector3(0.14f, gy + 0.30f, 0.14f), new Vector3(0.07f, 0.09f, 0.09f), m.brass);
                Cyl(art, "SmallCan", new Vector3(0.30f, gy + 0.10f, 0.08f), new Vector3(0.16f, 0.10f, 0.16f), m.waterSprayer);
                Sph(art, "Drop", new Vector3(0.24f, gy + 0.24f, 0.20f), new Vector3(0.05f, 0.08f, 0.05f), m.glowBlue, default, false);
                Sph(art, "Drop2", new Vector3(0.30f, gy + 0.23f, 0.16f), new Vector3(0.04f, 0.06f, 0.04f), m.glowBlue, default, false);
            }
            else if (name.Contains("StormStaff"))
            {
                // staff displayed on two brass hooks, leaning slightly
                Box(art, "StaffRod", new Vector3(-0.06f, gy + 0.30f, 0.06f), new Vector3(0.05f, 0.72f, 0.05f), m.wood, new Vector3(0f, 0f, 14f));
                Sph(art, "StaffCrystal", new Vector3(0.06f, gy + 0.68f, 0.06f), new Vector3(0.16f, 0.22f, 0.16f), m.stormStaff, new Vector3(0f, 0f, 14f));
                Sph(art, "StaffCrystalGlow", new Vector3(0.06f, gy + 0.68f, 0.06f), new Vector3(0.10f, 0.15f, 0.10f), m.glowBlue, new Vector3(0f, 0f, 14f), false);
                Cyl(art, "StaffCollar", new Vector3(0.03f, gy + 0.585f, 0.06f), new Vector3(0.085f, 0.03f, 0.085f), m.brass, new Vector3(0f, 0f, 14f));
                Cyl(art, "StaffBase", new Vector3(-0.15f, gy + 0.02f, 0.10f), new Vector3(0.10f, 0.02f, 0.10f), m.ironTrim);
                Sph(art, "Spark_1", new Vector3(0.20f, gy + 0.52f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), m.glowBlue, default, false);
                Sph(art, "Spark_2", new Vector3(-0.06f, gy + 0.86f, 0.12f), new Vector3(0.04f, 0.04f, 0.04f), m.glowBlue, default, false);
            }
            else if (name.Contains("ManaRootRing"))
            {
                Box(art, "RingCushion", new Vector3(0f, gy + 0.04f, 0.10f), new Vector3(0.36f, 0.08f, 0.30f), m.stencil);
                Cyl(art, "RingDisc", new Vector3(0f, gy + 0.11f, 0.10f), new Vector3(0.28f, 0.035f, 0.28f), m.manaRootRing);
                Cyl(art, "RingHole", new Vector3(0f, gy + 0.135f, 0.10f), new Vector3(0.13f, 0.02f, 0.13f), m.stencil, default, false);
                Sph(art, "RingGem", new Vector3(0f, gy + 0.14f, 0.10f), new Vector3(0.10f, 0.09f, 0.10f), m.glowBlue, default, false);
                // little root sprig beside it
                Sph(art, "RootKnot", new Vector3(-0.34f, gy + 0.05f, 0.14f), new Vector3(0.14f, 0.10f, 0.12f), m.woodAccent);
                Sph(art, "RootLeaf", new Vector3(-0.34f, gy + 0.13f, 0.14f), new Vector3(0.09f, 0.08f, 0.07f), m.manaRootRing, default, false);
            }
            else
            {
                // BagUpgrade: leather satchel + belt pouch + brass buckles
                Sph(art, "Satchel", new Vector3(-0.10f, gy + 0.15f, 0.10f), new Vector3(0.36f, 0.30f, 0.22f), m.bagUpgrade);
                Box(art, "SatchelFlap", new Vector3(-0.10f, gy + 0.22f, 0.20f), new Vector3(0.30f, 0.14f, 0.04f), m.woodAccent);
                Box(art, "SatchelBuckle", new Vector3(-0.10f, gy + 0.17f, 0.225f), new Vector3(0.07f, 0.07f, 0.02f), m.brass, default, false);
                Box(art, "SatchelStrap", new Vector3(0.12f, gy + 0.22f, 0.10f), new Vector3(0.045f, 0.05f, 0.34f), m.rope, new Vector3(24f, 0f, 0f));
                Sph(art, "BeltPouch", new Vector3(0.32f, gy + 0.10f, 0.12f), new Vector3(0.20f, 0.19f, 0.15f), m.woodAccent);
                Box(art, "PouchClasp", new Vector3(0.32f, gy + 0.16f, 0.20f), new Vector3(0.05f, 0.05f, 0.02f), m.brass, default, false);
            }
        }

        // ------------------------------------------------------------------ crafting table

        private static void DisguiseCraftingTable(Transform table)
        {
            Mats m = EnsureMaterials();
            SetBodyMaterial(table, m.woodDark);
            // Local +Z is the back of the workbench (roots at yaw 90 face the player from local -Z).
            Transform art = ArtGroup(table, "CraftArt", Quaternion.identity);

            // tabletop + apron + corner legs + lower shelf
            Box(art, "TableTop", new Vector3(0f, 1.045f, 0f), new Vector3(1.72f, 0.09f, 1.0f), m.wood);
            Box(art, "TableEdge_F", new Vector3(0f, 0.985f, -0.45f), new Vector3(1.6f, 0.08f, 0.03f), m.woodAccent);
            Box(art, "TableEdge_B", new Vector3(0f, 0.985f, 0.45f), new Vector3(1.6f, 0.08f, 0.03f), m.woodAccent);
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(art, "Leg_F" + xi, new Vector3(xi * 0.74f, 0.5f, -0.39f), new Vector3(0.12f, 1.0f, 0.12f), m.woodDark);
                Box(art, "Leg_B" + xi, new Vector3(xi * 0.74f, 0.5f, 0.39f), new Vector3(0.12f, 1.0f, 0.12f), m.woodDark);
            }
            Box(art, "LowerShelf", new Vector3(0f, 0.30f, 0f), new Vector3(1.5f, 0.06f, 0.8f), m.wood);

            // tool board at the back (+Z), facing the player
            for (int xi = -1; xi <= 1; xi += 2)
                Box(art, "RackPost_" + xi, new Vector3(xi * 0.62f, 1.45f, 0.44f), new Vector3(0.08f, 1.0f, 0.08f), m.woodDark);
            Box(art, "RackBoard", new Vector3(0f, 1.58f, 0.44f), new Vector3(1.40f, 0.52f, 0.06f), m.wood);
            Box(art, "RackTrim", new Vector3(0f, 1.86f, 0.44f), new Vector3(1.46f, 0.05f, 0.08f), m.woodAccent);
            // saw
            Box(art, "Saw_Blade", new Vector3(-0.38f, 1.60f, 0.40f), new Vector3(0.44f, 0.13f, 0.025f), m.ironTrim, new Vector3(0f, 0f, -8f));
            Box(art, "Saw_Handle", new Vector3(-0.12f, 1.64f, 0.40f), new Vector3(0.14f, 0.18f, 0.045f), m.woodAccent, new Vector3(0f, 0f, -8f));
            // hammer + chisel
            Box(art, "Hammer_Handle", new Vector3(0.06f, 1.55f, 0.40f), new Vector3(0.05f, 0.44f, 0.045f), m.woodAccent);
            Box(art, "Hammer_Head", new Vector3(0.06f, 1.76f, 0.40f), new Vector3(0.20f, 0.09f, 0.08f), m.iron);
            Box(art, "Chisel_Handle", new Vector3(0.26f, 1.60f, 0.40f), new Vector3(0.04f, 0.22f, 0.04f), m.woodAccent);
            Box(art, "Chisel_Blade", new Vector3(0.26f, 1.47f, 0.40f), new Vector3(0.035f, 0.14f, 0.02f), m.ironTrim);
            // peg row
            for (int i = 0; i < 3; i++) Box(art, "Peg_" + i, new Vector3(0.46f + 0.05f * 0, 1.44f + i * 0.12f, 0.41f), new Vector3(0.03f, 0.03f, 0.05f), m.woodDark, default, false);

            // hanging lantern on the right post (extends toward the player, -Z)
            Box(art, "LanternArm", new Vector3(0.62f, 1.98f, 0.30f), new Vector3(0.04f, 0.04f, 0.34f), m.iron, default, false);
            Box(art, "LanternBody", new Vector3(0.62f, 1.86f, 0.14f), new Vector3(0.10f, 0.14f, 0.10f), m.glowWarm, default, false);
            Box(art, "LanternCap", new Vector3(0.62f, 1.94f, 0.14f), new Vector3(0.13f, 0.03f, 0.13f), m.iron, default, false);

            // tools & materials on the tabletop (top y = 1.09)
            float ty = 1.09f;
            Box(art, "Plank_A", new Vector3(-0.46f, ty + 0.03f, -0.08f), new Vector3(0.62f, 0.06f, 0.30f), m.wood, new Vector3(0f, 12f, 0f));
            Box(art, "Plank_B", new Vector3(-0.44f, ty + 0.085f, -0.04f), new Vector3(0.58f, 0.05f, 0.28f), m.woodDark, new Vector3(0f, -8f, 0f));
            Cyl(art, "RopeCoil", new Vector3(0.50f, ty + 0.035f, 0.22f), new Vector3(0.24f, 0.035f, 0.24f), m.rope);
            Cyl(art, "RopeCoilTop", new Vector3(0.50f, ty + 0.09f, 0.22f), new Vector3(0.18f, 0.025f, 0.18f), m.rope);
            Box(art, "Vice_Base", new Vector3(0.42f, ty + 0.06f, -0.22f), new Vector3(0.22f, 0.12f, 0.18f), m.iron);
            Box(art, "Vice_Jaw", new Vector3(0.42f, ty + 0.14f, -0.22f), new Vector3(0.26f, 0.05f, 0.10f), m.ironTrim);
            Sph(art, "WoodShavings", new Vector3(-0.02f, ty + 0.015f, 0.24f), new Vector3(0.22f, 0.035f, 0.14f), m.rope, new Vector3(0f, 30f, 0f), false);
        }
    }
}
