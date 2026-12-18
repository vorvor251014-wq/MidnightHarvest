using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Chessboard farm plots art pass for Coop_Test (Farm/Plots/Plot_0..7):
    ///  - alternating light / dark tilled-soil squares (checkerboard, (row + col) % 2) with a
    ///    procedural furrowed-soil texture + a thin wooden frame around every square;
    ///  - updates each plot's FarmPlotView drySoilMaterial / wetSoilMaterial (SerializedObject) to
    ///    the matching checker materials so the existing dry/wet + crop logic keeps working unchanged;
    ///  - adds an inactive "LockOverlay" child to every plot (dark mossy cover, weed tufts, wooden
    ///    sign with a gold padlock) — Cindy's lock logic just toggles
    ///    plot.Find("LockOverlay").gameObject.SetActive(locked).
    /// Keeps names, transforms, BoxColliders and FarmPlotView untouched. Idempotent.
    /// </summary>
    public static class FarmBoardArtBuilder
    {
        public const string MatsDir = "Assets/Materials/Farm";
        public const string TexDir = "Assets/Art/Environment/Crates/Textures";
        public const string FurrowTexPath = TexDir + "/Furrow_Soil.png";
        public const string FarmArtDir = "Assets/Art/Environment/Farm";
        public const string FarmMeshDir = FarmArtDir + "/Meshes";
        public const string FarmTexDir = FarmArtDir + "/Textures";
        public const string MossTexPath = FarmTexDir + "/Moss_Cover.png";
        public const string LightMatName = "M_FarmSoilCheckerLight";
        public const string DarkMatName = "M_FarmSoilCheckerDark";
        public const string LightWetMatName = "M_FarmSoilCheckerLightWet";
        public const string DarkWetMatName = "M_FarmSoilCheckerDarkWet";
        public const int PlotColumns = 4;

        private class FMats
        {
            public Material light, dark, lightWet, darkWet, frame, cover, grass, gold, woodDark, stencil, ironTrim, iron, wood;
            public Material mossLight, mossDark;
        }
        private static FMats _mats;

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }
        private static float ValueNoise(float x, float y, int p, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi; fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int pp = Mathf.Max(1, p);
            int x0 = ((xi % pp) + pp) % pp, x1 = (x0 + 1) % pp, y0 = ((yi % pp) + pp) % pp, y1 = (y0 + 1) % pp;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        // Tileable furrowed soil: 4 horizontal ridges per tile + grain (neutral warm grey, avg ~0.8).
        private static void WriteFurrowSoil(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                float ridge = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 2f * 4f); // 4 ridges
                ridge = Mathf.Pow(ridge, 0.7f);
                for (int x = 0; x < size; x++)
                {
                    float n = (ValueNoise(x * 0.09f, y * 0.09f, 16, 5) - 0.5f) * 0.22f + (Hash(x, y, 9) - 0.5f) * 0.12f;
                    float clod = Hash(x / 3 + 17, y / 3 + 5, 21) > 0.86f ? -0.08f : 0f;
                    float val = Mathf.Clamp(0.66f + ridge * 0.26f + n + clod, 0.35f, 1f);
                    px[y * size + x] = new Color(Mathf.Clamp01(val * 1.04f), val, Mathf.Clamp01(val * 0.9f));
                }
            }
            tex.SetPixels(px); tex.Apply();
            Directory.CreateDirectory(TexDir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear; ti.maxTextureSize = 128; ti.mipmapEnabled = true; ti.anisoLevel = 2;
                ti.SaveAndReimport();
            }
        }

        // Tileable mottled moss for the lightweight locked-field covers (128x128, neutral green-grey).
        private static void WriteMoss(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = ValueNoise(x * 0.11f, y * 0.11f, 16, 31) * 0.55f
                              + ValueNoise(x * 0.33f, y * 0.33f, 32, 47) * 0.30f
                              + Hash(x / 2, y / 2, 13) * 0.15f;
                    float v = Mathf.Clamp(0.62f + (n - 0.5f) * 0.9f, 0.28f, 1f);
                    px[y * size + x] = new Color(Mathf.Clamp01(v * 0.94f), v, Mathf.Clamp01(v * 0.82f));
                }
            }
            tex.SetPixels(px); tex.Apply();
            Directory.CreateDirectory(FarmTexDir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear; ti.maxTextureSize = 128; ti.mipmapEnabled = true; ti.anisoLevel = 2;
                ti.SaveAndReimport();
            }
        }

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Texture2D tex = null, float tx = 1f, float ty = 1f)
        {
            string path = MatsDir + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", new Vector2(tx, ty)); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Crate(string name)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Crates/" + name + ".mat");
            if (m == null) { CrateArtBuilder.BuildMaterials(); m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Crates/" + name + ".mat"); }
            return m;
        }

        private static FMats EnsureMaterials()
        {
            if (_mats != null) return _mats;
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();
            if (!File.Exists(FurrowTexPath)) WriteFurrowSoil(FurrowTexPath);
            Texture2D furrow = AssetDatabase.LoadAssetAtPath<Texture2D>(FurrowTexPath);
            if (furrow == null) { WriteFurrowSoil(FurrowTexPath); furrow = AssetDatabase.LoadAssetAtPath<Texture2D>(FurrowTexPath); }
            if (!File.Exists(MossTexPath)) WriteMoss(MossTexPath);
            Texture2D moss = AssetDatabase.LoadAssetAtPath<Texture2D>(MossTexPath);
            if (moss == null) { WriteMoss(MossTexPath); moss = AssetDatabase.LoadAssetAtPath<Texture2D>(MossTexPath); }
            _mats = new FMats
            {
                mossLight = Mat("M_FarmMossLight", new Color(0.34f, 0.46f, 0.20f), 0.04f, 0f, moss, 1f, 1f),
                mossDark = Mat("M_FarmMossDark", new Color(0.24f, 0.35f, 0.15f), 0.04f, 0f, moss, 1f, 1f),
                light = Mat(LightMatName, new Color(0.62f, 0.50f, 0.34f), 0.04f, 0f, furrow, 1.0f, 1.0f),
                dark = Mat(DarkMatName, new Color(0.36f, 0.27f, 0.18f), 0.04f, 0f, furrow, 1.0f, 1.0f),
                lightWet = Mat(LightWetMatName, new Color(0.40f, 0.31f, 0.20f), 0.14f, 0f, furrow, 1.0f, 1.0f),
                darkWet = Mat(DarkWetMatName, new Color(0.20f, 0.145f, 0.095f), 0.14f, 0f, furrow, 1.0f, 1.0f),
                frame = Mat("M_FarmBoardFrame", new Color(0.46f, 0.31f, 0.18f), 0.06f, 0f, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Environment/Crates/Textures/Wood_Planks.png"), 1f, 1f),
                cover = Mat("M_FarmLockedCover", new Color(0.18f, 0.21f, 0.12f), 0.03f),
                grass = Mat("M_FarmLockedGrass", new Color(0.30f, 0.44f, 0.18f), 0.04f),
                gold = Mat("M_FarmLockGold", new Color(0.86f, 0.68f, 0.28f), 0.5f, 0.5f),
                woodDark = Crate("M_Crate_WoodDark"),
                wood = Crate("M_Crate_Wood"),
                stencil = Crate("M_Crate_Stencil"),
                ironTrim = Crate("M_Crate_IronTrim"),
                iron = Crate("M_Crate_Iron"),
            };
            return _mats;
        }

        // ------------------------------------------------------------------ primitive helpers

        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n; go.transform.SetParent(p, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = size;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (!sh) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool sh = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = n; go.transform.SetParent(p, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (!sh) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ public API

        [MenuItem("ChromaDemo/Art/Farm/Rebuild Farm Board Materials")]
        public static void BuildMaterials()
        {
            _mats = null;
            EnsureMaterials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FarmBoardArtBuilder] Built farm board materials in " + MatsDir);
        }

        [MenuItem("ChromaDemo/Art/Farm/Disguise Active Scene Plots (Chessboard)")]
        public static void DisguiseMenu()
        {
            int n = DisguisePlots();
            Debug.Log("[FarmBoardArtBuilder] Disguised " + n + " farm plots in the active scene (save the scene to keep it).");
        }

        /// <summary>
        /// Applies the chessboard look (materials + frame + inactive LockOverlay) to Farm/Plots in
        /// the active scene. Call after FarmAreaBuilder.BuildPlots() in CoopTestSceneBuilder.
        /// </summary>
        public static int DisguisePlots()
        {
            GameObject farm = GameObject.Find("Farm");
            Transform plots = farm != null ? farm.transform.Find("Plots") : null;
            if (plots == null) return 0;
            return DisguisePlots(plots);
        }

        // Works for ANY grid layout (8 = 2x4, 16 = 4x4, changed pitches / plot sizes ...):
        // the checker parity is derived from each plot's actual grid position (distinct x / z ranks,
        // falling back to index / FarmAreaBuilder.PlotColumns when all plots sit on one spot), and the
        // wooden frame + LockOverlay are sized from the plot's own Soil cube / BoxCollider.
        public static int DisguisePlots(Transform plotsRoot)
        {
            FMats m = EnsureMaterials();

            var plots = new List<Transform>();
            var indices = new List<int>();
            var xs = new List<float>();
            var zs = new List<float>();
            for (int i = 0; i < plotsRoot.childCount; i++)
            {
                Transform plot = plotsRoot.GetChild(i);
                if (!plot.name.StartsWith("Plot_")) continue;
                int index = plots.Count;
                int parsed;
                if (int.TryParse(plot.name.Substring(5), out parsed)) index = parsed;
                plots.Add(plot);
                indices.Add(index);
                Vector3 lp = plot.localPosition;
                xs.Add(lp.x);
                zs.Add(lp.z);
            }
            if (plots.Count == 0) return 0;

            // metrics + grid parity for every plot (rows clustered by z, columns ordered by x inside a row)
            int n = plots.Count;
            var sxArr = new float[n];
            var szArr = new float[n];
            var soilArr = new float[n];
            for (int k = 0; k < n; k++) PlotMetrics(plots[k], out sxArr[k], out szArr[k], out soilArr[k]);

            int[] rows, cols;
            bool usePositions = DistinctCount(xs) > 1 || DistinctCount(zs) > 1;
            if (usePositions)
            {
                float avgSz = 1.1f;
                float sum = 0f;
                for (int k = 0; k < n; k++) sum += szArr[k];
                avgSz = sum / n;
                AssignGrid(xs, zs, Mathf.Max(0.3f, avgSz * 0.4f), out rows, out cols);
            }
            else
            {
                int fallbackColumns = Mathf.Max(1, FarmAreaBuilder.PlotColumns);
                rows = new int[n];
                cols = new int[n];
                for (int k = 0; k < n; k++)
                {
                    rows[k] = indices[k] / fallbackColumns;
                    cols[k] = indices[k] % fallbackColumns;
                }
            }

            int count = 0;
            for (int k = 0; k < n; k++)
            {
                Transform plot = plots[k];
                bool light = ((rows[k] + cols[k]) % 2) == 0;
                Material dry = light ? m.light : m.dark;
                Material wet = light ? m.lightWet : m.darkWet;
                float sx = sxArr[k], sz = szArr[k], soilH = soilArr[k];

                Transform soilT = plot.Find("Soil");
                Renderer soil = soilT != null ? soilT.GetComponent<Renderer>() : null;
                if (soil != null) soil.sharedMaterial = dry;
                FarmPlotView view = plot.GetComponent<FarmPlotView>();
                if (view != null)
                {
                    var so = new SerializedObject(view);
                    SerializedProperty dryP = so.FindProperty("drySoilMaterial");
                    SerializedProperty wetP = so.FindProperty("wetSoilMaterial");
                    if (dryP != null) dryP.objectReferenceValue = dry;
                    if (wetP != null) wetP.objectReferenceValue = wet;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                BuildCheckerArt(plot, m, sx, sz, soilH);
                BuildLockOverlay(plot, m, sx, sz, soilH);
                count++;
            }
            return count;
        }

        private static int DistinctCount(List<float> values, float tol = 0.05f)
        {
            var distinct = new List<float>();
            for (int i = 0; i < values.Count; i++)
            {
                bool found = false;
                for (int j = 0; j < distinct.Count; j++)
                {
                    if (Mathf.Abs(distinct[j] - values[i]) <= tol) { found = true; break; }
                }
                if (!found) distinct.Add(values[i]);
            }
            return distinct.Count;
        }

        // Groups plots into rows by their z coordinate (within rowTol), orders the rows by z, then
        // numbers the columns 0..k-1 by x inside each row. Works for any rectangular grid (2x4, 4x4,
        // 26 plots, 3 rows of 9 ...) and for staggered rows; the checker parity is (row + col) % 2.
        private static void AssignGrid(List<float> xs, List<float> zs, float rowTol, out int[] rows, out int[] cols)
        {
            int n = xs.Count;
            rows = new int[n];
            cols = new int[n];
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                float dz = zs[a] - zs[b];
                if (Mathf.Abs(dz) > 1e-4f) return dz < 0f ? -1 : 1;
                float dx = xs[a] - xs[b];
                if (Mathf.Abs(dx) > 1e-4f) return dx < 0f ? -1 : 1;
                return a.CompareTo(b);
            });
            var rowList = new List<List<int>>();
            for (int i = 0; i < n; i++)
            {
                int idx = order[i];
                if (rowList.Count == 0 || Mathf.Abs(zs[idx] - zs[rowList[rowList.Count - 1][0]]) > rowTol)
                {
                    rowList.Add(new List<int>());
                }
                rowList[rowList.Count - 1].Add(idx);
            }
            for (int r = 0; r < rowList.Count; r++)
            {
                List<int> row = rowList[r];
                row.Sort((a, b) =>
                {
                    float dx = xs[a] - xs[b];
                    if (Mathf.Abs(dx) > 1e-4f) return dx < 0f ? -1 : 1;
                    return a.CompareTo(b);
                });
                for (int c = 0; c < row.Count; c++)
                {
                    rows[row[c]] = r;
                    cols[row[c]] = c;
                }
            }
        }

        // Footprint (x, z) and height of a plot's Soil cube; falls back to FarmAreaBuilder defaults.
        private static void PlotMetrics(Transform plot, out float sx, out float sz, out float soilH)
        {
            sx = FarmAreaBuilder.PlotSize;
            sz = FarmAreaBuilder.PlotSize;
            soilH = FarmAreaBuilder.SoilHeight;
            Transform soilT = plot.Find("Soil");
            if (soilT != null)
            {
                Vector3 ls = soilT.localScale;
                if (ls.x > 0.05f) sx = ls.x;
                if (ls.z > 0.05f) sz = ls.z;
                if (ls.y > 0.02f) soilH = ls.y;
                return;
            }
            BoxCollider bc = plot.GetComponent<BoxCollider>();
            if (bc != null && bc.size.x > 0.05f && bc.size.z > 0.05f)
            {
                sx = bc.size.x;
                sz = bc.size.z;
            }
        }

        private static Transform Group(Transform owner, string name)
        {
            Transform old = owner.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = new GameObject(name).transform;
            t.SetParent(owner, false);
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            return t;
        }

        // Thin wooden frame sized to the plot's soil square (sx x sz, top at soilH).
        private static void BuildCheckerArt(Transform plot, FMats m, float sx, float sz, float soilH)
        {
            Transform art = Group(plot, "CheckerArt");
            const float bar = 0.08f;
            float hx = sx * 0.5f, hz = sz * 0.5f;
            float innerOff = 0.035f;   // rail centre sits just outside the soil edge (0.585 for a 1.1 m plot)
            float cornerOff = 0.02f;   // corner post centre (0.57 for a 1.1 m plot)
            float frameY = soilH * 0.5f;
            float cornerY = soilH * 0.6f;
            // frame strips flush with the soil edge
            Box(art, "Frame_N", new Vector3(0f, frameY, hz + innerOff), new Vector3(sx + 0.12f, soilH, bar), m.frame);
            Box(art, "Frame_S", new Vector3(0f, frameY, -(hz + innerOff)), new Vector3(sx + 0.12f, soilH, bar), m.frame);
            Box(art, "Frame_E", new Vector3(hx + innerOff, frameY, 0f), new Vector3(bar, soilH, sz + 0.12f), m.frame);
            Box(art, "Frame_W", new Vector3(-(hx + innerOff), frameY, 0f), new Vector3(bar, soilH, sz + 0.12f), m.frame);
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    Box(art, "FrameCorner" + cx + "_" + cz, new Vector3(cx * (hx + cornerOff), cornerY, cz * (hz + cornerOff)), new Vector3(0.12f, 0.26f, 0.12f), m.woodDark);
        }

        // Inactive "LockOverlay": mossy dark cover + weeds + wooden sign with a gold padlock.
        // Cover / weed positions scale with the plot; the sign keeps its 1.1 m proportions and sits
        // just outside the plot's front (+Z) edge.
        private static void BuildLockOverlay(Transform plot, FMats m, float sx, float sz, float soilH)
        {
            Transform ov = Group(plot, "LockOverlay");
            float coverY = soilH + 0.025f;
            Box(ov, "Cover", new Vector3(0f, coverY, 0f), new Vector3(Mathf.Max(0.2f, sx - 0.04f), 0.05f, Mathf.Max(0.2f, sz - 0.04f)), m.cover);
            // weed tufts (authored for a 1.1 m plot, scaled to the current footprint)
            float[,] tufts =
            {
                { -0.32f, 0.18f }, { 0.05f, 0.30f }, { 0.34f, 0.10f }, { -0.18f, -0.22f }, { 0.24f, -0.30f }, { -0.38f, -0.08f },
            };
            float kx = sx / 1.1f, kz = sz / 1.1f;
            float weedY = soilH + 0.10f;
            for (int i = 0; i < tufts.GetLength(0); i++)
            {
                float s = 0.26f + (i % 3) * 0.05f;
                Sph(ov, "Weed" + i, new Vector3(tufts[i, 0] * kx, weedY, tufts[i, 1] * kz), new Vector3(s, s * 0.85f, s), m.grass, new Vector3(0f, i * 37f, 0f));
            }
            // wooden lock sign on the front (+Z) edge
            float zSign = sz * 0.5f + 0.03f;
            Box(ov, "SignPost", new Vector3(0f, 0.42f, zSign), new Vector3(0.07f, 0.84f, 0.07f), m.woodDark);
            Box(ov, "SignBoard", new Vector3(0f, 0.94f, zSign), new Vector3(0.64f, 0.40f, 0.06f), m.wood);
            Box(ov, "SignPlate", new Vector3(0f, 0.94f, zSign + 0.035f), new Vector3(0.50f, 0.28f, 0.02f), m.stencil);
            // gold padlock (body + U shackle + keyhole)
            float zLock = zSign + 0.065f;
            Box(ov, "LockBody", new Vector3(0f, 0.91f, zLock), new Vector3(0.20f, 0.17f, 0.06f), m.gold);
            Box(ov, "LockShackleTop", new Vector3(0f, 1.025f, zLock), new Vector3(0.15f, 0.04f, 0.055f), m.ironTrim);
            Box(ov, "LockShackleL", new Vector3(-0.055f, 0.985f, zLock), new Vector3(0.04f, 0.09f, 0.055f), m.ironTrim);
            Box(ov, "LockShackleR", new Vector3(0.055f, 0.985f, zLock), new Vector3(0.04f, 0.09f, 0.055f), m.ironTrim);
            Box(ov, "LockKeyhole", new Vector3(0f, 0.905f, zLock + 0.035f), new Vector3(0.04f, 0.065f, 0.02f), m.iron, default, false);
            ov.gameObject.SetActive(false);
        }

        // ==========================================================================================
        // v3: lightweight multi-field art (Farm/Field_0..Field_N, 4x6 / 4x4 cells = 184 cells total)
        // ------------------------------------------------------------------------------------------
        // Per cell (3 renderers instead of ~23):
        //   Soil (cube, checker material), Crop (cube, disabled), CheckerArt (ONE combined wooden
        //   frame+corner mesh, shared mesh asset).
        // Free field: no LockOverlay at all.
        // Locked field: every cell's LockOverlay = 1 moss slab (M_FarmMossLight/Dark) + ONE big
        //   "FieldLockSign" (sign board, posts, gold padlock, weeds) parented under the anchor
        //   cell's LockOverlay — FarmPlotView toggles LockOverlay by the cell's locked state, and
        //   the whole field unlocks together, so the slab + sign appear/disappear automatically
        //   without any new script. When unlocked the checker soil + frame underneath is revealed.
        // ==========================================================================================

        private static readonly Dictionary<string, Mesh> _frameMeshCache = new Dictionary<string, Mesh>();

        [MenuItem("ChromaDemo/Art/Farm/Disguise Active Scene Fields (v3 Lightweight)")]
        public static void DisguiseFieldsMenu()
        {
            int n = DisguiseFields();
            Debug.Log("[FarmBoardArtBuilder] Disguised " + n + " cells in Farm/Field_* (save the scene to keep it).");
        }

        /// <summary>All Field_* under Farm; the first freeFieldCount fields (default 1 = Field_0) get no lock art.</summary>
        public static int DisguiseFields()
        {
            return DisguiseFields(1);
        }

        public static int DisguiseFields(int freeFieldCount)
        {
            GameObject farm = GameObject.Find("Farm");
            if (farm == null) return 0;
            var fields = new List<Transform>();
            for (int i = 0; i < farm.transform.childCount; i++)
            {
                Transform c = farm.transform.GetChild(i);
                if (c.name.StartsWith("Field_")) fields.Add(c);
            }
            fields.Sort((a, b) => FieldIndex(a.name).CompareTo(FieldIndex(b.name)));
            int total = 0;
            for (int i = 0; i < fields.Count; i++)
            {
                total += DisguiseField(fields[i], i < freeFieldCount);
            }
            return total;
        }

        private static int FieldIndex(string name)
        {
            int idx;
            return int.TryParse(name.Substring(name.LastIndexOf('_') + 1), out idx) ? idx : 0;
        }

        /// <summary>
        /// Applies the lightweight chessboard art to one field root (cells named Plot_* directly under
        /// fieldRoot/Plots or under fieldRoot). freeField = no lock art + no LockOverlay children.
        /// Returns the number of cells processed. Idempotent.
        /// </summary>
        public static int DisguiseField(Transform fieldRoot, bool freeField)
        {
            if (fieldRoot == null) return 0;
            FMats m = EnsureMaterials();
            Transform plotsRoot = fieldRoot.Find("Plots");
            if (plotsRoot == null) plotsRoot = fieldRoot;

            var plots = new List<Transform>();
            var xs = new List<float>();
            var zs = new List<float>();
            for (int i = 0; i < plotsRoot.childCount; i++)
            {
                Transform plot = plotsRoot.GetChild(i);
                if (!plot.name.StartsWith("Plot_")) continue;
                plots.Add(plot);
                Vector3 lp = plot.localPosition;
                xs.Add(lp.x);
                zs.Add(lp.z);
            }
            int n = plots.Count;
            if (n == 0) return 0;

            var sxArr = new float[n];
            var szArr = new float[n];
            var soilArr = new float[n];
            float sumX = 0f, sumZ = 0f;
            for (int k = 0; k < n; k++)
            {
                PlotMetrics(plots[k], out sxArr[k], out szArr[k], out soilArr[k]);
                sumX += sxArr[k]; sumZ += szArr[k];
            }
            float avgSx = sumX / n, avgSz = sumZ / n;

            int[] rows, cols;
            AssignGrid(xs, zs, Mathf.Max(0.3f, avgSz * 0.4f), out rows, out cols);

            // anchor cell = front-left (min row, then min col); owns the field-level lock sign
            int anchor = 0;
            for (int k = 1; k < n; k++)
            {
                if (rows[k] < rows[anchor] || (rows[k] == rows[anchor] && cols[k] < cols[anchor])) anchor = k;
            }

            // sign stands just in front (+Z) of the field's +Z edge, centred on the field (plotsRoot space)
            float minX = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int k = 0; k < n; k++)
            {
                if (xs[k] < minX) minX = xs[k];
                if (xs[k] > maxX) maxX = xs[k];
                if (zs[k] > maxZ) maxZ = zs[k];
            }
            Vector3 signFieldPos = new Vector3((minX + maxX) * 0.5f, 0f, maxZ + avgSz * 0.5f + 0.60f);

            int count = 0;
            for (int k = 0; k < n; k++)
            {
                Transform plot = plots[k];
                bool light = ((rows[k] + cols[k]) % 2) == 0;
                Material dry = light ? m.light : m.dark;
                Material wet = light ? m.lightWet : m.darkWet;
                float sx = sxArr[k], sz = szArr[k], soilH = soilArr[k];

                Transform soilT = plot.Find("Soil");
                Renderer soil = soilT != null ? soilT.GetComponent<Renderer>() : null;
                if (soil != null) soil.sharedMaterial = dry;
                FarmPlotView view = plot.GetComponent<FarmPlotView>();
                if (view != null)
                {
                    var so = new SerializedObject(view);
                    SerializedProperty dryP = so.FindProperty("drySoilMaterial");
                    SerializedProperty wetP = so.FindProperty("wetSoilMaterial");
                    if (dryP != null) dryP.objectReferenceValue = dry;
                    if (wetP != null) wetP.objectReferenceValue = wet;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                BuildLightCheckerArt(plot, m, sx, sz, soilH);

                if (freeField)
                {
                    Transform oldOv = plot.Find("LockOverlay");
                    if (oldOv != null) Object.DestroyImmediate(oldOv.gameObject);
                }
                else
                {
                    BuildMossOverlay(plot, m, sx, sz, soilH, light);
                    if (k == anchor)
                    {
                        Transform ov = plot.Find("LockOverlay");
                        Vector3 localOffset = signFieldPos - plot.localPosition;
                        BuildFieldLockSign(ov, m, localOffset);
                    }
                }
                count++;
            }
            return count;
        }

        // One combined wooden frame + corner posts mesh per unique cell size, shared by every cell.
        private static Mesh GetCellFrameMesh(float sx, float sz, float soilH)
        {
            string key = Mathf.RoundToInt(sx * 100f) + "_" + Mathf.RoundToInt(sz * 100f) + "_" + Mathf.RoundToInt(soilH * 100f);
            Mesh cached;
            if (_frameMeshCache.TryGetValue(key, out cached) && cached != null) return cached;

            Directory.CreateDirectory(FarmMeshDir);
            string path = FarmMeshDir + "/Farm_CellFrame_" + key + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                var tris = new List<Vector3>();
                float hx = sx * 0.5f, hz = sz * 0.5f;
                const float bar = 0.08f;
                float innerOff = 0.035f, cornerOff = 0.02f;
                float frameY = soilH * 0.5f;
                float cornerY = soilH * 0.6f;
                AddFlatBox(tris, new Vector3(0f, frameY, hz + innerOff), new Vector3(sx + 0.12f, soilH, bar));
                AddFlatBox(tris, new Vector3(0f, frameY, -(hz + innerOff)), new Vector3(sx + 0.12f, soilH, bar));
                AddFlatBox(tris, new Vector3(hx + innerOff, frameY, 0f), new Vector3(bar, soilH, sz + 0.12f));
                AddFlatBox(tris, new Vector3(-(hx + innerOff), frameY, 0f), new Vector3(bar, soilH, sz + 0.12f));
                for (int cx = -1; cx <= 1; cx += 2)
                {
                    for (int cz = -1; cz <= 1; cz += 2)
                    {
                        AddFlatBox(tris, new Vector3(cx * (hx + cornerOff), cornerY, cz * (hz + cornerOff)), new Vector3(0.12f, 0.26f, 0.12f));
                    }
                }
                mesh = new Mesh();
                mesh.name = "Farm_CellFrame_" + key;
                mesh.SetVertices(tris);
                int[] idx = new int[tris.Count];
                for (int i = 0; i < idx.Length; i++) idx[i] = i;
                mesh.SetTriangles(idx, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            _frameMeshCache[key] = mesh;
            return mesh;
        }

        // Double-sided box triangles (winding independent), flat shaded after RecalculateNormals.
        private static void AddFlatBox(List<Vector3> tris, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                p[i] = center + new Vector3(((i & 1) == 0 ? -1f : 1f) * h.x, ((i & 2) == 0 ? -1f : 1f) * h.y, ((i & 4) == 0 ? -1f : 1f) * h.z);
            }
            int[] q = { 0, 1, 3, 2, 4, 6, 7, 5, 0, 4, 5, 1, 2, 3, 7, 6, 0, 2, 6, 4, 1, 5, 7, 3 };
            for (int i = 0; i < q.Length; i += 4)
            {
                Vector3 a = p[q[i]], b = p[q[i + 1]], c = p[q[i + 2]], d = p[q[i + 3]];
                AddDoubleTri(tris, a, b, c);
                AddDoubleTri(tris, a, c, d);
            }
        }

        private static void AddDoubleTri(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c)
        {
            v.Add(a); v.Add(b); v.Add(c);
            v.Add(a); v.Add(c); v.Add(b);
        }

        private static void BuildLightCheckerArt(Transform plot, FMats m, float sx, float sz, float soilH)
        {
            Transform old = plot.Find("CheckerArt");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("CheckerArt");
            go.transform.SetParent(plot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = GetCellFrameMesh(sx, sz, soilH);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.frame;
        }

        // Inactive LockOverlay for one cell of a locked field: just a moss slab covering the cell + frame.
        private static void BuildMossOverlay(Transform plot, FMats m, float sx, float sz, float soilH, bool light)
        {
            Transform ov = Group(plot, "LockOverlay");
            float cornerTop = soilH * 0.6f + 0.13f; // corner posts top
            float bottom = Mathf.Max(cornerTop, soilH) + 0.005f;
            const float thick = 0.09f;
            Box(ov, "MossCover", new Vector3(0f, bottom + thick * 0.5f, 0f), new Vector3(sx + 0.17f, thick, sz + 0.17f), light ? m.mossLight : m.mossDark);
            ov.gameObject.SetActive(false);
        }

        // One big "field locked" sign (2 posts + board + stencil plate + gold padlock + weeds) placed in
        // the anchor cell's LockOverlay local space (localOffset = sign position relative to that cell).
        private static void BuildFieldLockSign(Transform ov, FMats m, Vector3 localOffset)
        {
            var go = new GameObject("FieldLockSign");
            Transform g = go.transform;
            g.SetParent(ov, false);
            g.localPosition = localOffset;
            g.localRotation = Quaternion.identity;
            g.localScale = Vector3.one;
            Box(g, "SignPost_L", new Vector3(-0.55f, 0.65f, 0f), new Vector3(0.10f, 1.30f, 0.10f), m.woodDark);
            Box(g, "SignPost_R", new Vector3(0.55f, 0.65f, 0f), new Vector3(0.10f, 1.30f, 0.10f), m.woodDark);
            Box(g, "SignBoard", new Vector3(0f, 1.18f, 0f), new Vector3(1.45f, 0.55f, 0.09f), m.wood);
            Box(g, "SignPlate", new Vector3(0f, 1.18f, 0.055f), new Vector3(1.15f, 0.36f, 0.03f), m.stencil);
            Box(g, "LockBody", new Vector3(0f, 1.16f, 0.10f), new Vector3(0.26f, 0.22f, 0.08f), m.gold);
            Box(g, "LockShackleTop", new Vector3(0f, 1.30f, 0.10f), new Vector3(0.18f, 0.05f, 0.07f), m.ironTrim);
            Box(g, "LockShackleL", new Vector3(-0.065f, 1.255f, 0.10f), new Vector3(0.05f, 0.10f, 0.07f), m.ironTrim);
            Box(g, "LockShackleR", new Vector3(0.065f, 1.255f, 0.10f), new Vector3(0.05f, 0.10f, 0.07f), m.ironTrim);
            Box(g, "LockKeyhole", new Vector3(0f, 1.15f, 0.15f), new Vector3(0.05f, 0.08f, 0.025f), m.iron, default, false);
            float[] wx = { -0.80f, -0.63f, 0.63f, 0.81f };
            float[] wz = { 0.02f, -0.09f, -0.07f, 0.04f };
            for (int i = 0; i < 4; i++)
            {
                float s = 0.24f + (i % 2) * 0.06f;
                Sph(g, "Weed" + i, new Vector3(wx[i], 0.10f, wz[i]), new Vector3(s, s * 0.85f, s), m.grass, new Vector3(0f, i * 40f, 0f));
            }
        }

        // ==========================================================================================
        // Art polish for the 10 locked south-east fields: Farm/Fields/Field_2..11/Square_0..15
        // (Cindy's FarmAreaBuilder layout: 4x4 fields, squares already carry checker Soil + Crop).
        // Adds, per field:
        //   - one combined "CheckerArt" mesh child on the FIELD root (16 wooden frames + corner posts
        //     merged into ONE mesh asset shared by all fields -> 1 renderer per field, NOT per square;
        //     tests require Square_* to stay free of CheckerArt/LockOverlay);
        //   - a richer cover: mossy textured slab (Cover material swapped) + one merged "Overgrowth"
        //     mesh (grass tufts + moss mounds) + a bigger "FieldSign" (2 posts, 2.20 x 0.88 board,
        //     gold trim, big padlock, corner bolts, weeds) facing +Z (toward players coming from home).
        // Everything added under "FieldCover_N" toggles with FarmFieldCoverView automatically.
        // Idempotent. Call AFTER FarmAreaBuilder.BuildNewFields (or ExtendFieldsInActiveScene).
        // ==========================================================================================

        [MenuItem("ChromaDemo/Art/Farm/Polish South-East Fields (Fields 2..11 Art)")]
        public static void DisguiseNewFieldsMenu()
        {
            int n = DisguiseNewFields();
            Debug.Log("[FarmBoardArtBuilder] Polished " + n + " south-east fields (save the scene to keep it).");
        }

        public static int DisguiseNewFields()
        {
            GameObject farm = GameObject.Find("Farm");
            Transform fields = farm != null ? farm.transform.Find("Fields") : null;
            if (fields == null) return 0;
            int count = 0;
            for (int i = 0; i < fields.childCount; i++)
            {
                Transform f = fields.GetChild(i);
                if (!f.name.StartsWith("Field_")) continue;
                if (DisguiseNewField(f)) count++;
            }
            return count;
        }

        public static bool DisguiseNewField(Transform fieldRoot)
        {
            if (fieldRoot == null) return false;
            FMats m = EnsureMaterials();

            // gather squares (children named Square_*)
            var squares = new List<Transform>();
            var xs = new List<float>();
            var zs = new List<float>();
            for (int i = 0; i < fieldRoot.childCount; i++)
            {
                Transform ch = fieldRoot.GetChild(i);
                if (!ch.name.StartsWith("Square_")) continue;
                squares.Add(ch);
                Vector3 lp = ch.localPosition;
                xs.Add(lp.x);
                zs.Add(lp.z);
            }
            int n = squares.Count;
            if (n == 0) return false;

            // origin = north-west square centre (min x, max z), pitch from sorted distinct coordinates
            float originX = float.MaxValue, originZ = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (xs[i] < originX) originX = xs[i];
                if (zs[i] > originZ) originZ = zs[i];
            }
            var ux = new List<float>();
            var uz = new List<float>();
            for (int i = 0; i < n; i++)
            {
                AddDistinct(ux, xs[i]);
                AddDistinct(uz, zs[i]);
            }
            ux.Sort(); uz.Sort();
            int cols = Mathf.Max(1, ux.Count);
            int rows = Mathf.Max(1, uz.Count);
            float pitchX = cols > 1 ? (ux[ux.Count - 1] - ux[0]) / (cols - 1) : 2.1f;
            float pitchZ = rows > 1 ? (uz[uz.Count - 1] - uz[0]) / (rows - 1) : 2.1f;
            pitchZ = Mathf.Abs(pitchZ);
            float sy = 0f; float sz = 1.1f; float soilH = 0.2f;
            PlotMetrics(squares[0], out sy, out sz, out soilH);
            float sx = sy;

            // 1) combined frame mesh for the whole field (one renderer on the FIELD root)
            Transform oldFrame = fieldRoot.Find("CheckerArt");
            if (oldFrame != null) Object.DestroyImmediate(oldFrame.gameObject);
            var fgo = new GameObject("CheckerArt");
            fgo.transform.SetParent(fieldRoot, false);
            fgo.transform.localPosition = new Vector3(originX, 0f, originZ);
            fgo.transform.localRotation = Quaternion.identity;
            fgo.transform.localScale = Vector3.one;
            fgo.AddComponent<MeshFilter>().sharedMesh = GetFieldFrameMesh(rows, cols, pitchX, pitchZ, sx, sz, soilH);
            MeshRenderer fmr = fgo.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = m.frame;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2) cover polish (Cover material + Overgrowth + bigger FieldSign) under FieldCover_N
            Transform coverRoot = null;
            string wanted = "FieldCover_" + fieldRoot.name.Substring(fieldRoot.name.LastIndexOf('_') + 1);
            coverRoot = fieldRoot.Find(wanted);
            if (coverRoot == null)
            {
                for (int i = 0; i < fieldRoot.childCount; i++)
                {
                    if (fieldRoot.GetChild(i).name.StartsWith("FieldCover_")) { coverRoot = fieldRoot.GetChild(i); break; }
                }
            }
            if (coverRoot != null)
            {
                float span = (cols - 1) * pitchX + sx;
                float spanZ = (rows - 1) * pitchZ + sz;
                float centerX = originX + (cols - 1) * pitchX * 0.5f;
                float centerZ = originZ - (rows - 1) * pitchZ * 0.5f;

                Texture2D mossTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MossTexPath);
                if (mossTex == null) { WriteMoss(MossTexPath); mossTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MossTexPath); }
                Material coverMoss = Mat("M_FarmFieldCoverMoss", new Color(0.25f, 0.34f, 0.17f), 0.04f, 0f, mossTex, 3.2f, 3.2f);

                Transform coverT = coverRoot.Find("Cover");
                if (coverT != null)
                {
                    MeshRenderer cmr = coverT.GetComponent<MeshRenderer>();
                    if (cmr != null) cmr.sharedMaterial = coverMoss;
                }
                // overgrowth mesh (tufts + moss mounds) sitting on the cover top (y = 0.33)
                Transform oldGrow = coverRoot.Find("Overgrowth");
                if (oldGrow != null) Object.DestroyImmediate(oldGrow.gameObject);
                var growGo = new GameObject("Overgrowth");
                growGo.transform.SetParent(coverRoot, false);
                growGo.transform.localPosition = new Vector3(centerX, 0f, centerZ);
                growGo.transform.localRotation = Quaternion.identity;
                growGo.transform.localScale = Vector3.one;
                growGo.AddComponent<MeshFilter>().sharedMesh = GetFieldOvergrowthMesh(0.328f, Mathf.Min(span, spanZ) - 0.45f);
                MeshRenderer gmr = growGo.AddComponent<MeshRenderer>();
                gmr.sharedMaterial = m.grass;
                gmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // remove old (plain) sign pieces + previous FieldSign, then build the bigger sign
                for (int i = coverRoot.childCount - 1; i >= 0; i--)
                {
                    Transform ch = coverRoot.GetChild(i);
                    if (ch.name == "Cover" || ch.name == "Overgrowth") continue;
                    Object.DestroyImmediate(ch.gameObject);
                }
                BuildBigFieldSign(coverRoot, m, centerX, centerZ, spanZ);
            }
            return true;
        }

        private static void AddDistinct(List<float> list, float v, float tol = 0.05f)
        {
            for (int i = 0; i < list.Count; i++) if (Mathf.Abs(list[i] - v) <= tol) return;
            list.Add(v);
        }

        private static Mesh GetFieldFrameMesh(int rows, int cols, float pitchX, float pitchZ, float sx, float sz, float soilH)
        {
            Directory.CreateDirectory(FarmMeshDir);
            string key = rows + "x" + cols + "_px" + Mathf.RoundToInt(pitchX * 100f) + "_pz" + Mathf.RoundToInt(pitchZ * 100f) + "_s" + Mathf.RoundToInt(sx * 100f) + "_h" + Mathf.RoundToInt(soilH * 100f);
            string path = FarmMeshDir + "/Farm_FieldFrame_" + key + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;

            var tris = new List<Vector3>();
            float hx = sx * 0.5f, hz = sz * 0.5f;
            const float bar = 0.08f;
            float innerOff = 0.035f, cornerOff = 0.02f;
            float frameY = soilH * 0.5f, cornerY = soilH * 0.6f;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float ox = c * pitchX, oz = -r * pitchZ;
                    AddFlatBox(tris, new Vector3(ox, frameY, oz + hz + innerOff), new Vector3(sx + 0.12f, soilH, bar));
                    AddFlatBox(tris, new Vector3(ox, frameY, oz - (hz + innerOff)), new Vector3(sx + 0.12f, soilH, bar));
                    AddFlatBox(tris, new Vector3(ox + hx + innerOff, frameY, oz), new Vector3(bar, soilH, sz + 0.12f));
                    AddFlatBox(tris, new Vector3(ox - (hx + innerOff), frameY, oz), new Vector3(bar, soilH, sz + 0.12f));
                    for (int cx = -1; cx <= 1; cx += 2)
                    {
                        for (int cz = -1; cz <= 1; cz += 2)
                        {
                            AddFlatBox(tris, new Vector3(ox + cx * (hx + cornerOff), cornerY, oz + cz * (hz + cornerOff)), new Vector3(0.12f, 0.26f, 0.12f));
                        }
                    }
                }
            }
            mesh = new Mesh();
            mesh.name = "Farm_FieldFrame_" + key;
            mesh.SetVertices(tris);
            int[] idx = new int[tris.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh GetFieldOvergrowthMesh(float baseY, float area)
        {
            Directory.CreateDirectory(FarmMeshDir);
            string key = Mathf.RoundToInt(baseY * 1000f) + "_" + Mathf.RoundToInt(area * 100f);
            string path = FarmMeshDir + "/Farm_FieldOvergrowth_" + key + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;

            var tris = new List<Vector3>();
            // low moss mounds
            for (int i = 0; i < 9; i++)
            {
                float u = Hash(i, 3, 17), v = Hash(i, 9, 29);
                float x = (u - 0.5f) * area * 0.86f;
                float z = (v - 0.5f) * area * 0.86f;
                float r = 0.42f + Hash(i, 5, 37) * 0.34f;
                float h = 0.05f + Hash(i, 8, 43) * 0.045f;
                AddBump(tris, new Vector3(x, baseY, z), r, h, 7, Hash(i, 2, 51) * 60f);
            }
            // grass tufts
            for (int i = 0; i < 30; i++)
            {
                float u = Hash(i, 13, 61), v = Hash(i, 19, 71);
                float x = (u - 0.5f) * area * 0.9f;
                float z = (v - 0.5f) * area * 0.9f;
                float r = 0.15f + Hash(i, 23, 83) * 0.14f;
                float h = 0.17f + Hash(i, 29, 97) * 0.24f;
                AddBump(tris, new Vector3(x, baseY, z), r, h, 5, Hash(i, 31, 101) * 60f);
            }
            mesh = new Mesh();
            mesh.name = "Farm_FieldOvergrowth_" + key;
            mesh.SetVertices(tris);
            int[] idx = new int[tris.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Low-poly faceted tuft/mound: polygon base ring at baseY, apex slightly offset above.
        private static void AddBump(List<Vector3> tris, Vector3 baseCenter, float radius, float height, int sides, float yawDeg)
        {
            Vector3 apex = baseCenter + new Vector3(0f, height, 0f);
            Vector3 prev = Vector3.zero;
            Vector3 first = Vector3.zero;
            float rad = yawDeg * Mathf.Deg2Rad;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides + rad;
                Vector3 p = baseCenter + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                if (i == 0) first = p;
                else
                {
                    AddDoubleTri(tris, apex, prev, p);
                    AddDoubleTri(tris, baseCenter, p, prev);
                }
                prev = p;
            }
            AddDoubleTri(tris, apex, prev, first);
            AddDoubleTri(tris, baseCenter, first, prev);
        }

        // Big readable "locked field" sign at the +Z (north / home-facing) edge of the field cover.
        private static void BuildBigFieldSign(Transform coverRoot, FMats m, float centerX, float centerZ, float spanZ)
        {
            float zSign = centerZ + spanZ * 0.5f + 0.74f;
            Transform g = new GameObject("FieldSign").transform;
            g.SetParent(coverRoot, false);
            g.localPosition = Vector3.zero;
            g.localRotation = Quaternion.identity;
            g.localScale = Vector3.one;
            // two posts + gold finial caps
            Box(g, "SignPost_L", new Vector3(centerX - 0.88f, 0.74f, zSign), new Vector3(0.13f, 1.48f, 0.13f), m.woodDark);
            Box(g, "SignPost_R", new Vector3(centerX + 0.88f, 0.74f, zSign), new Vector3(0.13f, 1.48f, 0.13f), m.woodDark);
            Box(g, "SignPostCap_L", new Vector3(centerX - 0.88f, 1.51f, zSign), new Vector3(0.19f, 0.07f, 0.19f), m.gold);
            Box(g, "SignPostCap_R", new Vector3(centerX + 0.88f, 1.51f, zSign), new Vector3(0.19f, 0.07f, 0.19f), m.gold);
            // board + dark trims + stencil plate on the +Z face (readable from home side)
            Box(g, "SignBoard", new Vector3(centerX, 1.56f, zSign + 0.02f), new Vector3(2.20f, 0.88f, 0.11f), m.wood);
            Box(g, "SignBoard_TrimTop", new Vector3(centerX, 1.985f, zSign + 0.02f), new Vector3(2.30f, 0.075f, 0.125f), m.woodDark);
            Box(g, "SignBoard_TrimBot", new Vector3(centerX, 1.135f, zSign + 0.02f), new Vector3(2.30f, 0.075f, 0.125f), m.woodDark);
            Box(g, "SignPlate", new Vector3(centerX, 1.56f, zSign + 0.085f), new Vector3(1.94f, 0.62f, 0.035f), m.stencil);
            Box(g, "SignPlateBolt_TL", new Vector3(centerX - 0.88f, 1.82f, zSign + 0.11f), new Vector3(0.06f, 0.06f, 0.03f), m.gold, default, false);
            Box(g, "SignPlateBolt_TR", new Vector3(centerX + 0.88f, 1.82f, zSign + 0.11f), new Vector3(0.06f, 0.06f, 0.03f), m.gold, default, false);
            Box(g, "SignPlateBolt_BL", new Vector3(centerX - 0.88f, 1.30f, zSign + 0.11f), new Vector3(0.06f, 0.06f, 0.03f), m.gold, default, false);
            Box(g, "SignPlateBolt_BR", new Vector3(centerX + 0.88f, 1.30f, zSign + 0.11f), new Vector3(0.06f, 0.06f, 0.03f), m.gold, default, false);
            // big gold padlock (body + U shackle + keyhole)
            Box(g, "LockBody", new Vector3(centerX, 1.50f, zSign + 0.125f), new Vector3(0.46f, 0.40f, 0.11f), m.gold);
            Box(g, "LockShackleTop", new Vector3(centerX, 1.79f, zSign + 0.125f), new Vector3(0.32f, 0.08f, 0.075f), m.ironTrim);
            Box(g, "LockShackleL", new Vector3(centerX - 0.12f, 1.72f, zSign + 0.125f), new Vector3(0.065f, 0.15f, 0.075f), m.ironTrim);
            Box(g, "LockShackleR", new Vector3(centerX + 0.12f, 1.72f, zSign + 0.125f), new Vector3(0.065f, 0.15f, 0.075f), m.ironTrim);
            Box(g, "LockKeyhole", new Vector3(centerX, 1.49f, zSign + 0.19f), new Vector3(0.075f, 0.12f, 0.03f), m.iron, default, false);
            // weeds at the post feet
            float[] wx = { -1.16f, -0.98f, 0.99f, 1.17f };
            float[] wz = { 0.10f, -0.08f, 0.04f, -0.10f };
            for (int i = 0; i < 4; i++)
            {
                float s = 0.28f + (i % 2) * 0.07f;
                Sph(g, "Weed" + i, new Vector3(centerX + wx[i], 0.11f, zSign + wz[i]), new Vector3(s, s * 0.85f, s), m.grass, new Vector3(0f, i * 37f, 0f));
            }
        }
    }
}
