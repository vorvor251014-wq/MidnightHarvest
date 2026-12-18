using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    // Dr.animal — warm palette for the Coop_Test home / farm zone and material re-skin of the
    // Phase 1 greybox room props. Creates NEW materials under Assets/Materials/Home/ so the original
    // Assets/Materials/Phase1/M_* materials (shared with Phase1_Test) stay untouched.
    //
    // ApplyToCoopRoom(environmentRoot) only swaps sharedMaterial on the EXISTING scene objects —
    // names, transforms and colliders are untouched, so gameplay/tests keep working:
    //   Environment/Structure/Floor                 -> M_HomeFloor
    //   Environment/Structure/Ceiling               -> M_HomeCeiling
    //   Environment/Structure/Wall_N|E|S|W          -> M_HomeWall
    //   Environment/Pillars/Pillar_*                -> M_HomePillar
    //   Environment/Props/Crate_A, Crate_B, Crate_Small_OnTop, Step_Low_1, Crate_South_1,
    //                     Crate_East_2, Crate_SW_Small             -> M_HomeCrateWood
    //   Environment/Props/Crate_A_Top, Crate_East_1                 -> M_HomeCrateAccent
    //   Environment/Props/Crate_Big, Step_Low_2, Crate_South_2,
    //                     Crate_SW_Tall                             -> M_HomeCrateMetal
    // Call it from CoopTestSceneBuilder right after Phase1TestSceneBuilder.BuildEnvironment(mats)
    // and BEFORE the props are disabled/added (order does not matter for the names above).
    public static class HomeZoneMaterialBuilder
    {
        public const string Dir = "Assets/Materials/Home";
        public const string FloorMat = Dir + "/M_HomeFloor.mat";
        public const string WallMat = Dir + "/M_HomeWall.mat";
        public const string CeilingMat = Dir + "/M_HomeCeiling.mat";
        public const string PillarMat = Dir + "/M_HomePillar.mat";
        public const string WoodMat = Dir + "/M_HomeCrateWood.mat";
        public const string AccentMat = Dir + "/M_HomeCrateAccent.mat";
        public const string MetalMat = Dir + "/M_HomeCrateMetal.mat";

        private static readonly Dictionary<string, string> PropMap = new Dictionary<string, string>
        {
            { "Crate_A", WoodMat }, { "Crate_B", WoodMat }, { "Crate_A_Top", AccentMat }, { "Crate_Big", MetalMat },
            { "Crate_Small_OnTop", WoodMat }, { "Step_Low_1", WoodMat }, { "Step_Low_2", MetalMat },
            { "Crate_South_1", WoodMat }, { "Crate_South_2", MetalMat }, { "Crate_East_1", AccentMat },
            { "Crate_East_2", WoodMat }, { "Crate_SW_Tall", MetalMat }, { "Crate_SW_Small", WoodMat },
        };

        [MenuItem("ChromaDemo/Art/Homestead/Rebuild Home Zone Materials")]
        public static void BuildMaterials()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            CreateOrUpdate("M_HomeFloor", new Color(0.205f, 0.175f, 0.155f), 0.12f, 0f);
            CreateOrUpdate("M_HomeWall", new Color(0.32f, 0.265f, 0.215f), 0.05f, 0f);
            CreateOrUpdate("M_HomeCeiling", new Color(0.155f, 0.132f, 0.115f), 0f, 0f);
            CreateOrUpdate("M_HomePillar", new Color(0.37f, 0.32f, 0.27f), 0.06f, 0f);
            CreateOrUpdate("M_HomeCrateWood", new Color(0.42f, 0.285f, 0.16f), 0.06f, 0f);
            CreateOrUpdate("M_HomeCrateAccent", new Color(0.47f, 0.20f, 0.145f), 0.05f, 0f);
            CreateOrUpdate("M_HomeCrateMetal", new Color(0.24f, 0.235f, 0.235f), 0.35f, 0.55f);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HomeZoneMaterialBuilder] Built home palette under " + Dir);
        }

        private static Material CreateOrUpdate(string name, Color baseColor, float smoothness, float metallic)
        {
            string path = Dir + "/" + name + ".mat";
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
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Swaps sharedMaterial on the existing Environment objects (by name) to the home palette.
        /// Returns the number of renderers updated. Safe to call repeatedly.
        /// </summary>
        public static int ApplyToCoopRoom(GameObject environmentRoot)
        {
            Transform env = environmentRoot != null ? environmentRoot.transform : null;
            if (env == null)
            {
                GameObject found = GameObject.Find("Environment");
                env = found != null ? found.transform : null;
            }

            if (env == null)
            {
                Debug.LogError("[HomeZoneMaterialBuilder] Environment root not found.");
                return 0;
            }

            Material floor = AssetDatabase.LoadAssetAtPath<Material>(FloorMat);
            Material wall = AssetDatabase.LoadAssetAtPath<Material>(WallMat);
            Material ceiling = AssetDatabase.LoadAssetAtPath<Material>(CeilingMat);
            Material pillar = AssetDatabase.LoadAssetAtPath<Material>(PillarMat);
            if (floor == null || wall == null || ceiling == null || pillar == null)
            {
                Debug.LogError("[HomeZoneMaterialBuilder] Home materials missing — run ChromaDemo/Art/Homestead/Rebuild Home Zone Materials first.");
                return 0;
            }

            int changed = 0;
            changed += SwapPath(env, "Structure/Floor", floor);
            changed += SwapPath(env, "Structure/Ceiling", ceiling);
            // Coop_Test (Phase1TestSceneBuilder.BuildEnvironment) names the walls Wall_North /
            // Wall_South / Wall_East / Wall_West. Swap those first, then keep the short aliases
            // (Wall_N/E/S/W) for any caller/scene that uses them (SwapPath is a no-op if absent).
            changed += SwapPath(env, "Structure/Wall_North", wall);
            changed += SwapPath(env, "Structure/Wall_South", wall);
            changed += SwapPath(env, "Structure/Wall_East", wall);
            changed += SwapPath(env, "Structure/Wall_West", wall);
            changed += SwapPath(env, "Structure/Wall_N", wall);
            changed += SwapPath(env, "Structure/Wall_E", wall);
            changed += SwapPath(env, "Structure/Wall_S", wall);
            changed += SwapPath(env, "Structure/Wall_W", wall);

            Transform pillars = env.Find("Pillars");
            if (pillars != null)
            {
                foreach (Transform p in pillars)
                {
                    changed += SwapRenderer(p.gameObject, pillar);
                }
            }

            Transform props = env.Find("Props");
            if (props != null)
            {
                foreach (KeyValuePair<string, string> kv in PropMap)
                {
                    Transform t = props.Find(kv.Key);
                    if (t == null) continue;
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(kv.Value);
                    if (mat == null) continue;
                    changed += SwapRenderer(t.gameObject, mat);
                }
            }

            Debug.Log("[HomeZoneMaterialBuilder] Applied home palette to " + changed + " renderers in " + env.name);
            return changed;
        }

        private static int SwapPath(Transform env, string path, Material mat)
        {
            Transform t = env.Find(path);
            if (t == null) return 0;
            return SwapRenderer(t.gameObject, mat);
        }

        private static int SwapRenderer(GameObject go, Material mat)
        {
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            if (r == null) return 0;
            if (r.sharedMaterial == mat) return 0;
            r.sharedMaterial = mat;
            EditorUtility.SetDirty(r);
            return 1;
        }
    }
}
