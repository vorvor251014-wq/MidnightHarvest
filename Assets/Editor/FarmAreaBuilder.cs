using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds / rebuilds the farm in Coop_Test for the approved 11-field design (owner + Belon +
    /// Dr.animal layout):
    ///   Farm/Field_0/Plots/Plot_0..23  : FREE main field, 6 columns x 4 rows = 24 squares, centred
    ///                                    at (-14, 0, -36) west of the village road. Cell local =
    ///                                    ((col - 2.5) * 1.9, (row - 1.5) * 2.1); global index = row*6+col.
    ///   Farm/Field_1..Field_5/Plots/Plot_0..15  : 10 locked 4x4 fields at X = +64,
    ///                                    Z = -32, -16, 0, 16, 32 (Field_1..Field_5).
    ///   Farm/Field_6..Field_10/Plots/Plot_0..15 : at X = -64, same Z list (Field_6..Field_10).
    ///                                    Cell local = ((col - 1.5) * 1.9, (row - 1.5) * 2.1);
    ///                                    global index = 24 + (field - 1) * 16 + row*4 + col.
    /// Each square is a BoxCollider + FarmPlotView + Soil/Crop cubes; Dr.animal's
    /// FarmBoardArtBuilder.DisguiseFields() then adds the checker soil, one-mesh wooden frame per
    /// cell and the lightweight moss/sign LockOverlay for the 10 locked fields (Field_0 stays free).
    /// Fence: Fence_FarmEnclosure (old yard fence) is replaced by Dr.animal's
    /// Fence_Field0Enclosure.prefab placed at the Field_0 centre (-14, 0, -36).
    /// </summary>
    public static class FarmAreaBuilder
    {
        public const string MaterialsDir = "Assets/Materials/Farm";
        public const string FarmRootName = "Farm";
        public const string PlotsParentName = "Plots";
        public const string Field0EnclosurePrefabPath = "Assets/Art/Environment/Fence_Field0Enclosure.prefab";

        // Field_0 (free): 6 columns x 4 rows = 24 squares, centred at (-14, 0, -36).
        public const int Field0Columns = 6;
        public const int Field0Rows = 4;
        public const int PlotColumns = Field0Columns;
        public const int PlotRows = Field0Rows;
        public const int Field1SquareCount = Field0Columns * Field0Rows; // 24
        public static readonly Vector3 Field0Center = new Vector3(-14f, 0f, -36f);

        // Locked fields 1..10: 4x4 = 16 squares; 1..5 east (x=+64), 6..10 west (x=-64).
        public const int FieldColumns = 4;
        public const int FieldRows = 4;
        public const int FieldSquareCount = FieldColumns * FieldRows; // 16
        public const int TotalFieldCount = 11;
        public const int PlotCount = Field1SquareCount + (TotalFieldCount - 1) * FieldSquareCount; // 184
        public const float LockedFieldX = 64f;
        public const float LockedFieldFirstZ = -32f;
        public const float LockedFieldZStep = 16f;

        public const float PlotSize = 1.1f;
        public const float PlotPitchX = 1.9f;
        public const float PlotPitchZ = 2.1f;
        public const float SoilHeight = 0.2f;
        public const float CropWidth = 0.35f;

        private struct FarmMaterials
        {
            public Material soil;
            public Material soilWet;
            public Material seedling;
            public Material watered;
            public Material ripe;
            public Material fertilized;
        }

        /// <summary>World/local position of a Field_0 square (0..23) relative to the Field_0 centre.</summary>
        public static Vector3 Field0LocalPosition(int localSquare)
        {
            int col = localSquare % Field0Columns;
            int row = localSquare / Field0Columns;
            return new Vector3((col - (Field0Columns - 1) * 0.5f) * PlotPitchX, 0f, (row - (Field0Rows - 1) * 0.5f) * PlotPitchZ);
        }

        /// <summary>Centre of the 0-based field (0 = Field_0 at (-14,-36), 1..5 east x=+64, 6..10 west x=-64).</summary>
        public static Vector3 FieldCenter(int fieldIndex)
        {
            if (fieldIndex <= 0)
            {
                return Field0Center;
            }

            float x = fieldIndex <= 5 ? LockedFieldX : -LockedFieldX;
            int row = fieldIndex <= 5 ? fieldIndex - 1 : fieldIndex - 6;
            return new Vector3(x, 0f, LockedFieldFirstZ + row * LockedFieldZStep);
        }

        /// <summary>Local position inside the field root of one of its squares (row-major).</summary>
        public static Vector3 LocalSquarePosition(int fieldIndex, int localSquare)
        {
            if (fieldIndex <= 0)
            {
                return Field0LocalPosition(localSquare);
            }

            int col = localSquare % FieldColumns;
            int row = localSquare / FieldColumns;
            return new Vector3((col - (FieldColumns - 1) * 0.5f) * PlotPitchX, 0f, (row - (FieldRows - 1) * 0.5f) * PlotPitchZ);
        }

        /// <summary>World position of any square on the 184-square board (FarmRules global index).</summary>
        public static Vector3 SquarePosition(int squareIndex)
        {
            int field = FarmRules.FieldIndexForSquare(squareIndex);
            if (field < 0)
            {
                field = 0;
            }

            int local = squareIndex - FarmRules.FieldStartSquare(field);
            return FieldCenter(field) + LocalSquarePosition(field, local);
        }

        /// <summary>Legacy alias used by older editor helpers/preview: world position of a square.</summary>
        public static Vector3 PlotPosition(int squareIndex)
        {
            return SquarePosition(squareIndex);
        }

        [MenuItem("ChromaDemo/Farm/Build Approved 11-Field Layout (Active Scene)")]
        public static void BuildApprovedFieldsMenu()
        {
            string report = BuildApprovedFieldsInActiveScene();
            Debug.Log("[FarmAreaBuilder] " + report);
        }

        /// <summary>
        /// Rebuilds the whole farm in the active scene to the approved 11-field layout (never runs
        /// CoopTestSceneBuilder.Build()): replaces old Farm/Plots + Farm/Fields roots with
        /// Farm/Field_0..10/Plots/Plot_*, runs Dr.animal's DisguiseFields(), swaps the old yard
        /// fence for Fence_Field0Enclosure at Field_0, rewires FarmBootstrap.views (184) and saves.
        /// </summary>
        public static string BuildApprovedFieldsInActiveScene()
        {
            GameObject farm = GameObject.Find(FarmRootName);
            if (farm == null)
            {
                farm = new GameObject(FarmRootName);
            }

            // Drop every previous farm layout root (old Plots, old Fields, any Field_*).
            for (int i = farm.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = farm.transform.GetChild(i);
                if (child.name == "Plots" || child.name == "Fields" || child.name.StartsWith("Field_") || child.name.StartsWith("Fence_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            FarmMaterials mats = LoadMaterials();
            var views = new List<FarmPlotView>();
            int created = 0;
            for (int field = 0; field < TotalFieldCount; field++)
            {
                var fieldGo = new GameObject("Field_" + field);
                fieldGo.transform.SetParent(farm.transform, false);
                fieldGo.transform.localPosition = FieldCenter(field);
                var plotsGo = new GameObject(PlotsParentName);
                plotsGo.transform.SetParent(fieldGo.transform, false);
                plotsGo.transform.localPosition = Vector3.zero;

                int count = FarmRules.SquareCountForField(field);
                for (int local = 0; local < count; local++)
                {
                    int global = FarmRules.FieldStartSquare(field) + local;
                    Vector3 lp = LocalSquarePosition(field, local);
                    Transform plotT = CreatePlotObject(plotsGo.transform, "Plot_" + local, global, lp,
                        mats.soil, mats.soilWet, mats.watered, mats.ripe, mats.fertilized, mats.seedling);
                    views.Add(plotT.GetComponent<FarmPlotView>());
                    created++;
                }
            }

            // Dr.animal's lightweight art: checker soil, 1-mesh wooden frames and the locked-field
            // moss sheets + FieldLockSign under the anchor cell's LockOverlay (Field_0 free).
            int disguised = FarmBoardArtBuilder.DisguiseFields();

            // Fence: remove old yard fences, place Fence_Field0Enclosure at the Field_0 centre.
            foreach (string oldFenceName in new[] { "Fence_FarmEnclosure", "Fence_Field0Enclosure" })
            {
                GameObject old = GameObject.Find(oldFenceName);
                if (old != null)
                {
                    Object.DestroyImmediate(old);
                }
            }

            GameObject fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Field0EnclosurePrefabPath);
            string fenceReport = "fence=MISSING";
            if (fencePrefab != null)
            {
                GameObject fence = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, farm.transform);
                fence.name = "Fence_Field0Enclosure";
                fence.transform.localPosition = Field0Center;
                fence.transform.localRotation = Quaternion.identity;
                fenceReport = "fence=placed@" + Field0Center.ToString("F0");
            }

            // FarmBootstrap: all 184 views ordered by global square index; no cover views (art is
            // handled by FarmPlotView's LockOverlay toggle inside DisguiseFields).
            views.Sort((a, b) => a.PlotIndex.CompareTo(b.PlotIndex));
            int bootstraps = 0;
            foreach (FarmBootstrap bootstrap in Object.FindObjectsByType<FarmBootstrap>(FindObjectsSortMode.None))
            {
                var bootSo = new SerializedObject(bootstrap);
                SerializedProperty viewsProp = bootSo.FindProperty("views");
                viewsProp.arraySize = views.Count;
                for (int i = 0; i < views.Count; i++)
                {
                    viewsProp.GetArrayElementAtIndex(i).objectReferenceValue = views[i];
                }

                SerializedProperty coversProp = bootSo.FindProperty("fieldCovers");
                if (coversProp != null)
                {
                    coversProp.arraySize = 0;
                }

                bootSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bootstrap);
                bootstraps++;
            }

            Scene scene = farm.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "Approved 11-field layout: squares=" + created + " disguised=" + disguised + " " + fenceReport
                + " bootstraps=" + bootstraps + " saved=" + scene.path;
        }

        /// <summary>Full scene-rebuild entry (CoopTestSceneBuilder): builds the approved 11 fields.</summary>
        public static FarmPlotView[] BuildPlots()
        {
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();
            var views = new List<FarmPlotView>();
            FarmMaterials mats = LoadMaterials();
            var farmRoot = new GameObject(FarmRootName);
            for (int field = 0; field < TotalFieldCount; field++)
            {
                var fieldGo = new GameObject("Field_" + field);
                fieldGo.transform.SetParent(farmRoot.transform, false);
                fieldGo.transform.localPosition = FieldCenter(field);
                var plotsGo = new GameObject(PlotsParentName);
                plotsGo.transform.SetParent(fieldGo.transform, false);
                int count = FarmRules.SquareCountForField(field);
                for (int local = 0; local < count; local++)
                {
                    int global = FarmRules.FieldStartSquare(field) + local;
                    Transform plotT = CreatePlotObject(plotsGo.transform, "Plot_" + local, global, LocalSquarePosition(field, local),
                        mats.soil, mats.soilWet, mats.watered, mats.ripe, mats.fertilized, mats.seedling);
                    views.Add(plotT.GetComponent<FarmPlotView>());
                }
            }

            return views.ToArray();
        }

        private static Transform CreatePlotObject(Transform parent, string name, int index, Vector3 localPosition,
            Material soilMat, Material soilWet, Material watered, Material ripe, Material fertilized, Material seedling)
        {
            var plotGo = new GameObject(name);
            plotGo.transform.SetParent(parent, false);
            plotGo.transform.localPosition = localPosition;

            BoxCollider box = plotGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.12f, 0f);
            box.size = new Vector3(PlotSize, 0.24f, PlotSize);

            Renderer soil = CreateChildCube("Soil", plotGo.transform, new Vector3(0f, SoilHeight * 0.5f, 0f), new Vector3(PlotSize, SoilHeight, PlotSize), soilMat);
            Renderer crop = CreateChildCube("Crop", plotGo.transform, new Vector3(0f, SoilHeight + FarmPlotView.SeedlingHeight * 0.5f, 0f), new Vector3(CropWidth, FarmPlotView.SeedlingHeight, CropWidth), seedling);
            crop.enabled = false;

            FarmPlotView view = plotGo.AddComponent<FarmPlotView>();
            var viewSo = new SerializedObject(view);
            viewSo.FindProperty("plotIndex").intValue = index;
            viewSo.FindProperty("soilRenderer").objectReferenceValue = soil;
            viewSo.FindProperty("cropRenderer").objectReferenceValue = crop;
            viewSo.FindProperty("drySoilMaterial").objectReferenceValue = soilMat;
            viewSo.FindProperty("wetSoilMaterial").objectReferenceValue = soilWet;
            viewSo.FindProperty("seedlingMaterial").objectReferenceValue = seedling;
            viewSo.FindProperty("wateredMaterial").objectReferenceValue = watered;
            viewSo.FindProperty("ripeMaterial").objectReferenceValue = ripe;
            viewSo.FindProperty("fertilizedMaterial").objectReferenceValue = fertilized;
            viewSo.ApplyModifiedPropertiesWithoutUndo();
            return plotGo.transform;
        }

        private static FarmMaterials LoadMaterials()
        {
            FarmMaterials mats = default(FarmMaterials);
            mats.soil = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmSoil.mat");
            mats.soilWet = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmSoilWet.mat");
            mats.seedling = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmCropSeedling.mat");
            mats.watered = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmCropWatered.mat");
            mats.ripe = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmCropRipe.mat");
            mats.fertilized = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_FarmCropFertilized.mat");
            if (mats.soil == null || mats.soilWet == null || mats.seedling == null || mats.watered == null || mats.ripe == null || mats.fertilized == null)
            {
                return CreateMaterials();
            }

            return mats;
        }

        private static FarmMaterials CreateMaterials()
        {
            return new FarmMaterials
            {
                soil = CreateOrUpdateMaterial("M_FarmSoil", new Color(0.34f, 0.24f, 0.15f)),
                soilWet = CreateOrUpdateMaterial("M_FarmSoilWet", new Color(0.20f, 0.14f, 0.09f)),
                seedling = CreateOrUpdateMaterial("M_FarmCropSeedling", new Color(0.35f, 0.62f, 0.25f)),
                watered = CreateOrUpdateMaterial("M_FarmCropWatered", new Color(0.28f, 0.72f, 0.30f)),
                ripe = CreateOrUpdateMaterial("M_FarmCropRipe", new Color(0.85f, 0.68f, 0.18f)),
                fertilized = CreateOrUpdateMaterial("M_FarmCropFertilized", new Color(0.95f, 0.80f, 0.30f)),
            };
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[FarmAreaBuilder] URP/Lit shader not found.");
                shader = Shader.Find("Standard");
            }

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
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Renderer CreateChildCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
