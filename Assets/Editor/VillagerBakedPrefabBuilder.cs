using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the baked-texture villager prefab from the artist-supplied FBX
    /// (Assets/Art/Characters/Villager_Baked.fbx) without touching the source file.
    ///
    /// The FBX has 2 meshes (body "ชาวบ้านเติมสี" 8,588 verts + separate eyes "ชาวบ้านเติมสี_ตา"
    /// 3,860 verts; same 1.574 m chibi geometry as Villager.fbx, faces +Z, upright) and 2 embedded
    /// PNG textures that Unity does not extract (the FBX references them externally + embeds the
    /// PNG bytes). They were extracted from the FBX binary into:
    ///   - Assets/Art/Characters/Textures/Villager_Baked_Body.png (2048x2048)
    ///   - Assets/Art/Characters/Textures/Villager_Baked_Eyes.png (1024x1024)
    /// Materials: Assets/Art/Characters/Materials/Villager/M_VillagerBaked_{Body,Eyes}.mat (URP/Lit).
    ///
    /// Eyes: the eye texture is white sclera with a dark rim and no pupil, so the shared dark pupil
    /// spheres (Eye_Pupil_L / Eye_Pupil_R, M_Char_Pupil) are added on the eye front surface using the
    /// same native-space eye layout as the other villager variants.
    ///
    /// Prefab: Assets/Art/Characters/Character_Villager_Baked.prefab
    ///   root (pivot at feet centre, faces +Z, height 1.80 m) > "Model" (normalising transform) > FBX meshes + pupils.
    /// Safe to run again. The FBX itself is never modified.
    /// </summary>
    public static class VillagerBakedPrefabBuilder
    {
        public const string FbxPath = "Assets/Art/Characters/Villager_Baked.fbx";
        public const string BodyTexturePath = "Assets/Art/Characters/Textures/Villager_Baked_Body.png";
        public const string EyesTexturePath = "Assets/Art/Characters/Textures/Villager_Baked_Eyes.png";
        public const string MaterialsDir = "Assets/Art/Characters/Materials/Villager";
        public const string BodyMaterialPath = MaterialsDir + "/M_VillagerBaked_Body.mat";
        public const string EyesMaterialPath = MaterialsDir + "/M_VillagerBaked_Eyes.mat";
        public const string PrefabPath = "Assets/Art/Characters/Character_Villager_Baked.prefab";
        public const string SharedMaterialsDir = "Assets/Art/Characters/Materials";
        public const float TargetHeight = 1.8f;
        private const string BodyPartName = "ชาวบ้านเติมสี";
        private const string EyesPartName = "ชาวบ้านเติมสี_ตา";

        // Native-space eye layout (same model space as Villager.fbx at origin, upright, faces +Z).
        // Values measured from Villager.fbx Sphere.016 (left = -X, right = +X, faces +Z).
        private static readonly Vector3 EyeLeftCenter = new Vector3(-0.0597f, 0.7577f, 0.2424f);  // zFront 0.2523 - embed 0.0099
        private static readonly Vector3 EyeRightCenter = new Vector3(0.0988f, 0.7577f, 0.2424f);
        private static readonly Vector3 PupilScale = new Vector3(0.0526f, 0.0568f, 0.0270f);       // 2*rx, 2*ry, 2*rz

        [MenuItem("ChromaDemo/Art/Characters/Rebuild Villager Baked Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                Debug.LogError("[VillagerBakedPrefabBuilder] Source FBX not found: " + FbxPath);
                return null;
            }
            if (!File.Exists(BodyTexturePath) || !File.Exists(EyesTexturePath))
            {
                Debug.LogError("[VillagerBakedPrefabBuilder] Baked textures missing under Assets/Art/Characters/Textures/");
                return null;
            }

            Directory.CreateDirectory(MaterialsDir);
            ConfigureTexture(BodyTexturePath, 2048);
            ConfigureTexture(EyesTexturePath, 1024);
            AssetDatabase.Refresh();

            Material bodyMat = CreateOrUpdateMaterial(BodyMaterialPath, BodyTexturePath, 0.15f);
            Material eyesMat = CreateOrUpdateMaterial(EyesMaterialPath, EyesTexturePath, 0.45f);

            GameObject root = new GameObject("Character_Villager_Baked");
            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(root.transform, false);

            // The FBX root is identity; its two mesh children keep their own baked local transforms.
            GameObject meshGo = Object.Instantiate(fbx);
            meshGo.name = "Mesh";
            meshGo.transform.SetParent(modelGo.transform, false);

            int bodyCount = 0, eyeCount = 0;
            foreach (MeshRenderer r in meshGo.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == EyesPartName)
                {
                    r.sharedMaterial = eyesMat;
                    eyeCount++;
                }
                else
                {
                    r.sharedMaterial = bodyMat;
                    bodyCount++;
                }
            }
            if (bodyCount == 0 || eyeCount == 0)
            {
                Debug.LogWarning("[VillagerBakedPrefabBuilder] Unexpected FBX parts: body=" + bodyCount + " eyes=" + eyeCount);
            }

            // Shared dark pupils (the eye texture has no pupil).
            AddPupils(modelGo.transform, CreateOrUpdatePupilMaterial());

            // Real vertex bounds with root at origin and Model at identity (native space).
            Bounds bounds;
            if (!ComputeVertexBounds(modelGo, out bounds))
            {
                Debug.LogError("[VillagerBakedPrefabBuilder] No visible renderers; aborting.");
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

            Debug.Log("[VillagerBakedPrefabBuilder] Built " + PrefabPath + " | nativeHeight=" + nativeHeight.ToString("F3") +
                      " scale=" + scale.ToString("F3") + " | nativeCenter=" + center.ToString("F3") +
                      " nativeMinY=" + bounds.min.y.ToString("F3") + " | meshes body=" + bodyCount + " eyes=" + eyeCount);
            return prefab;
        }

        private static void ConfigureTexture(string path, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateMaterial(string path, string texturePath, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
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
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Smoothness", smoothness);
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
