using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Art pass for the Coop_Test greybox crates (Environment/Props): turns the flat coloured
    /// primitive cubes into wooden / iron-banded crates and plank-topped steps without touching
    /// names, transforms or BoxColliders (all interactions, movement and tests stay identical).
    ///
    /// - Procedural tileable textures: Assets/Art/Environment/Crates/Textures/{Wood_Planks,Metal_Dents}.png
    /// - Materials: Assets/Materials/Crates/M_Crate_*.mat (URP/Lit)
    /// - DisguiseProps() swaps each crate renderer's material and adds a "CrateArt" child group with
    ///   visible-only details (battens, cross braces, iron corner brackets, rope straps, bands,
    ///   rivets, stencil label/ink, plank tops for Step_Low_*). Idempotent.
    ///
    /// Cindy calls CrateArtBuilder.DisguiseProps() once after ApplyHomePalette() in CoopTestSceneBuilder.
    /// Dr.animal does not edit CoopTestSceneBuilder.cs / Coop_Test.unity.
    /// </summary>
    public static class CrateArtBuilder
    {
        public const string ArtDir = "Assets/Art/Environment/Crates";
        public const string TexturesDir = ArtDir + "/Textures";
        public const string MatsDir = "Assets/Materials/Crates";
        public const string PrefabDir = "Assets/Art/Environment/Outdoor/Props";
        public const string WoodTexPath = TexturesDir + "/Wood_Planks.png";
        public const string MetalTexPath = TexturesDir + "/Metal_Dents.png";

        private enum Style { Wood, Accent, Metal, Step }

        private class CrateMats
        {
            public Material wood, woodDark, woodAccent, iron, ironTrim, rope, stencil, stencilInk;
        }

        private static CrateMats _mats;

        // ------------------------------------------------------------------ menu entries

        [MenuItem("ChromaDemo/Art/Crates/Rebuild Crate Materials")]
        public static void BuildMaterials()
        {
            Directory.CreateDirectory(ArtDir);
            Directory.CreateDirectory(TexturesDir);
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();
            _mats = null;
            EnsureMaterials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CrateArtBuilder] Built crate materials in " + MatsDir);
        }

        [MenuItem("ChromaDemo/Art/Crates/Disguise Active Scene Crates")]
        public static void DisguiseMenu()
        {
            int n = DisguiseProps();
            Debug.Log("[CrateArtBuilder] Disguised " + n + " crates in the active scene (save the scene to keep it).");
        }

        /// <summary>
        /// Builds the 4 standalone visual crate prefabs under Assets/Art/Environment/Outdoor/Props/
        /// (Crate_Wood, Crate_Accent, Crate_Metal, Step_Low). Natural size 1 x 1 x 1 m (plus ~2 cm
        /// proud details), pivot at the base centre (y = 0), front/stencil face = +Z, no colliders.
        /// Cindy's builder can drop them at each greybox prop's position/rotation/scale (with
        /// y = base centre) and disable the greybox MeshRenderer, keeping the BoxCollider.
        /// </summary>
        [MenuItem("ChromaDemo/Art/Crates/Rebuild Crate Prefabs")]
        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();
            CrateMats mats = EnsureMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                BuildCratePrefab("Crate_Wood", Style.Wood, mats);
                BuildCratePrefab("Crate_Accent", Style.Accent, mats);
                BuildCratePrefab("Crate_Metal", Style.Metal, mats);
                BuildCratePrefab("Step_Low", Style.Step, mats);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CrateArtBuilder] Built crate prefabs in " + PrefabDir);
        }

        private static Material BaseMatFor(Style style, CrateMats m)
        {
            switch (style)
            {
                case Style.Accent: return m.woodAccent;
                case Style.Metal: return m.iron;
                case Style.Step: return m.iron;
                default: return m.wood;
            }
        }

        private static void BuildCratePrefab(string prefabName, Style style, CrateMats m)
        {
            var root = new GameObject(prefabName);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.5f, 0f); // cube centre -> pivot at base centre y=0

            GameObject baseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseGo.name = "Base";
            baseGo.transform.SetParent(visual, false);
            baseGo.transform.localPosition = Vector3.zero;
            baseGo.transform.localRotation = Quaternion.identity;
            baseGo.transform.localScale = Vector3.one;
            Collider bc = baseGo.GetComponent<Collider>();
            if (bc != null) Object.DestroyImmediate(bc);
            baseGo.GetComponent<MeshRenderer>().sharedMaterial = BaseMatFor(style, m);

            var art = new GameObject("CrateArt").transform;
            art.SetParent(visual, false);
            art.localPosition = Vector3.zero;
            art.localRotation = Quaternion.identity;
            art.localScale = Vector3.one;
            switch (style)
            {
                case Style.Wood: BuildWoodCrate(art, m); break;
                case Style.Accent: BuildAccentCrate(art, m); break;
                case Style.Metal: BuildMetalCrate(art, m); break;
                case Style.Step: BuildStep(art, m); break;
            }

            string path = PrefabDir + "/" + prefabName + ".prefab";
            bool ok;
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            Object.DestroyImmediate(root);
            if (!ok || asset == null) Debug.LogError("[CrateArtBuilder] Failed to save " + path);
            else Debug.Log("[CrateArtBuilder] Built " + path);
        }

        // ------------------------------------------------------------------ public API for Cindy's builder

        /// <summary>
        /// Finds "Environment/Props" in the active scene and disguises every child crate/step.
        /// Returns the number of props processed. Keeps names, transforms and colliders untouched.
        /// </summary>
        public static int DisguiseProps()
        {
            GameObject env = GameObject.Find("Environment");
            if (env == null) return 0;
            Transform props = env.transform.Find("Props");
            if (props == null) return 0;
            return DisguiseProps(props);
        }

        public static int DisguiseProps(Transform propsRoot)
        {
            CrateMats mats = EnsureMaterials();
            int count = 0;
            foreach (Transform crate in propsRoot)
            {
                if (crate.GetComponent<Renderer>() == null) continue;
                DisguiseCrate(crate, mats);
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ procedural textures

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }

        private static float ValueNoise(float x, float y, int p, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int pp = Mathf.Max(1, p);
            int x0 = ((xi % pp) + pp) % pp, x1 = (x0 + 1) % pp;
            int y0 = ((yi % pp) + pp) % pp, y1 = (y0 + 1) % pp;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // Tileable wood planks: 4 horizontal boards per tile, dark seams, lengthwise grain, a few knots.
        private static void WriteWoodPlanks(string path)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            int plankH = size / 4;
            for (int y = 0; y < size; y++)
            {
                int plank = y / plankH;
                float rowV = (float)(y % plankH) / plankH;      // 0 at bottom of board .. 1 top
                float plankTone = 0.90f + 0.12f * Hash(plank, 7, 3) - 0.06f;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    // grain: long horizontal streaks + finer streaks
                    float g1 = ValueNoise(u * 2f, v * 26f, 2, 11) * 0.5f + ValueNoise(u * 4f, v * 52f, 4, 17) * 0.5f;
                    float g2 = ValueNoise(u * 8f, v * 96f, 8, 29);
                    float val = 0.74f + (g1 - 0.5f) * 0.26f + (g2 - 0.5f) * 0.12f;
                    // plank seam (dark groove) at board edges
                    if (rowV < 0.045f || rowV > 0.955f) val *= 0.42f;
                    else if (rowV < 0.10f || rowV > 0.90f) val *= 0.86f;
                    // occasional nail dots near board ends
                    if ((rowV > 0.16f && rowV < 0.26f) || (rowV > 0.74f && rowV < 0.84f))
                    {
                        float nx = Mathf.Min(Mathf.Abs(u - 0.06f), Mathf.Abs(u - 0.94f));
                        if (nx < 0.012f) val *= 0.55f;
                    }
                    val *= plankTone;
                    val = Mathf.Clamp(val, 0.28f, 1.0f);
                    px[y * size + x] = new Color(Mathf.Clamp01(val * 1.03f), val, Mathf.Clamp01(val * 0.94f));
                }
            }
            SaveTexture(tex, px, path, 256, TextureWrapMode.Repeat);
        }

        // Subtle tileable hammered-metal noise (neutral grey).
        private static void WriteMetalDents(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float n1 = ValueNoise(u * 4f, v * 4f, 4, 5);
                    float n2 = ValueNoise(u * 12f, v * 12f, 12, 9);
                    float val = 0.86f + (n1 - 0.5f) * 0.16f + (n2 - 0.5f) * 0.10f + (Hash(x, y, 3) - 0.5f) * 0.04f;
                    val = Mathf.Clamp(val, 0.62f, 1.0f);
                    px[y * size + x] = new Color(val, val, val);
                }
            }
            SaveTexture(tex, px, path, 128, TextureWrapMode.Repeat);
        }

        private static void SaveTexture(Texture2D tex, Color[] px, string path, int maxSize, TextureWrapMode wrap)
        {
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = wrap;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = maxSize;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 2;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic, Texture2D tex, float tiling)
        {
            string path = MatsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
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
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            else
            {
                mat.SetTexture("_BaseMap", null);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static CrateMats EnsureMaterials()
        {
            if (_mats != null) return _mats;
            Directory.CreateDirectory(ArtDir);
            Directory.CreateDirectory(TexturesDir);
            Directory.CreateDirectory(MatsDir);
            if (!File.Exists(WoodTexPath)) WriteWoodPlanks(WoodTexPath);
            if (!File.Exists(MetalTexPath)) WriteMetalDents(MetalTexPath);
            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodTexPath);
            Texture2D metalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MetalTexPath);
            if (woodTex == null) { WriteWoodPlanks(WoodTexPath); woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodTexPath); }
            if (metalTex == null) { WriteMetalDents(MetalTexPath); metalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MetalTexPath); }

            _mats = new CrateMats
            {
                wood = Mat("M_Crate_Wood", new Color(0.62f, 0.46f, 0.27f), 0.08f, 0f, woodTex, 1f),
                woodDark = Mat("M_Crate_WoodDark", new Color(0.47f, 0.33f, 0.19f), 0.08f, 0f, woodTex, 1f),
                woodAccent = Mat("M_Crate_WoodAccent", new Color(0.58f, 0.33f, 0.19f), 0.10f, 0f, woodTex, 1f),
                iron = Mat("M_Crate_Iron", new Color(0.25f, 0.26f, 0.30f), 0.38f, 0.65f, metalTex, 2f),
                ironTrim = Mat("M_Crate_IronTrim", new Color(0.38f, 0.39f, 0.43f), 0.50f, 0.75f, metalTex, 2f),
                rope = Mat("M_Crate_Rope", new Color(0.64f, 0.53f, 0.33f), 0.05f, 0f, null, 1f),
                stencil = Mat("M_Crate_Stencil", new Color(0.88f, 0.83f, 0.70f), 0.05f, 0f, null, 1f),
                stencilInk = Mat("M_Crate_StencilInk", new Color(0.26f, 0.19f, 0.12f), 0.05f, 0f, null, 1f),
            };
            return _mats;
        }

        // ------------------------------------------------------------------ disguise

        private static Style StyleFor(Transform crate, Renderer renderer)
        {
            if (crate.name.StartsWith("Step_Low")) return Style.Step;
            string matName = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "";
            if (matName.Contains("Metal")) return Style.Metal;
            if (matName.Contains("Accent")) return Style.Accent;
            return Style.Wood;
        }

        private static void DisguiseCrate(Transform crate, CrateMats m)
        {
            Renderer renderer = crate.GetComponent<Renderer>();
            Style style = StyleFor(crate, renderer);

            switch (style)
            {
                case Style.Metal: renderer.sharedMaterial = m.iron; break;
                case Style.Accent: renderer.sharedMaterial = m.woodAccent; break;
                case Style.Wood: renderer.sharedMaterial = m.wood; break;
                case Style.Step: renderer.sharedMaterial = crate.name == "Step_Low_1" ? m.woodDark : m.iron; break;
            }

            Transform old = crate.Find("CrateArt");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var art = new GameObject("CrateArt").transform;
            art.SetParent(crate, false);
            art.localPosition = Vector3.zero;
            art.localRotation = Quaternion.identity;
            art.localScale = Vector3.one;

            switch (style)
            {
                case Style.Wood: BuildWoodCrate(art, m); break;
                case Style.Accent: BuildAccentCrate(art, m); break;
                case Style.Metal: BuildMetalCrate(art, m); break;
                case Style.Step: BuildStep(art, m); break;
            }
        }

        private static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CornerBrackets(Transform parent, CrateMats m, float s = 0.11f)
        {
            float o = 0.5f - s * 0.45f;
            Box(parent, "Bracket_FL", new Vector3(-o, o, o), new Vector3(s, s, s), m.ironTrim);
            Box(parent, "Bracket_FR", new Vector3(o, o, o), new Vector3(s, s, s), m.ironTrim);
            Box(parent, "Bracket_BL", new Vector3(-o, o, -o), new Vector3(s, s, s), m.ironTrim);
            Box(parent, "Bracket_BR", new Vector3(o, o, -o), new Vector3(s, s, s), m.ironTrim);
        }

        private static void Stencil(Transform parent, CrateMats m, float y)
        {
            Box(parent, "Stencil_Plate", new Vector3(0f, y, 0.508f), new Vector3(0.28f, 0.20f, 0.014f), m.stencil);
            Box(parent, "Stencil_Ink_Bar", new Vector3(0f, y, 0.516f), new Vector3(0.17f, 0.035f, 0.006f), m.stencilInk);
            Box(parent, "Stencil_Ink_Mark", new Vector3(0.05f, y, 0.516f), new Vector3(0.035f, 0.11f, 0.006f), m.stencilInk);
        }

        // Wooden shipping crate: battens on all four sides, X cross-braces front/back, iron corners, stencil.
        private static void BuildWoodCrate(Transform art, CrateMats m)
        {
            float e = 0.506f, t = 0.024f, bw = 0.085f;
            // horizontal battens top/bottom on front & back
            for (int zi = -1; zi <= 1; zi += 2)
            {
                Box(art, "Batten_FTop", new Vector3(0f, 0.452f, zi * e), new Vector3(1.02f, bw, t), m.woodDark);
                Box(art, "Batten_FBot", new Vector3(0f, -0.452f, zi * e), new Vector3(1.02f, bw, t), m.woodDark);
            }
            // horizontal battens on left & right sides
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(art, "Batten_STop", new Vector3(xi * e, 0.452f, 0f), new Vector3(t, bw, 1.02f), m.woodDark);
                Box(art, "Batten_SBot", new Vector3(xi * e, -0.452f, 0f), new Vector3(t, bw, 1.02f), m.woodDark);
            }
            // X cross braces front & back
            for (int zi = -1; zi <= 1; zi += 2)
            {
                float z = zi * (e - 0.006f);
                Box(art, "Brace_A", new Vector3(0f, 0f, z), new Vector3(1.06f, 0.075f, 0.018f), m.woodDark, new Vector3(0f, 0f, 38f * zi));
                Box(art, "Brace_B", new Vector3(0f, 0f, z), new Vector3(1.06f, 0.075f, 0.018f), m.woodDark, new Vector3(0f, 0f, -38f * zi));
            }
            CornerBrackets(art, m);
            Stencil(art, m, 0.08f);
        }

        // Darker accent crate bound with rope straps.
        private static void BuildAccentCrate(Transform art, CrateMats m)
        {
            // two vertical rope straps wrapping top/front/back + one horizontal band
            Box(art, "Rope_V1", new Vector3(-0.24f, 0f, 0f), new Vector3(0.085f, 1.03f, 1.03f), m.rope);
            Box(art, "Rope_V2", new Vector3(0.24f, 0f, 0f), new Vector3(0.085f, 1.03f, 1.03f), m.rope);
            Box(art, "Rope_H", new Vector3(0f, -0.06f, 0f), new Vector3(1.03f, 0.08f, 1.03f), m.rope);
            CornerBrackets(art, m, 0.10f);
            Box(art, "Stencil_Plate", new Vector3(0f, 0.24f, 0.508f), new Vector3(0.24f, 0.16f, 0.014f), m.stencil);
            Box(art, "Stencil_Ink_Bar", new Vector3(0f, 0.24f, 0.516f), new Vector3(0.14f, 0.032f, 0.006f), m.stencilInk);
        }

        // Iron-banded metal crate: two belts, rivets, top plate, stencil.
        private static void BuildMetalCrate(Transform art, CrateMats m)
        {
            float[] ys = { -0.30f, 0.30f };
            for (int i = 0; i < ys.Length; i++)
            {
                float y = ys[i];
                Box(art, "Band_" + i, new Vector3(0f, y, 0f), new Vector3(1.035f, 0.09f, 1.035f), m.ironTrim);
                for (int xi = -1; xi <= 1; xi += 2)
                {
                    Box(art, "Rivet_F" + i + (xi > 0 ? "R" : "L"), new Vector3(xi * 0.33f, y, 0.522f), new Vector3(0.05f, 0.05f, 0.02f), m.ironTrim);
                    Box(art, "Rivet_B" + i + (xi > 0 ? "R" : "L"), new Vector3(xi * 0.33f, y, -0.522f), new Vector3(0.05f, 0.05f, 0.02f), m.ironTrim);
                }
                Box(art, "Rivet_S" + i + "A", new Vector3(0.522f, y, 0f), new Vector3(0.02f, 0.05f, 0.05f), m.ironTrim);
                Box(art, "Rivet_S" + i + "B", new Vector3(-0.522f, y, 0f), new Vector3(0.02f, 0.05f, 0.05f), m.ironTrim);
            }
            Box(art, "Top_Plate", new Vector3(0f, 0.508f, 0f), new Vector3(0.52f, 0.016f, 0.52f), m.ironTrim);
            Stencil(art, m, 0.0f);
        }

        // Low step / platform: iron frame with plank top strips and a painted front strip.
        private static void BuildStep(Transform art, CrateMats m)
        {
            for (int i = 0; i < 4; i++)
            {
                float z = -0.36f + i * 0.24f;
                Box(art, "Plank_" + i, new Vector3(0f, 0.508f, z), new Vector3(0.94f, 0.028f, 0.20f), m.woodDark);
            }
            float e = 0.506f;
            for (int zi = -1; zi <= 1; zi += 2)
            {
                Box(art, "Trim_F" + zi, new Vector3(0f, 0.25f, zi * e), new Vector3(1.02f, 0.14f, 0.022f), m.ironTrim);
                Box(art, "Trim_B" + zi, new Vector3(0f, -0.25f, zi * e), new Vector3(1.02f, 0.14f, 0.022f), m.ironTrim);
            }
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(art, "Trim_L" + xi, new Vector3(xi * e, 0.25f, 0f), new Vector3(0.022f, 0.14f, 1.02f), m.ironTrim);
                Box(art, "Trim_R" + xi, new Vector3(xi * e, -0.25f, 0f), new Vector3(0.022f, 0.14f, 1.02f), m.ironTrim);
            }
            Box(art, "Stencil_Plate", new Vector3(0f, 0f, 0.512f), new Vector3(0.26f, 0.18f, 0.014f), m.stencil);
            Box(art, "Stencil_Ink_Bar", new Vector3(0f, 0f, 0.520f), new Vector3(0.16f, 0.035f, 0.006f), m.stencilInk);
        }
    }
}
