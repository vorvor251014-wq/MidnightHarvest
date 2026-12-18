using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Castle art for the far side of the home meadow (King's residence — wall + gatehouse level):
    ///   Assets/Art/Environment/Castle/Castle_Wall.prefab   (6 m stone wall segment, crenellated, collider)
    ///   Assets/Art/Environment/Castle/Castle_Tower.prefab  (2.6 m square tower, 6.5 m, banner, collider)
    ///   Assets/Art/Environment/Castle/Castle_Gate.prefab   (gatehouse: 2.8 x 3.2 m open passage, colliders on piers + lintel)
    ///   Assets/Art/Environment/Castle/Castle_Front.prefab  (assembled facade: gate + 4 towers + 2 walls + crests)
    ///   Assets/Art/Characters/NPC_CastleGuard.prefab       (Character_PlayerModel + steel helm / spear / shield / tabard)
    /// All wall pieces: pivot at base centre y=0, front = +Z. Castle_Front is ~27.4 m wide, 6.9 m tall,
    /// with an open 2.8 m wide passage through the gate. Materials under Assets/Materials/Castle/
    /// (procedural stone-brick texture). Idempotent; Dr.animal does not edit CoopTestSceneBuilder.
    /// </summary>
    public static class CastlePrefabBuilder
    {
        public const string OutDir = "Assets/Art/Environment/Castle";
        public const string MatsDir = "Assets/Materials/Castle";
        public const string TexturesDir = OutDir + "/Textures";
        public const string StoneBrickTexPath = TexturesDir + "/Stone_Bricks.png";
        public const string WallPrefabPath = OutDir + "/Castle_Wall.prefab";
        public const string TowerPrefabPath = OutDir + "/Castle_Tower.prefab";
        public const string GatePrefabPath = OutDir + "/Castle_Gate.prefab";
        public const string FrontPrefabPath = OutDir + "/Castle_Front.prefab";
        public const string GuardPrefabPath = "Assets/Art/Characters/NPC_CastleGuard.prefab";
        public const string PlayerModelPrefabPath = "Assets/Art/Characters/Character_PlayerModel.prefab";

        private class CMats
        {
            public Material stone, stoneDark, stoneLight, slate, iron, ironTrim, wood, woodDark, navy, gold, red, glow, moss;
            public Texture2D woodTex;
        }

        private static CMats _mats;

        // ------------------------------------------------------------------ textures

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

        // Tileable running-bond stone bricks (256x256, neutral warm grey, average ~0.82).
        private static void WriteStoneBricks(string path)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            const int rows = 8, cols = 4;
            float bh = size / (float)rows, bw = size / (float)cols;
            for (int y = 0; y < size; y++)
            {
                int row = Mathf.FloorToInt(y / bh);
                float fy = (y % bh) / bh;
                for (int x = 0; x < size; x++)
                {
                    float xo = x + ((row % 2 == 0) ? 0f : bw * 0.5f);
                    int col = Mathf.FloorToInt(xo / bw) % cols;
                    float fx = (xo % bw) / bw;
                    float brickTone = 0.86f + (Hash(col, row, 7) - 0.5f) * 0.16f;
                    float n = (ValueNoise(x * 0.06f, y * 0.06f, 32, 3) - 0.5f) * 0.14f + (Hash(x, y, 11) - 0.5f) * 0.06f;
                    float val = brickTone + n;
                    // mortar seams between bricks
                    bool mortar = fx < 0.055f || fx > 0.945f || fy < 0.085f || fy > 0.915f;
                    if (mortar) val = 0.55f + (Hash(x, y, 23) - 0.5f) * 0.08f;
                    else
                    {
                        // brick edge bevel
                        if (fx < 0.11f || fx > 0.89f || fy < 0.16f || fy > 0.84f) val *= 0.93f;
                        if (fy > 0.78f && fy < 0.88f) val *= 1.05f; // top highlight
                    }
                    val = Mathf.Clamp(val, 0.35f, 1f);
                    px[y * size + x] = new Color(Mathf.Clamp01(val * 1.01f), val, Mathf.Clamp01(val * 0.96f));
                }
            }
            tex.SetPixels(px); tex.Apply();
            Directory.CreateDirectory(TexturesDir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear; ti.maxTextureSize = 256; ti.mipmapEnabled = true; ti.anisoLevel = 2;
                ti.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null, Texture2D tex = null, float tx = 1f, float ty = 1f)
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
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(tx, ty));
            }
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static CMats EnsureMaterials()
        {
            if (_mats != null) return _mats;
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(MatsDir); Directory.CreateDirectory(TexturesDir);
            AssetDatabase.Refresh();
            if (!File.Exists(StoneBrickTexPath)) WriteStoneBricks(StoneBrickTexPath);
            Texture2D stoneTex = AssetDatabase.LoadAssetAtPath<Texture2D>(StoneBrickTexPath);
            if (stoneTex == null) { WriteStoneBricks(StoneBrickTexPath); stoneTex = AssetDatabase.LoadAssetAtPath<Texture2D>(StoneBrickTexPath); }
            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Environment/Crates/Textures/Wood_Planks.png");

            _mats = new CMats
            {
                stone = Mat("M_Castle_Stone", new Color(0.60f, 0.58f, 0.54f), 0.06f, 0f, null, stoneTex, 2.0f, 1.2f),
                stoneDark = Mat("M_Castle_StoneDark", new Color(0.44f, 0.42f, 0.40f), 0.05f, 0f, null, stoneTex, 2.0f, 1.0f),
                stoneLight = Mat("M_Castle_StoneLight", new Color(0.71f, 0.68f, 0.61f), 0.08f, 0f, null, stoneTex, 2.0f, 0.8f),
                slate = Mat("M_Castle_Slate", new Color(0.20f, 0.22f, 0.29f), 0.16f),
                iron = Mat("M_Castle_Iron", new Color(0.20f, 0.21f, 0.24f), 0.42f, 0.70f),
                ironTrim = Mat("M_Castle_IronTrim", new Color(0.36f, 0.37f, 0.40f), 0.52f, 0.78f),
                wood = Mat("M_Castle_WoodGate", new Color(0.56f, 0.39f, 0.22f), 0.08f, 0f, null, woodTex, 1f, 1f),
                woodDark = Mat("M_Castle_WoodDark", new Color(0.40f, 0.27f, 0.16f), 0.08f, 0f, null, woodTex, 1f, 1f),
                navy = Mat("M_Castle_BannerNavy", new Color(0.09f, 0.12f, 0.24f), 0.06f),
                gold = Mat("M_Castle_Gold", new Color(0.90f, 0.72f, 0.30f), 0.40f, 0.45f),
                red = Mat("M_Castle_BannerRed", new Color(0.55f, 0.13f, 0.12f), 0.06f),
                glow = Mat("M_Castle_TorchGlow", new Color(1f, 0.80f, 0.42f), 0.1f, 0f, new Color(2.0f, 1.15f, 0.45f)),
                moss = Mat("M_Castle_Moss", new Color(0.24f, 0.33f, 0.16f), 0.04f),
                woodTex = woodTex,
            };
            return _mats;
        }

        // ------------------------------------------------------------------ primitives

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Cube, p, n, pos, size, mat, euler, sh);
        private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Cylinder, p, n, pos, scale, mat, euler, sh);
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Sphere, p, n, pos, scale, mat, euler, sh);

        private static void Collider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero; bc.size = size;
        }

        private static void Banner(Transform parent, string name, Vector3 topCenter, float width, float height, CMats m, bool onFront = true)
        {
            // hanging navy banner with gold trim and a diamond crest (front face at +Z)
            float z = topCenter.z;
            Box(parent, name + "_Cloth", new Vector3(topCenter.x, topCenter.y - height * 0.5f, z), new Vector3(width, height, 0.06f), m.navy);
            Box(parent, name + "_TrimTop", new Vector3(topCenter.x, topCenter.y - 0.08f, z + 0.01f), new Vector3(width + 0.06f, 0.10f, 0.07f), m.gold, default, false);
            Box(parent, name + "_TrimBot", new Vector3(topCenter.x, topCenter.y - height + 0.06f, z + 0.01f), new Vector3(width + 0.06f, 0.09f, 0.07f), m.gold, default, false);
            Box(parent, name + "_CrestA", new Vector3(topCenter.x, topCenter.y - height * 0.5f, z + 0.045f), new Vector3(width * 0.42f, width * 0.42f, 0.04f), m.gold, new Vector3(0f, 0f, 45f), false);
            Box(parent, name + "_CrestB", new Vector3(topCenter.x, topCenter.y - height * 0.5f, z + 0.062f), new Vector3(width * 0.20f, width * 0.20f, 0.04f), m.navy, new Vector3(0f, 0f, 45f), false);
            // rod
            Cyl(parent, name + "_Rod", new Vector3(topCenter.x, topCenter.y + 0.04f, z), new Vector3(0.07f, width * 0.55f, 0.07f), m.ironTrim, new Vector3(0f, 0f, 90f), false);
        }

        private static void Torch(Transform parent, string name, Vector3 pos, CMats m)
        {
            // bracket + bowl + flame (front is +Z)
            Box(parent, name + "_Bracket", pos + new Vector3(0f, 0f, 0.08f), new Vector3(0.07f, 0.07f, 0.26f), m.iron, default, false);
            Box(parent, name + "_Stem", pos + new Vector3(0f, 0.16f, 0.2f), new Vector3(0.06f, 0.34f, 0.06f), m.iron, new Vector3(22f, 0f, 0f), false);
            Box(parent, name + "_Bowl", pos + new Vector3(0f, 0.36f, 0.25f), new Vector3(0.2f, 0.12f, 0.2f), m.ironTrim, default, false);
            Box(parent, name + "_Flame", pos + new Vector3(0f, 0.47f, 0.25f), new Vector3(0.12f, 0.2f, 0.12f), m.glow, new Vector3(0f, 45f, 0f), false);
        }

        // ------------------------------------------------------------------ wall segment (6 m)

        private static void BuildWallGeometry(Transform t, float offsetX, CMats m)
        {
            // main wall body 6.0 x 3.6 x 1.2
            Box(t, "Wall_Body", new Vector3(offsetX, 1.8f, 0f), new Vector3(6.0f, 3.6f, 1.2f), m.stone);
            Box(t, "Wall_Plinth", new Vector3(offsetX, 0.4f, 0f), new Vector3(6.06f, 0.8f, 1.44f), m.stoneDark);
            Box(t, "Wall_Band", new Vector3(offsetX, 3.42f, 0f), new Vector3(6.06f, 0.18f, 1.34f), m.stoneLight);
            for (int xi = -1; xi <= 1; xi += 2)
            {
                Box(t, "Wall_Pilaster" + xi, new Vector3(offsetX + xi * 2.85f, 1.82f, 0f), new Vector3(0.32f, 3.64f, 1.44f), m.stoneDark);
                Box(t, "Wall_PilasterCap" + xi, new Vector3(offsetX + xi * 2.85f, 3.7f, 0f), new Vector3(0.42f, 0.16f, 1.54f), m.stoneLight);
            }
            // crenellations (5 merlons)
            for (int i = 0; i < 5; i++)
            {
                float x = offsetX - 2.4f + i * 1.2f;
                Box(t, "Wall_Merlon" + i, new Vector3(x, 3.6f + 0.35f, 0f), new Vector3(0.62f, 0.72f, 1.2f), m.stone);
            }
            // small crest shield on the +Z face
            Box(t, "Wall_Shield", new Vector3(offsetX, 2.25f, 0.63f), new Vector3(0.52f, 0.62f, 0.05f), m.navy, default, false);
            Box(t, "Wall_ShieldCrest", new Vector3(offsetX, 2.25f, 0.665f), new Vector3(0.24f, 0.24f, 0.04f), m.gold, new Vector3(0f, 0f, 45f), false);
            // moss tuft at the base
            Sph(t, "Wall_Moss", new Vector3(offsetX - 1.9f, 0.12f, 0.66f), new Vector3(0.7f, 0.26f, 0.36f), m.moss);
        }

        // ------------------------------------------------------------------ tower geometry

        private static void BuildTowerGeometry(Transform t, float offsetX, float offsetZ, CMats m)
        {
            Box(t, "Tower_Body", new Vector3(offsetX, 2.8f, offsetZ), new Vector3(2.6f, 5.6f, 2.6f), m.stone);
            Box(t, "Tower_Plinth", new Vector3(offsetX, 0.4f, offsetZ), new Vector3(2.94f, 0.8f, 2.94f), m.stoneDark);
            Box(t, "Tower_Band", new Vector3(offsetX, 3.55f, offsetZ), new Vector3(2.72f, 0.2f, 2.72f), m.stoneLight);
            Box(t, "Tower_Cornice", new Vector3(offsetX, 5.64f, offsetZ), new Vector3(3.0f, 0.24f, 3.0f), m.stoneLight);
            // crenellations: 3 per side
            for (int s = 0; s < 4; s++)
            {
                float ang = s * 90f;
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 off = Quaternion.Euler(0f, ang, 0f) * new Vector3(i * 1.0f, 0f, 1.2f);
                    Box(t, "Tower_Merlon" + s + "_" + (i + 1), new Vector3(offsetX + off.x, 5.76f + 0.36f, offsetZ + off.z), new Vector3(0.56f, 0.72f, 0.34f), m.stone, new Vector3(0f, ang, 0f));
                }
            }
            // corner merlons
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    Box(t, "Tower_CornerMerlon" + cx + "_" + cz, new Vector3(offsetX + cx * 1.22f, 5.76f + 0.36f, offsetZ + cz * 1.22f), new Vector3(0.5f, 0.72f, 0.5f), m.stoneDark);
            // arrow slits on the front (+Z) face
            for (int i = 0; i < 2; i++)
                Box(t, "Tower_Slit" + i, new Vector3(offsetX, 2.6f + i * 1.4f, offsetZ + 1.31f), new Vector3(0.18f, 0.62f, 0.04f), m.iron, default, false);
            // banner pole + flag on top
            Cyl(t, "Tower_Pole", new Vector3(offsetX, 6.5f + 0.7f, offsetZ), new Vector3(0.06f, 0.9f, 0.06f), m.ironTrim);
            Box(t, "Tower_Flag", new Vector3(offsetX + 0.48f, 7.9f, offsetZ), new Vector3(0.9f, 0.5f, 0.04f), m.navy, default, false);
            Box(t, "Tower_FlagCrest", new Vector3(offsetX + 0.48f, 7.9f, offsetZ + 0.03f), new Vector3(0.2f, 0.2f, 0.03f), m.gold, new Vector3(0f, 0f, 45f), false);
            Sph(t, "Tower_Finial", new Vector3(offsetX, 6.5f + 1.62f, offsetZ), new Vector3(0.16f, 0.16f, 0.16f), m.gold);
        }

        // ------------------------------------------------------------------ gatehouse geometry

        private static void BuildGateGeometry(Transform t, float offsetZ, CMats m, bool doorLeaves)
        {
            // Piers: x -3.0..-1.4 and 1.4..3.0, height 5.2, thickness 1.6 (z -0.8..0.8)
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Gate_Pier" + s, new Vector3(s * 2.2f, 2.6f, offsetZ), new Vector3(1.6f, 5.2f, 1.6f), m.stone);
                Box(t, "Gate_PierPlinth" + s, new Vector3(s * 2.2f, 0.4f, offsetZ), new Vector3(1.76f, 0.8f, 1.76f), m.stoneDark);
                Box(t, "Gate_PierBand" + s, new Vector3(s * 2.2f, 3.1f, offsetZ), new Vector3(1.68f, 0.16f, 1.68f), m.stoneLight);
                Torch(t, "Gate_Torch" + s, new Vector3(s * 2.2f, 3.6f, offsetZ + 0.86f), m);
            }
            // wall above the opening (x -1.4..1.4, y 3.2..5.2)
            Box(t, "Gate_Lintel", new Vector3(0f, 4.2f, offsetZ), new Vector3(2.8f, 2.0f, 1.6f), m.stone);
            // arch voussoirs on both faces (decorative ring over the opening corners)
            for (int face = -1; face <= 1; face += 2)
            {
                for (int i = 0; i < 7; i++)
                {
                    float ang = 180f - i * 30f; // 180..0
                    float rad = 1.56f;
                    float x = Mathf.Cos(ang * Mathf.Deg2Rad) * rad;
                    float y = 3.2f + Mathf.Sin(ang * Mathf.Deg2Rad) * rad * 0.72f;
                    Box(t, "Gate_Voussoir" + face + "_" + i, new Vector3(x, y, offsetZ + face * 0.82f), new Vector3(0.46f, 0.42f, 0.12f), m.stoneLight, new Vector3(0f, 0f, ang - 90f), false);
                }
                // keystone
                Box(t, "Gate_Keystone" + face, new Vector3(0f, 3.2f + 1.56f * 0.72f + 0.18f, offsetZ + face * 0.85f), new Vector3(0.42f, 0.52f, 0.16f), m.gold, default, false);
            }
            // top cornice + crenellations over the gatehouse (width 6.0)
            Box(t, "Gate_Cornice", new Vector3(0f, 5.28f, offsetZ), new Vector3(6.12f, 0.22f, 1.78f), m.stoneLight);
            for (int i = 0; i < 6; i++)
            {
                float x = -2.5f + i * 1.0f;
                Box(t, "Gate_Merlon" + i, new Vector3(x, 5.62f + 0.36f, offsetZ), new Vector3(0.56f, 0.72f, 1.6f), m.stone);
            }
            // big crest banner over the opening (front +Z)
            Banner(t, "Gate_Banner", new Vector3(0f, 4.95f, offsetZ + 0.84f), 1.15f, 1.25f, m);
            // red pennants on the piers
            for (int s = -1; s <= 1; s += 2)
                Box(t, "Gate_Pennant" + s, new Vector3(s * 2.2f, 4.55f, offsetZ + 0.84f), new Vector3(0.5f, 0.8f, 0.04f), m.red, default, false);

            // wooden double doors swung open inward (towards -Z when front is +Z)
            if (doorLeaves)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var hinge = new GameObject("Gate_DoorPivot" + s).transform;
                    hinge.SetParent(t, false);
                    hinge.localPosition = new Vector3(s * 1.38f, 0f, offsetZ - 0.12f);
                    hinge.localRotation = Quaternion.Euler(0f, s * 102f, 0f);
                    float dir = -s; // leaf extends into the opening from the hinge
                    Transform d = hinge;
                    Box(d, "Door_Leaf" + s, new Vector3(dir * 0.66f, 1.5f, 0f), new Vector3(1.32f, 3.0f, 0.14f), m.wood);
                    for (int b = 0; b < 3; b++)
                        Box(d, "Door_Band" + s + b, new Vector3(dir * 0.66f, 0.5f + b * 1.0f, 0.08f), new Vector3(1.28f, 0.12f, 0.04f), m.iron, default, false);
                    Cyl(d, "Door_Ring" + s, new Vector3(dir * 1.12f, 1.45f, 0.1f), new Vector3(0.16f, 0.02f, 0.16f), m.ironTrim, new Vector3(90f, 0f, 0f), false);
                }
            }
        }

        // ------------------------------------------------------------------ prefab builders

        private static void SavePrefab(GameObject root, string path)
        {
            bool ok;
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            if (!ok || asset == null) Debug.LogError("[CastlePrefabBuilder] Failed to save " + path);
            else Debug.Log("[CastlePrefabBuilder] Built " + path);
            Object.DestroyImmediate(root);
        }

        [MenuItem("ChromaDemo/Art/Castle/Rebuild Castle Prefabs")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(MatsDir); Directory.CreateDirectory(TexturesDir);
            AssetDatabase.Refresh();
            CMats m = EnsureMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                // Castle_Wall
                {
                    var root = new GameObject("Castle_Wall");
                    Transform t = root.transform;
                    BuildWallGeometry(t, 0f, m);
                    Collider(t, "Collider_Wall", new Vector3(0f, 1.8f, 0f), new Vector3(6.0f, 3.6f, 1.4f));
                    SavePrefab(root, WallPrefabPath);
                }
                // Castle_Tower
                {
                    var root = new GameObject("Castle_Tower");
                    Transform t = root.transform;
                    BuildTowerGeometry(t, 0f, 0f, m);
                    Collider(t, "Collider_Tower", new Vector3(0f, 2.8f, 0f), new Vector3(2.6f, 5.6f, 2.6f));
                    SavePrefab(root, TowerPrefabPath);
                }
                // Castle_Gate
                {
                    var root = new GameObject("Castle_Gate");
                    Transform t = root.transform;
                    BuildGateGeometry(t, 0f, m, true);
                    Collider(t, "Collider_PierL", new Vector3(-2.2f, 2.6f, 0f), new Vector3(1.6f, 5.2f, 1.6f));
                    Collider(t, "Collider_PierR", new Vector3(2.2f, 2.6f, 0f), new Vector3(1.6f, 5.2f, 1.6f));
                    Collider(t, "Collider_Lintel", new Vector3(0f, 4.2f, 0f), new Vector3(2.8f, 2.0f, 1.6f));
                    SavePrefab(root, GatePrefabPath);
                }
                // Castle_Front (assembled facade, ~27.4 m wide, front +Z)
                {
                    var root = new GameObject("Castle_Front");
                    Transform t = root.transform;
                    BuildGateGeometry(t, 0f, m, true);
                    Collider(t, "Collider_PierL", new Vector3(-2.2f, 2.6f, 0f), new Vector3(1.6f, 5.2f, 1.6f));
                    Collider(t, "Collider_PierR", new Vector3(2.2f, 2.6f, 0f), new Vector3(1.6f, 5.2f, 1.6f));
                    Collider(t, "Collider_Lintel", new Vector3(0f, 4.2f, 0f), new Vector3(2.8f, 2.0f, 1.6f));
                    float[] towerX = { -4.1f, 4.1f, -12.5f, 12.5f };
                    foreach (float tx in towerX)
                    {
                        BuildTowerGeometry(t, tx, 0f, m);
                        Collider(t, "Collider_Tower" + tx.ToString("F0"), new Vector3(tx, 2.8f, 0f), new Vector3(2.6f, 5.6f, 2.6f));
                    }
                    float[] wallX = { -8.3f, 8.3f };
                    foreach (float wx in wallX)
                    {
                        BuildWallGeometry(t, wx, m);
                        Collider(t, "Collider_Wall" + wx.ToString("F0"), new Vector3(wx, 1.8f, 0f), new Vector3(6.0f, 3.6f, 1.4f));
                    }
                    SavePrefab(root, FrontPrefabPath);
                }
                // NPC_CastleGuard
                BuildGuard(Path.GetDirectoryName(GuardPrefabPath));
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CastlePrefabBuilder] Built castle prefabs in " + OutDir);
        }

        // ------------------------------------------------------------------ NPC_CastleGuard

        private static void BuildGuard(string dir)
        {
            CMats m = EnsureMaterials();
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPrefabPath);
            if (modelPrefab == null) { Debug.LogError("[CastlePrefabBuilder] Missing " + PlayerModelPrefabPath); return; }

            var root = new GameObject("NPC_CastleGuard");
            Transform t = root.transform;

            // Nested Character_PlayerModel instance as the body; hide its straw hat to wear a steel helm.
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = "Model";
            model.transform.SetParent(t, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (string hatPart in new[] { "Cylinder.003", "Cylinder.006" })
            {
                Transform hat = FindDeep(model.transform, hatPart);
                if (hat != null) hat.gameObject.SetActive(false);
            }

            var gear = new GameObject("GuardGear").transform;
            gear.SetParent(t, false);

            // Steel kettle helm (dome + brim + nasal bar + gold crest ridge + navy plume)
            Sph(gear, "Helm_Dome", new Vector3(0f, 1.60f, 0.02f), new Vector3(0.74f, 0.44f, 0.74f), m.ironTrim);
            Cyl(gear, "Helm_Brim", new Vector3(0f, 1.52f, 0.02f), new Vector3(1.04f, 0.035f, 1.04f), m.iron);
            Box(gear, "Helm_Nasal", new Vector3(0f, 1.46f, 0.40f), new Vector3(0.09f, 0.30f, 0.06f), m.iron);
            Box(gear, "Helm_Ridge", new Vector3(0f, 1.80f, 0.02f), new Vector3(0.07f, 0.08f, 0.66f), m.gold);
            Sph(gear, "Helm_Plume", new Vector3(0f, 1.92f, -0.10f), new Vector3(0.16f, 0.26f, 0.3f), m.navy, new Vector3(-25f, 0f, 0f));
            Sph(gear, "Helm_PlumeTip", new Vector3(0f, 2.00f, -0.30f), new Vector3(0.12f, 0.14f, 0.22f), m.red, new Vector3(-30f, 0f, 0f));

            // Navy tabard with gold crest on the chest
            Box(gear, "Tabard_Body", new Vector3(0f, 0.82f, 0.245f), new Vector3(0.50f, 0.70f, 0.05f), m.navy, default, false);
            Box(gear, "Tabard_Crest", new Vector3(0f, 0.95f, 0.278f), new Vector3(0.17f, 0.17f, 0.03f), m.gold, new Vector3(0f, 0f, 45f), false);
            Box(gear, "Tabard_Hem", new Vector3(0f, 0.50f, 0.248f), new Vector3(0.52f, 0.07f, 0.055f), m.gold, default, false);
            // shoulder pauldrons
            for (int s = -1; s <= 1; s += 2)
                Sph(gear, "Pauldron" + s, new Vector3(s * 0.42f, 1.06f, 0.02f), new Vector3(0.30f, 0.22f, 0.32f), m.ironTrim);

            // Round shield on the left arm (-X), face +Z
            Cyl(gear, "Shield_Rim", new Vector3(-0.76f, 0.74f, 0.20f), new Vector3(0.68f, 0.035f, 0.68f), m.ironTrim, new Vector3(90f, 0f, 0f));
            Cyl(gear, "Shield_Face", new Vector3(-0.76f, 0.74f, 0.245f), new Vector3(0.58f, 0.03f, 0.58f), m.wood, new Vector3(90f, 0f, 0f));
            Sph(gear, "Shield_Boss", new Vector3(-0.76f, 0.74f, 0.30f), new Vector3(0.20f, 0.20f, 0.14f), m.gold);
            Box(gear, "Shield_Crest", new Vector3(-0.76f, 0.74f, 0.278f), new Vector3(0.30f, 0.10f, 0.03f), m.navy, new Vector3(0f, 0f, 20f), false);
            Box(gear, "Shield_Crest2", new Vector3(-0.76f, 0.74f, 0.278f), new Vector3(0.30f, 0.10f, 0.03f), m.navy, new Vector3(0f, 0f, -20f), false);

            // Spear in the right hand (+X), upright with a slight outward tilt
            float sx = 0.80f;
            Cyl(gear, "Spear_Shaft", new Vector3(sx, 1.18f, 0.16f), new Vector3(0.055f, 1.16f, 0.055f), m.wood, new Vector3(0f, 0f, 4f));
            Cyl(gear, "Spear_Collar", new Vector3(sx - 0.035f, 2.30f, 0.16f), new Vector3(0.09f, 0.05f, 0.09f), m.gold, new Vector3(0f, 0f, 4f));
            Sph(gear, "Spear_Head", new Vector3(sx - 0.06f, 2.56f, 0.16f), new Vector3(0.16f, 0.40f, 0.07f), m.ironTrim, new Vector3(0f, 0f, 4f));
            Sph(gear, "Spear_Tip", new Vector3(sx - 0.075f, 2.76f, 0.16f), new Vector3(0.08f, 0.16f, 0.045f), m.gold, new Vector3(0f, 0f, 4f));
            Cyl(gear, "Spear_Butt", new Vector3(sx + 0.045f, 0.06f, 0.16f), new Vector3(0.075f, 0.07f, 0.075f), m.iron, new Vector3(0f, 0f, 4f));

            SavePrefab(root, GuardPrefabPath);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
