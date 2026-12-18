using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked player prefab (Assets/Resources/Network/NetworkPlayer.prefab) from
    /// primitives. Safe to run again - it recreates the prefab and the body material.
    /// </summary>
    public static class NetworkPlayerPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/NetworkPlayer.prefab";
        private const string MaterialsDir = "Assets/Materials/Network";
        private const string BodyMaterialPath = MaterialsDir + "/M_PlayerBody.mat";

        [MenuItem("ChromaDemo/Network/Rebuild Network Player Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            Material bodyMaterial = CreateOrUpdateBodyMaterial();

            var root = new GameObject("NetworkPlayer");
            root.transform.position = Vector3.zero;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            GameObject camGo = BuildFirstPersonRig(root.transform);
            GameObject bodyGo = BuildBodyVisual(root.transform, bodyMaterial);

            root.AddComponent<NetworkObject>();
            NetworkTransform networkTransform = root.AddComponent<NetworkTransform>();
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            networkTransform.Interpolate = true;

            NetworkPlayer networkPlayer = root.AddComponent<NetworkPlayer>();
            FirstPersonController fpc = root.AddComponent<FirstPersonController>();

            var fpcSo = new SerializedObject(fpc);
            fpcSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            fpcSo.ApplyModifiedPropertiesWithoutUndo();
            // Disabled on the prefab so remote copies never run input, cursor or camera logic.
            fpc.enabled = false;

            var npSo = new SerializedObject(networkPlayer);
            npSo.FindProperty("controller").objectReferenceValue = fpc;
            npSo.FindProperty("characterController").objectReferenceValue = cc;
            npSo.FindProperty("firstPersonRig").objectReferenceValue = camGo;
            npSo.FindProperty("bodyVisual").objectReferenceValue = bodyGo;
            npSo.FindProperty("bodyAnimator").objectReferenceValue = bodyGo.GetComponent<PlayerBodyAnimator>();
            npSo.ApplyModifiedPropertiesWithoutUndo();

            FarmInteractor interactor = root.AddComponent<FarmInteractor>();
            var interactorSo = new SerializedObject(interactor);
            interactorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            interactorSo.ApplyModifiedPropertiesWithoutUndo();

            EconomyInteractor economyInteractor = root.AddComponent<EconomyInteractor>();
            var economyInteractorSo = new SerializedObject(economyInteractor);
            economyInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            economyInteractorSo.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<PlayerInventory>();

            ItemInteractor itemInteractor = root.AddComponent<ItemInteractor>();
            var itemInteractorSo = new SerializedObject(itemInteractor);
            itemInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            itemInteractorSo.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<DungeonAgent>();

            DungeonInteractor dungeonInteractor = root.AddComponent<DungeonInteractor>();
            var dungeonInteractorSo = new SerializedObject(dungeonInteractor);
            dungeonInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            dungeonInteractorSo.ApplyModifiedPropertiesWithoutUndo();

            PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
            var playerCombatSo = new SerializedObject(playerCombat);
            playerCombatSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
            playerCombatSo.ApplyModifiedPropertiesWithoutUndo();

            var bodyPickupGo = new GameObject("BodyPickup");
            bodyPickupGo.transform.SetParent(root.transform, false);
            BoxCollider bodyPickupBox = bodyPickupGo.AddComponent<BoxCollider>();
            bodyPickupBox.center = new Vector3(0f, 0.35f, 0f);
            bodyPickupBox.size = new Vector3(1.0f, 0.7f, 1.6f);
            bodyPickupBox.isTrigger = false;
            DungeonBodyView bodyView = bodyPickupGo.AddComponent<DungeonBodyView>();
            var bodyViewSo = new SerializedObject(bodyView);
            bodyViewSo.FindProperty("ownerNetworkObject").objectReferenceValue = root.GetComponent<NetworkObject>();
            bodyViewSo.ApplyModifiedPropertiesWithoutUndo();

            camGo.SetActive(false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            RefreshNetworkObjectHash(prefab);

            Debug.Log("[NetworkPlayerPrefabBuilder] Built " + PrefabPath);
            return prefab;
        }

        /// <summary>
        /// NGO fills NetworkObject.GlobalObjectIdHash in its editor OnValidate using the asset's
        /// GlobalObjectId. A prefab saved from script never gets that callback, so a zero hash
        /// ships to standalone builds and player spawning fails there. Invoke it explicitly.
        /// </summary>
        internal static void RefreshNetworkObjectHash(GameObject prefabAsset)
        {
            NetworkObject networkObject = prefabAsset.GetComponent<NetworkObject>();
            MethodInfo onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            onValidate.Invoke(networkObject, null);
            EditorUtility.SetDirty(networkObject);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (networkObject.PrefabIdHash == 0)
            {
                Debug.LogError("[NetworkPlayerPrefabBuilder] NetworkObject prefab hash is still 0 for " + PrefabPath);
            }
        }

        private static Material CreateOrUpdateBodyMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BodyMaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[NetworkPlayerPrefabBuilder] URP/Lit shader not found.");
                shader = Shader.Find("Standard");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, BodyMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", new Color(0.9f, 0.62f, 0.25f));
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildFirstPersonRig(Transform parent)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(parent, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camGo.transform.localRotation = Quaternion.identity;

            Camera cam = camGo.AddComponent<Camera>();
            // Open-air home zone needs the skybox (day/night sky); the closed dungeon rooms cover it.
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f, 1f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.fieldOfView = 75f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            camData.antialiasing = AntialiasingMode.None;

            camGo.AddComponent<AudioListener>();

            var lampGo = new GameObject("PlayerLamp");
            lampGo.transform.SetParent(camGo.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 0.05f, -0.15f);
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(0.85f, 0.92f, 1f);
            lamp.intensity = 1.7f;
            lamp.range = 9f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;

            return camGo;
        }

        // Owner decision: the player character is the villager model (Character_Villager_Baked:
        // 1.80 m, feet pivot y=0, faces +Z, 4 renderers, 0 colliders). Station shopkeepers keep
        // using the warm-palette merchant model (Character_PlayerModel).
        private const string CharacterModelPath = "Assets/Art/Characters/Character_Villager_Baked.prefab";

        private static GameObject BuildBodyVisual(Transform parent, Material material)
        {
            // Art pass: third-person body uses the static character model (feet pivot y=0, faces +Z,
            // 1.80 m tall, no rig/limb pivots). It is visual-only for remote copies; the procedural
            // walk cycle gets null limbs and simply does nothing (PlayerBodyAnimator handles nulls).
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);
            if (modelPrefab != null)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, parent);
                model.name = "BodyVisual";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                foreach (Collider stray in model.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(stray);
                }

                PlayerBodyAnimator modelAnimator = model.AddComponent<PlayerBodyAnimator>();
                modelAnimator.Configure(null, null, null, null);
                return model;
            }

            Debug.LogWarning("[NetworkPlayerPrefabBuilder] Missing " + CharacterModelPath + "; falling back to primitive body.");
            var body = new GameObject("BodyVisual");
            body.transform.SetParent(parent, false);
            PlayerBodyAnimator animator = body.AddComponent<PlayerBodyAnimator>();

            AddPrimitive(PrimitiveType.Capsule, "Torso", body.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.6f, 0.5f, 0.6f), material);
            AddPrimitive(PrimitiveType.Sphere, "Head", body.transform, new Vector3(0f, 1.62f, 0f), new Vector3(0.32f, 0.32f, 0.32f), material);

            Transform hipL = CreatePivot("Hip_L", body.transform, new Vector3(-0.15f, 0.85f, 0f));
            AddPrimitive(PrimitiveType.Cube, "Leg_L", hipL, new Vector3(0f, -0.425f, 0f), new Vector3(0.18f, 0.85f, 0.18f), material);
            Transform hipR = CreatePivot("Hip_R", body.transform, new Vector3(0.15f, 0.85f, 0f));
            AddPrimitive(PrimitiveType.Cube, "Leg_R", hipR, new Vector3(0f, -0.425f, 0f), new Vector3(0.18f, 0.85f, 0.18f), material);

            Transform shoulderL = CreatePivot("Shoulder_L", body.transform, new Vector3(-0.38f, 1.42f, 0f));
            AddPrimitive(PrimitiveType.Cube, "Arm_L", shoulderL, new Vector3(0f, -0.325f, 0f), new Vector3(0.14f, 0.65f, 0.14f), material);
            Transform shoulderR = CreatePivot("Shoulder_R", body.transform, new Vector3(0.38f, 1.42f, 0f));
            AddPrimitive(PrimitiveType.Cube, "Arm_R", shoulderR, new Vector3(0f, -0.325f, 0f), new Vector3(0.14f, 0.65f, 0.14f), material);

            animator.Configure(hipL, hipR, shoulderL, shoulderR);
            return body;
        }

        private static Transform CreatePivot(string name, Transform parent, Vector3 localPosition)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPosition;
            return pivot.transform;
        }

        private static void AddPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
