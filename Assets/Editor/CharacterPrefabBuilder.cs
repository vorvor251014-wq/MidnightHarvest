using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the game-ready player character visual prefabs from the artist-supplied FBX
    /// (Assets/Art/Characters/Character_Design_Game2.fbx) without touching the source file.
    ///
    /// Two variants are produced (identical geometry, pivot, scale and eyes):
    ///  - Character_PlayerModel.prefab: warm hand-picked palette (Assets/Art/Characters/Materials/M_Char_*.mat).
    ///  - Character_PlayerModel_OriginalColors.prefab: copies of the FBX's original embedded
    ///    URP/Lit material colours (Assets/Art/Characters/Materials/Original/M_CharOrig_*.mat).
    /// Both keep the new eyes: off-white sclera (M_Char_Sclera) + dark pupils (M_Char_Pupil).
    ///
    /// - Strips stray scene objects baked into the FBX (Camera, Light.001) and the dark shadow
    ///   disc mesh (Cylinder.002).
    /// - Eyes: the single FBX eye mesh (Sphere.001, two oval eyeballs fused in one mesh) gets an
    ///   off-white sclera material, and two flattened pupil spheres (Eye_Pupil_L / Eye_Pupil_R)
    ///   are added as children of "Model", seated on the front surface of each eyeball.
    /// - Normalises the model: faces +Z (source already does), feet pivot at y = 0,
    ///   height 1.80 m (including hat), horizontal pivot at the character's centre.
    /// - Output: root prefab object + "Model" child.
    ///
    /// Safe to run again. The FBX itself is never modified.
    /// </summary>
    public static class CharacterPrefabBuilder
    {
        public const string FbxPath = "Assets/Art/Characters/Character_Design_Game2.fbx";
        public const string PrefabPath = "Assets/Art/Characters/Character_PlayerModel.prefab";
        public const string OriginalColorsPrefabPath = "Assets/Art/Characters/Character_PlayerModel_OriginalColors.prefab";
        public const string MaterialsDir = "Assets/Art/Characters/Materials";
        public const string OriginalMaterialsDir = "Assets/Art/Characters/Materials/Original";
        public const float TargetHeight = 1.8f;

        private static readonly string[] StrippedObjects = { "Camera", "Light.001", "Cylinder.002" };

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

        // Per-part mapping: FBX part name -> our palette material. Source material names are
        // unreliable (most are white 0.91), so we key on the part transform name.
        private static readonly PaletteEntry[] Palette =
        {
            //  part                material suffix      r      g      b     smooth  metal
            new PaletteEntry("M_Char_Skin",       "Quadsphere.006", 0.84f, 0.62f, 0.46f, 0.25f), // head
            new PaletteEntry("M_Char_HatStraw",   "Cylinder.003",   0.80f, 0.64f, 0.34f, 0.15f), // hat crown + brim
            new PaletteEntry("M_Char_HatBand",    "Cylinder.006",   0.33f, 0.20f, 0.12f, 0.20f), // leather hat band
            new PaletteEntry("M_Char_Mustache",   "Quadsphere.001", 0.30f, 0.21f, 0.15f, 0.15f),
            new PaletteEntry("M_Char_Sclera",     "Sphere.001",     0.94f, 0.92f, 0.87f, 0.35f), // white of the eyes (eyeball mesh)
            new PaletteEntry("M_Char_Pupil",      null,             0.055f, 0.045f, 0.04f, 0.55f), // dark pupils (generated spheres)
            new PaletteEntry("M_Char_Shirt",      "Quadsphere.007", 0.86f, 0.80f, 0.68f, 0.10f), // linen body + sleeves + legs
            new PaletteEntry("M_Char_Overalls",   "Quadsphere.008", 0.13f, 0.26f, 0.44f, 0.12f), // blue overalls
            new PaletteEntry("M_Char_Collar",     "Quadsphere.011", 0.93f, 0.90f, 0.82f, 0.12f),
            new PaletteEntry("M_Char_Glove",      "Cube.001",       0.48f, 0.31f, 0.18f, 0.20f), // leather work gloves
            new PaletteEntry("M_Char_Belt",       "Quadsphere.009", 0.30f, 0.19f, 0.11f, 0.25f),
            new PaletteEntry("M_Char_BeltTrim",   "Quadsphere.015", 0.20f, 0.13f, 0.08f, 0.20f),
            new PaletteEntry("M_Char_Strap",      "Quadsphere.013", 0.36f, 0.23f, 0.13f, 0.30f), // suspender clips
            new PaletteEntry("M_Char_Pouch",      "Quadsphere.017", 0.42f, 0.27f, 0.15f, 0.25f), // belt pouch
            new PaletteEntry("M_Char_Bag",        "Cube.005",       0.10f, 0.22f, 0.38f, 0.20f), // blue satchel
            new PaletteEntry("M_Char_Brass",      "Circle.003",     0.80f, 0.62f, 0.28f, 0.55f, 0.65f), // bag clasp
            new PaletteEntry("M_Char_Brass",      "Cylinder.001",   0.80f, 0.62f, 0.28f, 0.55f, 0.65f), // chest button
            new PaletteEntry("M_Char_Brass",      "Cylinder.005",   0.80f, 0.62f, 0.28f, 0.55f, 0.65f), // chest button
            new PaletteEntry("M_Char_Brass",      "Quadsphere.014", 0.80f, 0.62f, 0.28f, 0.55f, 0.65f), // belt buckle frame
        };

        // FBX embedded material names (Thai) -> ASCII suffix for the copied original-colour
        // material assets under Materials/Original (M_CharOrig_<suffix>.mat).
        private static readonly Dictionary<string, string> OriginalMatSuffix = new Dictionary<string, string>
        {
            { "เหล็ก.001", "Iron_001" },
            { "ถุงมือ.001", "Glove_001" },
            { "กระเป๋า", "Bag" },
            { "ถุงมือ", "Glove" },
            { "หมวก.001", "Hat_001" },
            { "เสื้อ", "Shirt" },
            { "หมวก.002", "Hat_002" },
            { "ผิว.001", "Skin_001" },
            { "เอี้ยม 2", "Overalls" },
            { "ปกเสื้อ", "Collar" },
            { "เหล็ก.003", "Iron_003" },
            { "เหล็ก", "Iron" },
            { "Material.004", "Material_004" },
            { "Sphere.016", "Sphere_016" },
        };

        [MenuItem("ChromaDemo/Art/Characters/Rebuild Character Player Model Prefabs")]
        public static void RebuildFromMenu()
        {
            Build();
            BuildOriginalColors();
        }

        /// <summary>Palette variant -> Character_PlayerModel.prefab.</summary>
        public static GameObject Build()
        {
            return BuildVariant(false, PrefabPath);
        }

        /// <summary>Original FBX colours variant (new eyes kept) -> Character_PlayerModel_OriginalColors.prefab.</summary>
        public static GameObject BuildOriginalColors()
        {
            return BuildVariant(true, OriginalColorsPrefabPath);
        }

        private static GameObject BuildVariant(bool originalColors, string outputPath)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                Debug.LogError("[CharacterPrefabBuilder] Source FBX not found: " + FbxPath);
                return null;
            }

            Directory.CreateDirectory(MaterialsDir);
            if (originalColors)
            {
                Directory.CreateDirectory(OriginalMaterialsDir);
            }
            AssetDatabase.Refresh();

            // Old dark-eye material replaced by M_Char_Sclera + M_Char_Pupil (keep the folder clean).
            string legacyEyes = MaterialsDir + "/M_Char_Eyes.mat";
            if (File.Exists(legacyEyes))
            {
                AssetDatabase.DeleteAsset(legacyEyes);
            }

            Dictionary<string, Material> materials = CreatePaletteMaterials();

            GameObject root = new GameObject("Character_PlayerModel");
            GameObject model = Object.Instantiate(fbx, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // 1) Strip stray scene objects and shadow disc baked into the FBX.
            foreach (string stripName in StrippedObjects)
            {
                Transform t = FindDeep(model.transform, stripName);
                if (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            // 2) Materials.
            // Original-colours variant: every part except the eyes keeps its FBX embedded material,
            // copied into an asset file so the prefab owns stable materials (FBX untouched).
            int assigned = 0;
            if (originalColors)
            {
                assigned += ApplyOriginalMaterials(model.transform);
            }

            // Palette assignment (the original-colours variant only overrides the eye sclera).
            foreach (PaletteEntry entry in Palette)
            {
                if (string.IsNullOrEmpty(entry.PartName))
                {
                    continue; // generated part (e.g. pupils), not an FBX mesh
                }
                if (originalColors && entry.PartName != "Sphere.001")
                {
                    continue; // keep FBX original colours; new eyes are shared by both variants
                }
                Transform t = FindDeep(model.transform, entry.PartName);
                if (t == null)
                {
                    Debug.LogWarning("[CharacterPrefabBuilder] Part not found in FBX: " + entry.PartName);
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

            // 2b) White eyeballs already come from Sphere.001 + M_Char_Sclera; add dark pupils seated
            // on the front surface of each eyeball (model space = native FBX space here).
            AddEyePupils(model.transform, materials);

            // 3) Measure the remaining visible geometry in model-local space.
            Bounds bounds = new Bounds();
            bool hasBounds = false;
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
                // World bounds of the freshly instantiated model (root at origin, identity).
                Bounds wb = r.bounds;
                if (!hasBounds) { bounds = wb; hasBounds = true; }
                else { bounds.Encapsulate(wb); }
            }

            if (!hasBounds)
            {
                Debug.LogError("[CharacterPrefabBuilder] No visible renderers after strip; aborting.");
                Object.DestroyImmediate(root);
                return null;
            }

            float nativeHeight = bounds.size.y;
            float scale = TargetHeight / nativeHeight;
            Vector3 center = bounds.center;

            // Model child: scaled uniformly, feet centre moved to root origin.
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-center.x * scale, -bounds.min.y * scale, -center.z * scale);

            // 4) Save prefab.
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CharacterPrefabBuilder] Built " + outputPath + " | originalColors=" + originalColors +
                      " | parts=" + assigned + " | nativeHeight=" + nativeHeight.ToString("F3") +
                      " scale=" + scale.ToString("F3") + " | nativeCenter=" + center.ToString("F3") +
                      " nativeMinY=" + bounds.min.y.ToString("F3"));
            return prefab;
        }

        /// <summary>
        /// Copies the FBX embedded material of every non-eye part into
        /// Materials/Original/M_CharOrig_&lt;suffix&gt;.mat (URP/Lit, same colour/smoothness/metallic).
        /// Returns the number of parts reassigned.
        /// </summary>
        private static int ApplyOriginalMaterials(Transform model)
        {
            var copied = new Dictionary<string, Material>();
            int count = 0;
            int fallbackIndex = 0;
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Sphere.001")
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
                        Debug.LogWarning("[CharacterPrefabBuilder] Unmapped FBX material '" + src.name + "' -> M_CharOrig_" + suffix);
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

            string path = OriginalMaterialsDir + "/M_CharOrig_" + suffix + ".mat";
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

                string path = MaterialsDir + "/" + entry.MaterialName + ".mat";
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
        /// Adds two dark pupil spheres on the front surface of the fused eye mesh (Sphere.001).
        /// The eye mesh holds two oval eyeballs left/right of the face centre; each side's centre
        /// and front-surface z are measured from its vertices so the pupils sit on the dome.
        /// Pupils are parented to "Model" in native FBX space, so they inherit the final scale/pivot.
        /// </summary>
        private static void AddEyePupils(Transform model, Dictionary<string, Material> materials)
        {
            Transform eye = FindDeep(model, "Sphere.001");
            if (eye == null)
            {
                Debug.LogWarning("[CharacterPrefabBuilder] Eye mesh Sphere.001 not found; no pupils added.");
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
