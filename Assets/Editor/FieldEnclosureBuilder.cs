using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Fence enclosure sized for the new free 4x6 farm field (Field_0, 24 cells = 6 columns x 4 rows,
    /// cell 1.1 m, pitch 1.9 x 2.1 -> field footprint 10.6 x 7.4 m). Built from the existing modular
    /// fence prefabs (Fence_Corner / Fence_Post / Fence_Rails / Fence_Rails_1m / Fence_Gate).
    ///
    ///   Assets/Art/Environment/Fence_Field0Enclosure.prefab  (origin = centre of Field_0)
    ///     inner fence rect (post centre line): X -6.5..+6.5, Z -5.0..+5.0  (13.0 x 10.0 m)
    ///     -> 1.1 m walkway inside the fence around the field frame (field outer x +-5.39, z +-3.79)
    ///     gate: Fence_Gate on the EAST side (x = +6.5, z = +-1.0 posts, 2.0 m opening), leaf swung
    ///           OPEN toward +X (away from the field), facing the village road / main path.
    ///   Place at world (-14, 0, -36) yaw 0 (Field_0 centre). Does not touch the plantable cells
    ///   (art only; names LockOverlay / CheckerArt on cells are untouched).
    /// Preview: none needed (prefix of existing fence modules).
    /// </summary>
    public static class FieldEnclosureBuilder
    {
        public const string PrefabPath = "Assets/Art/Environment/Fence_Field0Enclosure.prefab";
        public const float XWest = -6.5f, XEast = 6.5f, ZNorth = 5.0f, ZSouth = -5.0f;

        private static GameObject Inst(string path, Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogError("[FieldEnclosureBuilder] Missing module " + path); return null; }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            return go;
        }

        [MenuItem("ChromaDemo/Art/Fence/Rebuild Field0 Enclosure Prefab (4x6 field)")]
        public static void BuildAll()
        {
            Directory.CreateDirectory("Assets/Art/Environment");
            AssetDatabase.Refresh();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                var root = new GameObject("Fence_Field0Enclosure");
                Transform t = root.transform;
                float xW = XWest, xE = XEast, zN = ZNorth, zS = ZSouth;
                const string corner = "Assets/Art/Environment/Fence_Corner.prefab";
                const string post = "Assets/Art/Environment/Fence_Post.prefab";
                const string rails2 = "Assets/Art/Environment/Fence_Rails.prefab";
                const string rails1 = "Assets/Art/Environment/Fence_Rails_1m.prefab";
                const string gate = "Assets/Art/Environment/Fence_Gate.prefab";

                Transform corners = Group("Corners", t);
                Inst(corner, corners, "Corner_SW", new Vector3(xW, 0f, zS), new Vector3(0f, 0f, 0f));
                Inst(corner, corners, "Corner_SE", new Vector3(xE, 0f, zS), new Vector3(0f, 270f, 0f));
                Inst(corner, corners, "Corner_NE", new Vector3(xE, 0f, zN), new Vector3(0f, 180f, 0f));
                Inst(corner, corners, "Corner_NW", new Vector3(xW, 0f, zN), new Vector3(0f, 90f, 0f));

                Transform posts = Group("Posts", t);
                // North & south sides: interior posts x = -4.5, -2.5, -0.5, 1.5, 3.5, 5.5 (6 x 2 m + 1 m)
                float[] nsPostX = { -4.5f, -2.5f, -0.5f, 1.5f, 3.5f, 5.5f };
                foreach (float x in nsPostX)
                {
                    Inst(post, posts, "Post_North_" + Fmt(x), new Vector3(x, 0f, zN), Vector3.zero);
                    Inst(post, posts, "Post_South_" + Fmt(x), new Vector3(x, 0f, zS), Vector3.zero);
                }
                // West side: posts z = 3, 1, -1, -3 ; East side: posts z = 3, -3 (gate posts cover +-1)
                float[] wPostZ = { 3f, 1f, -1f, -3f };
                foreach (float z in wPostZ) Inst(post, posts, "Post_West_" + Fmt(z), new Vector3(xW, 0f, z), Vector3.zero);
                float[] ePostZ = { 3f, -3f };
                foreach (float z in ePostZ) Inst(post, posts, "Post_East_" + Fmt(z), new Vector3(xE, 0f, z), Vector3.zero);

                Transform rails = Group("Rails", t);
                float[] nsRailX = { -5.5f, -3.5f, -1.5f, 0.5f, 2.5f, 4.5f };
                foreach (float x in nsRailX)
                {
                    Inst(rails2, rails, "Rails_North_2m_" + Fmt(x), new Vector3(x, 0f, zN), Vector3.zero);
                    Inst(rails2, rails, "Rails_South_2m_" + Fmt(x), new Vector3(x, 0f, zS), Vector3.zero);
                }
                Inst(rails1, rails, "Rails_North_1m_6_0", new Vector3(6.0f, 0f, zN), Vector3.zero);
                Inst(rails1, rails, "Rails_South_1m_6_0", new Vector3(6.0f, 0f, zS), Vector3.zero);
                float[] wRailZ = { 4f, 2f, 0f, -2f, -4f };
                foreach (float z in wRailZ) Inst(rails2, rails, "Rails_West_2m_" + Fmt(z), new Vector3(xW, 0f, z), new Vector3(0f, 90f, 0f));
                float[] eRailZ = { 4f, 2f, -2f, -4f };
                foreach (float z in eRailZ) Inst(rails2, rails, "Rails_East_2m_" + Fmt(z), new Vector3(xE, 0f, z), new Vector3(0f, 90f, 0f));

                Transform gateGrp = Group("Gate", t);
                // East gate: opening z -1..+1 (posts +-1.0), leaf swings open toward +X (outside).
                Inst(gate, gateGrp, "Gate_East", new Vector3(xE, 0f, 0f), new Vector3(0f, 90f, 0f));

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
                Object.DestroyImmediate(root);
                if (!ok) Debug.LogError("[FieldEnclosureBuilder] Failed to save " + PrefabPath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FieldEnclosureBuilder] Built " + PrefabPath);
        }

        private static string Fmt(float v)
        {
            string s = v.ToString("F1").Replace('.', '_').Replace("-", "m");
            return s;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
