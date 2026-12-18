using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the textured villager prefab from the artist-supplied coloured FBX
    /// (Assets/Art/Characters/Villager_Colored.fbx) without touching the source file.
    ///
    /// The FBX is a single merged mesh (12,308 verts, 1 submesh) whose UVs are packed for the
    /// embedded 2048x2048 colour sheet (the FBX references "ชาวบ้านเติมสี.fbm\ชาวบ้านเติมสี.png"
    /// as an embedded PNG; Unity does not extract it, so the identical PNG extracted from the FBX
    /// lives at Assets/Art/Characters/Textures/Villager_Colored.png).
    ///
    /// - Material: Assets/Art/Characters/Materials/Villager/M_VillagerColored.mat (URP/Lit, _BaseMap = sheet).
    /// - Prefab: Assets/Art/Characters/Character_Villager_Colored.prefab
    ///   root (pivot at feet centre, faces +Z, height 1.80 m) > "Model" (normalising transform) > "Mesh" (FBX root,
    ///   keeps its own baked local transform: euler (270,0,0), scale 100).
    /// - Eyes: the colour sheet paints the eyeballs white (no dark pupil), so the shared dark pupil
    ///   spheres (Eye_Pupil_L / Eye_Pupil_R, M_Char_Pupil) are added on the eye front surface using the
    ///   same native-space eye layout as the untextured villager (measured from Villager.fbx Sphere.016).
    ///
    /// Safe to run again. The FBX itself is never modified.
    /// </summary>
    public static class VillagerColoredPrefabBuilder
    {
        public const string FbxPath = "Assets/Art/Characters/Villager_Colored.fbx";
        public const string TexturePath = "Assets/Art/Characters/Textures/Villager_Colored.png";
        public const string MaterialsDir = "Assets/Art/Characters/Materials/Villager";
        public const string MaterialPath = MaterialsDir + "/M_VillagerColored.mat";
        public const string PrefabPath = "Assets/Art/Characters/Character_Villager_Colored.prefab";
        public const string SharedMaterialsDir = "Assets/Art/Characters/Materials";
        public const float TargetHeight = 1.8f;

        // Native-space eye layout (same model space as Villager.fbx at origin, upright, faces +Z).
        // Values measured from Villager.fbx Sphere.016 (left = -X, right = +X, faces +Z).
        private static readonly Vector3 EyeLeftCenter = new Vector3(-0.0597f, 0.7577f, 0.2424f);  // zFront 0.2523 - embed 0.0099
        private static readonly Vector3 EyeRightCenter = new Vector3(0.0988f, 0.7577f, 0.2424f);
        private static readonly Vector3 PupilScale = new Vector3(0.0526f, 0.0568f, 0.0270f);       // 2*rx, 2*ry, 2*rz

        [MenuItem("ChromaDemo/Art/Characters/Rebuild Villager Colored Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                Debug.LogError("[VillagerColoredPrefabBuilder] Source FBX not found: " + FbxPath);
                return null;
            }
            if (!File.Exists(TexturePath))
            {
                Debug.LogError("[VillagerColoredPrefabBuilder] Colour sheet texture not found: " + TexturePath);
                return null;
            }

            Directory.CreateDirectory(MaterialsDir);
            ConfigureTexture();
            AssetDatabase.Refresh();

            Material material = CreateOrUpdateMaterial();

            GameObject root = new GameObject("Character_Villager_Colored");
            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(root.transform, false);

            // Instantiate the FBX and keep its own baked local transform (euler 270, scale 100, offset).
            GameObject meshGo = Object.Instantiate(fbx);
            Vector3 bakedPos = meshGo.transform.localPosition;
            Quaternion bakedRot = meshGo.transform.localRotation;
            Vector3 bakedScale = meshGo.transform.localScale;
            meshGo.name = "Mesh";
            meshGo.transform.SetParent(modelGo.transform, false);
            meshGo.transform.localPosition = bakedPos;
            meshGo.transform.localRotation = bakedRot;
            meshGo.transform.localScale = bakedScale;

            foreach (MeshRenderer r in meshGo.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = material;
            }

            // Shared dark pupils (the colour sheet leaves the eyeballs white).
            AddPupils(modelGo.transform, CreateOrUpdatePupilMaterial());

            // Real vertex bounds with root at origin and Model at identity (native space).
            Bounds bounds;
            if (!ComputeVertexBounds(modelGo, out bounds))
            {
                Debug.LogError("[VillagerColoredPrefabBuilder] No visible renderers; aborting.");
                Object.DestroyImmediate(root);
                return null;
            }

            float nativeHeight = bounds.size.y;
            float scale = TargetHeight / nativeHeight;
            Vector3 center = bounds.center;

            modelGo.transform.localScale = Vector3.one * scale;
            modelGo.transform.localPosition = new Vector3(-center.x * scale, -bounds.min.y * scale, -center.z * scale);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[VillagerColoredPrefabBuilder] Built " + PrefabPath + " | nativeHeight=" + nativeHeight.ToString("F3") +
                      " scale=" + scale.ToString("F3") + " | nativeCenter=" + center.ToString("F3") +
                      " nativeMinY=" + bounds.min.y.ToString("F3") + " | material=" + MaterialPath);
            return prefab;
        }

        private static void ConfigureTexture()
        {
            var importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (importer == null)
            {
                return;
            }
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
            if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Smoothness", 0.15f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdatePupilMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            string path = SharedMaterialsDir + "/M_Char_Pupil.mat";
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
            mat.SetColor("_BaseColor", new Color(0.055f, 0.045f, 0.04f, 1f));
            mat.SetFloat("_Smoothness", 0.55f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AddPupils(Transform model, Material pupilMat)
        {
            AddPupil(model, "Eye_Pupil_L", EyeLeftCenter, pupilMat);
            AddPupil(model, "Eye_Pupil_R", EyeRightCenter, pupilMat);
        }

        private static void AddPupil(Transform model, string name, Vector3 nativeCenter, Material pupilMat)
        {
            GameObject pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider col = pupil.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            pupil.name = name;
            pupil.transform.SetParent(model, false);
            pupil.transform.localPosition = nativeCenter;
            pupil.transform.localRotation = Quaternion.identity;
            pupil.transform.localScale = PupilScale;
            pupil.GetComponent<MeshRenderer>().sharedMaterial = pupilMat;
        }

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
    }
}
