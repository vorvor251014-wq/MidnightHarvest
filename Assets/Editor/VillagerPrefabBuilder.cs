using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the game-ready villager visual prefabs from the artist-supplied FBX
    /// (Assets/Art/Characters/Villager.fbx) without touching the source file.
    ///
    /// Two variants are produced (identical geometry, pivot, scale and eyes):
    ///  - Character_Villager.prefab: warm palette (Assets/Art/Characters/Materials/Villager/M_Vill_*.mat).
    ///  - Character_Villager_OriginalColors.prefab: copies of the FBX's original embedded
    ///    URP/Lit material colours (Assets/Art/Characters/Materials/Villager/Original/M_VillOrig_*.mat).
    /// Both use the shared new eyes: off-white sclera (M_Char_Sclera) + dark pupils (M_Char_Pupil),
    /// seated on the eyeball mesh Sphere.016 exactly like Character_PlayerModel.
    ///
    /// The FBX (11 static mesh parts, chibi villager with conical straw hat, beard, shirt,
    /// overalls shorts and sandals) has no rig/anim/clips and no stray camera/light/disc.
    /// Normalises: faces +Z (source already does), feet pivot at y = 0, height 1.80 m,
    /// horizontal pivot at the character's centre. Bounds are measured from real vertices
    /// (several parts carry large negative scales where renderer AABB would be inflated).
    ///
    /// Safe to run again. The FBX itself is never modified.
    /// </summary>
    public static class VillagerPrefabBuilder
    {
        public const string FbxPath = "Assets/Art/Characters/Villager.fbx";
        public const string PrefabPath = "Assets/Art/Characters/Character_Villager.prefab";
        public const string OriginalColorsPrefabPath = "Assets/Art/Characters/Character_Villager_OriginalColors.prefab";
        public const string MaterialsDir = "Assets/Art/Characters/Materials";
        public const string VillagerMaterialsDir = "Assets/Art/Characters/Materials/Villager";
        public const string VillagerOriginalMaterialsDir = "Assets/Art/Characters/Materials/Villager/Original";
        public const float TargetHeight = 1.8f;

        private struct PaletteEntry
        {
            public string MaterialName;
            public string PartName;
            public Color BaseColor;
            public float Smoothness;
            public float Metallic;

            public PaletteEntry(string materialName, string partName, float r, float g, float b, float smoothness, float metallic = 0f)
            {
                MaterialName = materialName;
                PartName = partName;
                BaseColor = new Color(r, g, b, 1f);
                Smoothness = smoothness;
                Metallic = metallic;
            }
        }

        // Per-part mapping: FBX part name -> palette material. Part roles were identified from
        // debug renders: Cone = conical straw hat, Quadsphere = head, Cube = hands, Quadsphere.031
        // = legs (same skin material as head), Quadsphere.012 = big beard/moustache, Quadsphere.002
        // = shirt with sleeves, Quadsphere.003 = suspenders, Quadsphere.004 = overalls shorts,
        // Cylinder = strap buttons, Quadsphere.016 = straw sandals, Sphere.016 = eyes.
        private static readonly PaletteEntry[] Palette =
        {
            //  part                material name        r      g      b     smooth  metal
            new PaletteEntry("M_Vill_StrawHat", "Cone",             0.80f, 0.65f, 0.31f, 0.12f), // conical straw hat
            new PaletteEntry("M_Vill_Skin",     "Quadsphere",       0.86f, 0.63f, 0.48f, 0.22f), // head
            new PaletteEntry("M_Vill_Skin",     "Quadsphere.031",   0.86f, 0.63f, 0.48f, 0.22f), // legs
            new PaletteEntry("M_Vill_Skin",     "Cube",             0.86f, 0.63f, 0.48f, 0.22f), // hands
            new PaletteEntry("M_Vill_Beard",    "Quadsphere.012",   0.86f, 0.84f, 0.80f, 0.15f), // big beard / moustache
            new PaletteEntry("M_Vill_Shirt",    "Quadsphere.002",   0.86f, 0.80f, 0.68f, 0.10f), // shirt + sleeves
            new PaletteEntry("M_Vill_Overalls", "Quadsphere.003",   0.14f, 0.27f, 0.45f, 0.12f), // suspenders
            new PaletteEntry("M_Vill_Overalls", "Quadsphere.004",   0.14f, 0.27f, 0.45f, 0.12f), // overalls shorts
            new PaletteEntry("M_Vill_Brass",    "Cylinder",         0.80f, 0.62f, 0.28f, 0.55f, 0.65f), // strap buttons
            new PaletteEntry("M_Vill_Sandals",  "Quadsphere.016",   0.70f, 0.54f, 0.25f, 0.18f), // straw sandals
            new PaletteEntry("M_Char_Sclera",   "Sphere.016",       0.94f, 0.92f, 0.87f, 0.35f), // white of the eyes (shared with farmer)
            new PaletteEntry("M_Char_Pupil",    null,               0.055f, 0.045f, 0.04f, 0.55f), // dark pupils (generated spheres, shared)
        };

        // FBX embedded material names (Thai) -> ASCII suffix for the copied original-colour
        // material assets under Materials/Villager/Original (M_VillOrig_<suffix>.mat).
        private static readonly Dictionary<string, string> OriginalMatSuffix = new Dictionary<string, string>
        {
            { "หมวก.2", "Hat_2" },
            { "ผิว.004", "Skin_004" },
            { "ผิว.002", "Skin_002" },
            { "เหล็ก.003", "Iron_003" },
            { "เอี้ยม 2.001", "Overalls_2_001" },
            { "เอี้ยม 1.003", "Overalls_1_003" },
            { "เอี้ยม 1", "Overalls_1" },
            { "ถุงมือ.001", "Glove_001" },
            { "Material.003", "Material_003" },
            { "Sphere.016", "Sphere_016" },
        };

        [MenuItem("ChromaDemo/Art/Characters/Rebuild Villager Prefabs")]
        public static void RebuildFromMenu()
        {
            Build();
            BuildOriginalColors();
        }

        /// <summary>Palette variant -> Character_Villager.prefab.</summary>
        public static GameObject Build()
        {
            return BuildVariant(false, PrefabPath);
        }

        /// <summary>Original FBX colours variant (new eyes kept) -> Character_Villager_OriginalColors.prefab.</summary>
        public static GameObject BuildOriginalColors()
        {
            return BuildVariant(true, OriginalColorsPrefabPath);
        }

        private static GameObject BuildVariant(bool originalColors, string outputPath)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                Debug.LogError("[VillagerPrefabBuilder] Source FBX not found: " + FbxPath);
                return null;
            }

            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(VillagerMaterialsDir);
            if (originalColors)
            {
                Directory.CreateDirectory(VillagerOriginalMaterialsDir);
            }
            AssetDatabase.Refresh();

            Dictionary<string, Material> materials = CreatePaletteMaterials();

            GameObject root = new GameObject("Character_Villager");
            GameObject model = Object.Instantiate(fbx, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // 1) Materials.
            int assigned = 0;
            if (originalColors)
            {
                assigned += ApplyOriginalMaterials(model.transform);
            }

            foreach (PaletteEntry entry in Palette)
            {
                if (string.IsNullOrEmpty(entry.PartName))
                {
                    continue; // generated part (pupils), not an FBX mesh
                }
                if (originalColors && entry.PartName != "Sphere.016")
                {
                    continue; // keep FBX original colours; new eyes are shared by both variants
                }
                Transform t = FindDeep(model.transform, entry.PartName);
                if (t == null)
                {
                    Debug.LogWarning("[VillagerPrefabBuilder] Part not found in FBX: " + entry.PartName);
                    continue;
                }
                MeshRenderer renderer = t.GetComponent<MeshRenderer>();
                if (renderer == null)
                {
                    continue;
                }
                renderer.sharedMaterial = materials[entry.MaterialName];
                assigned++;
            }

            // 2) New eyes: white eyeballs come from Sphere.016 + M_Char_Sclera; add dark pupils seated
            // on the front surface of each eyeball (model space = native FBX space here).
            AddEyePupils(model.transform, materials);

            // 3) Measure real vertex bounds (renderer AABB is inflated by rotated/negatively-scaled parts).
            Bounds bounds;
            if (!ComputeVertexBounds(model, out bounds))
            {
                Debug.LogError("[VillagerPrefabBuilder] No visible renderers; aborting.");
                Object.DestroyImmediate(root);
                return null;
            }

            float nativeHeight = bounds.size.y;
            float scale = TargetHeight / nativeHeight;
            Vector3 center = bounds.center;

            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-center.x * scale, -bounds.min.y * scale, -center.z * scale);

            // 4) Save prefab.
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[VillagerPrefabBuilder] Built " + outputPath + " | originalColors=" + originalColors +
                      " | parts=" + assigned + " | nativeHeight=" + nativeHeight.ToString("F3") +
                      " scale=" + scale.ToString("F3") + " | nativeCenter=" + center.ToString("F3") +
                      " nativeMinY=" + bounds.min.y.ToString("F3"));
            return prefab;
        }

        /// <summary>World-space bounds of every vertex of every mesh renderer under the model.</summary>
        private static bool ComputeVertexBounds(GameObject model, out Bounds bounds)
        {
            bounds = new Bounds();
            bool has = false;
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy)
                {
                    continue;
                }
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }
                Vector3[] verts = mf.sharedMesh.vertices;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(verts[i]);
                    if (!has) { bounds = new Bounds(p, Vector3.zero); has = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return has;
        }

        /// <summary>
        /// Copies the FBX embedded material of every non-eye part into
        /// Materials/Villager/Original/M_VillOrig_&lt;suffix&gt;.mat (URP/Lit, same colour/smoothness/metallic).
        /// Returns the number of parts reassigned.
        /// </summary>
        private static int ApplyOriginalMaterials(Transform model)
        {
            var copied = new Dictionary<string, Material>();
            int count = 0;
            int fallbackIndex = 0;
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Sphere.016")
                {
                    continue; // eyes always use the new sclera + pupil materials
                }
                Material src = r.sharedMaterial;
                if (src == null)
                {
                    continue;
                }
                Material copy;
                if (!copied.TryGetValue(src.name, out copy))
                {
                    string suffix;
                    if (!OriginalMatSuffix.TryGetValue(src.name, out suffix))
                    {
                        suffix = "Extra_" + fallbackIndex;
                        fallbackIndex++;
                        Debug.LogWarning("[VillagerPrefabBuilder] Unmapped FBX material '" + src.name + "' -> M_VillOrig_" + suffix);
                    }
                    copy = CreateOrUpdateOriginalMaterial(src, suffix);
                    copied[src.name] = copy;
                }
                r.sharedMaterial = copy;
                count++;
            }
            return count;
        }

        private static Material CreateOrUpdateOriginalMaterial(Material source, string suffix)
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null)
            {
                urp = Shader.Find("Standard");
            }

            string path = VillagerOriginalMaterialsDir + "/M_VillOrig_" + suffix + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urp);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = urp;
            }

            Color baseColor = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
            float smoothness = source.HasProperty("_Smoothness") ? source.GetFloat("_Smoothness") : 0.5f;
            float metallic = source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (source.HasProperty("_BaseMap"))
            {
                Texture tex = source.GetTexture("_BaseMap");
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Dictionary<string, Material> CreatePaletteMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var result = new Dictionary<string, Material>();
            foreach (PaletteEntry entry in Palette)
            {
                if (result.ContainsKey(entry.MaterialName))
                {
                    continue;
                }

                bool shared = entry.MaterialName.StartsWith("M_Char_");
                string dir = shared ? MaterialsDir : VillagerMaterialsDir;
                string path = dir + "/" + entry.MaterialName + ".mat";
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

                mat.SetColor("_BaseColor", entry.BaseColor);
                mat.SetFloat("_Smoothness", entry.Smoothness);
                mat.SetFloat("_Metallic", entry.Metallic);
                EditorUtility.SetDirty(mat);
                result[entry.MaterialName] = mat;
            }
            return result;
        }

        /// <summary>
        /// Adds two dark pupil spheres on the front surface of the fused eye mesh (Sphere.016).
        /// Same proportions as Character_PlayerModel so both characters share the same eye look.
        /// </summary>
        private static void AddEyePupils(Transform model, Dictionary<string, Material> materials)
        {
            Transform eye = FindDeep(model, "Sphere.016");
            if (eye == null)
            {
                Debug.LogWarning("[VillagerPrefabBuilder] Eye mesh Sphere.016 not found; no pupils added.");
                return;
            }
            MeshFilter mf = eye.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                return;
            }

            Material pupilMat = materials["M_Char_Pupil"];
            Mesh mesh = mf.sharedMesh;
            Vector3[] verts = mesh.vertices;
            Vector3[] w = new Vector3[verts.Length];
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            for (int i = 0; i < verts.Length; i++)
            {
                w[i] = eye.TransformPoint(verts[i]);
                minX = Mathf.Min(minX, w[i].x);
                maxX = Mathf.Max(maxX, w[i].x);
            }
            float midX = (minX + maxX) * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                bool negativeSide = side < 0;
                Vector3 bMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                Vector3 bMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                int count = 0;
                for (int i = 0; i < w.Length; i++)
                {
                    if (negativeSide ? (w[i].x > midX) : (w[i].x <= midX)) continue;
                    bMin = Vector3.Min(bMin, w[i]);
                    bMax = Vector3.Max(bMax, w[i]);
                    count++;
                }
                if (count == 0) continue;

                Vector3 size = bMax - bMin;
                float cx = (bMin.x + bMax.x) * 0.5f;
                float cy = (bMin.y + bMax.y) * 0.5f;
                float zFront = float.NegativeInfinity;
                for (int i = 0; i < w.Length; i++)
                {
                    if (Mathf.Abs(w[i].x - cx) < 0.02f && Mathf.Abs(w[i].y - cy) < 0.02f)
                    {
                        zFront = Mathf.Max(zFront, w[i].z);
                    }
                }
                if (float.IsNegativeInfinity(zFront)) zFront = bMax.z;

                // Pupil = flattened sphere: ~40% of eye width, ~56% of eye height, thin in z.
                float rx = size.x * 0.20f;
                float ry = size.y * 0.28f;
                float rz = size.z * 0.11f;
                float embed = size.x * 0.075f;

                GameObject pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Collider col = pupil.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                pupil.name = negativeSide ? "Eye_Pupil_L" : "Eye_Pupil_R"; // faces +Z: +X is the character's right
                pupil.transform.SetParent(model, false);
                pupil.transform.localPosition = new Vector3(cx, cy, zFront - embed);
                pupil.transform.localRotation = Quaternion.identity;
                pupil.transform.localScale = new Vector3(rx * 2f, ry * 2f, rz * 2f);
                pupil.GetComponent<MeshRenderer>().sharedMaterial = pupilMat;
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
