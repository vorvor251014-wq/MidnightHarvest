using System;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Art pass for the four Midnight Harvest dungeon monsters (replaces the greybox primitives):
    ///   Monster_ManaSlime   - glossy blue mana slime, puddle, glowing mana drops, big eyes
    ///   Monster_StormBird   - storm-indigo bird with gold accent feathers, spread wings, tail fan, talons
    ///   Monster_WaterCrab   - thick teal shell, eye stalks, two raised pincers, six legs, bubbles
    ///   Monster_RoyalWarden - 3 m cursed royal warden: dark armour, gold trim, red eyes, crown, cape, royal halberd
    /// plus a nicer MonsterPartPickup (amber monster-core shard + 4 optional style groups).
    ///
    /// The builder edits the EXISTING prefabs in place (LoadPrefabContents -> replace visual children only
    /// -> SaveAsPrefabAsset) so NetworkObject / NetworkTransform / MonsterAgent stay untouched, then calls
    /// NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash so the NetworkObject hash never ends up 0.
    /// Every monster keeps a direct child named "Body", has no Collider anywhere and faces +Z with the root
    /// at y = 0. It never touches Assets/Scripts/Combat/*. Idempotent.
    ///
    /// Do NOT run "ChromaDemo/Combat/Rebuild Monster Prefabs" (MonsterPrefabBuilder) after this - that
    /// builder recreates the greybox primitives.
    /// </summary>
    public static class MonsterArtBuilder
    {
        public const string MonstersDir = MonsterPrefabBuilder.MonstersDir;
        public const string PartPickupPath = MonsterPrefabBuilder.PartPickupPath;
        public const string ArtDir = "Assets/Art/Monsters";
        public const string MeshDir = ArtDir + "/Meshes";
        public const string MatsDir = "Assets/Materials/Monsters/Art";
        public const string PreviewScenePath = "Assets/Scenes/Art/Monsters_Preview.unity";

        private const string ConePath = MeshDir + "/Mon_MonArt_Cone.asset";
        private const string ShardPath = MeshDir + "/Mon_MonArt_Shard.asset";
        private const string FeatherPath = MeshDir + "/Mon_MonArt_Feather.asset";

        private class MMats
        {
            public Material eyeWhite, pupil, glint;
            public Material slimeBody, slimeLight, slimeBase, slimeBrow, manaDrop, gloss;
            public Material stormBody, stormDark, stormMid, stormAccent, stormBeak, stormTalon, stormEye, stormChest;
            public Material crabShell, crabShellLight, crabBelly, crabLeg, crabClaw, crabClawTip, crabEye, waterGlow;
            public Material armor, armorLight, gold, steel, cape, navy, bossEye, gem, shaft, ember;
            public Material partGold, partGoldLight, partBase;
        }

        private static MMats _m;
        private static Mesh _cone, _shard, _feather;

        // ------------------------------------------------------------------ meshes

        // Flat-shaded triangles; every triangle is added with both windings so faces are visible from
        // any side regardless of the viewer's side (feathers/blades are meant to be double sided).
        private static void AddTri(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c)
        {
            v.Add(a); v.Add(b); v.Add(c);
            v.Add(a); v.Add(c); v.Add(b);
        }

        private static Mesh SaveFlatMesh(string path, string name, List<Vector3> tris)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(tris);
            int[] idx = new int[tris.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // 6-sided cone: base ring at y=0 radius 0.5, apex (0,1,0).
        private static void BuildCone(string path)
        {
            var t = new List<Vector3>();
            const int seg = 6; const float r = 0.5f;
            Vector3 apex = new Vector3(0f, 1f, 0f), center = Vector3.zero;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                AddTri(t, apex, p0, p1);
                AddTri(t, center, p1, p0);
            }
            SaveFlatMesh(path, "MonArt_Cone", t);
        }

        // 6-sided crystal shard (bipyramid): lower apex (0,0,0), widest ring at y=0.42 radius 0.5, upper apex (0,1,0).
        private static void BuildShard(string path)
        {
            var t = new List<Vector3>();
            const int seg = 6; const float r = 0.5f; const float mid = 0.42f;
            Vector3 top = new Vector3(0f, 1f, 0f), bottom = Vector3.zero;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, mid, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, mid, Mathf.Sin(a1) * r);
                AddTri(t, top, p0, p1);
                AddTri(t, bottom, p1, p0);
            }
            SaveFlatMesh(path, "MonArt_Shard", t);
        }

        // Flat feather blade in the XY plane: quill at (0,0), tip at (0,1); width +-0.17, thickness +-0.035.
        private static void BuildFeather(string path)
        {
            var t = new List<Vector3>();
            Vector2[] o =
            {
                new Vector2(0f, 0f), new Vector2(0.17f, 0.30f), new Vector2(0.13f, 0.72f),
                new Vector2(0f, 1f), new Vector2(-0.13f, 0.72f), new Vector2(-0.17f, 0.30f),
            };
            const float th = 0.035f;
            Vector3 cf = new Vector3(0f, 0.5f, th), cb = new Vector3(0f, 0.5f, -th);
            int n = o.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 fi = new Vector3(o[i].x, o[i].y, th), fj = new Vector3(o[j].x, o[j].y, th);
                Vector3 bi = new Vector3(o[i].x, o[i].y, -th), bj = new Vector3(o[j].x, o[j].y, -th);
                AddTri(t, cf, fi, fj);
                AddTri(t, cb, bj, bi);
                AddTri(t, fi, bi, bj);
                AddTri(t, fi, bj, fj);
            }
            SaveFlatMesh(path, "MonArt_Feather", t);
        }

        private static void EnsureMeshes()
        {
            Directory.CreateDirectory(MeshDir);
            AssetDatabase.Refresh();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(ConePath) == null) BuildCone(ConePath);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(ShardPath) == null) BuildShard(ShardPath);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(FeatherPath) == null) BuildFeather(FeatherPath);
            _cone = AssetDatabase.LoadAssetAtPath<Mesh>(ConePath);
            _shard = AssetDatabase.LoadAssetAtPath<Mesh>(ShardPath);
            _feather = AssetDatabase.LoadAssetAtPath<Mesh>(FeatherPath);
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null)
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
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static MMats EnsureMaterials()
        {
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();
            _m = new MMats
            {
                // shared eyes
                eyeWhite = Mat("M_MonArt_EyeWhite", new Color(0.96f, 0.94f, 0.88f), 0.45f),
                pupil = Mat("M_MonArt_Pupil", new Color(0.05f, 0.042f, 0.06f), 0.60f),
                glint = Mat("M_MonArt_Glint", new Color(1f, 1f, 1f), 0.8f, 0f, new Color(1.1f, 1.1f, 1.1f)),

                // ManaSlime
                slimeBody = Mat("M_MonArt_SlimeBody", new Color(0.16f, 0.52f, 0.92f), 0.82f, 0f, new Color(0.03f, 0.17f, 0.36f)),
                slimeLight = Mat("M_MonArt_SlimeLight", new Color(0.45f, 0.80f, 1.0f), 0.85f, 0f, new Color(0.07f, 0.24f, 0.44f)),
                slimeBase = Mat("M_MonArt_SlimeBase", new Color(0.10f, 0.35f, 0.70f), 0.72f, 0f, new Color(0.02f, 0.08f, 0.17f)),
                slimeBrow = Mat("M_MonArt_SlimeBrow", new Color(0.065f, 0.25f, 0.56f), 0.70f),
                manaDrop = Mat("M_MonArt_ManaDrop", new Color(0.50f, 0.88f, 1.0f), 0.88f, 0f, new Color(0.12f, 0.55f, 0.95f)),
                gloss = Mat("M_MonArt_Gloss", new Color(0.90f, 0.98f, 1.0f), 0.90f, 0f, new Color(0.20f, 0.42f, 0.60f)),

                // StormBird
                stormBody = Mat("M_MonArt_StormBody", new Color(0.17f, 0.21f, 0.34f), 0.25f),
                stormDark = Mat("M_MonArt_StormDark", new Color(0.11f, 0.14f, 0.24f), 0.22f),
                stormMid = Mat("M_MonArt_StormMid", new Color(0.28f, 0.34f, 0.50f), 0.25f),
                stormAccent = Mat("M_MonArt_StormAccent", new Color(0.93f, 0.72f, 0.20f), 0.35f, 0f, new Color(0.16f, 0.10f, 0.02f)),
                stormBeak = Mat("M_MonArt_StormBeak", new Color(1.0f, 0.72f, 0.20f), 0.40f),
                stormTalon = Mat("M_MonArt_StormTalon", new Color(0.86f, 0.66f, 0.24f), 0.35f),
                stormEye = Mat("M_MonArt_StormEye", new Color(1.0f, 0.85f, 0.32f), 0.60f, 0f, new Color(2.4f, 1.75f, 0.50f)),
                stormChest = Mat("M_MonArt_StormChest", new Color(0.78f, 0.60f, 0.26f), 0.25f),

                // WaterCrab
                crabShell = Mat("M_MonArt_CrabShell", new Color(0.15f, 0.36f, 0.42f), 0.48f),
                crabShellLight = Mat("M_MonArt_CrabShellLight", new Color(0.29f, 0.56f, 0.57f), 0.50f),
                crabBelly = Mat("M_MonArt_CrabBelly", new Color(0.78f, 0.70f, 0.52f), 0.20f),
                crabLeg = Mat("M_MonArt_CrabLeg", new Color(0.11f, 0.26f, 0.31f), 0.42f),
                crabClaw = Mat("M_MonArt_CrabClaw", new Color(0.72f, 0.36f, 0.20f), 0.38f),
                crabClawTip = Mat("M_MonArt_CrabClawTip", new Color(0.93f, 0.84f, 0.64f), 0.35f),
                crabEye = Mat("M_MonArt_CrabEye", new Color(1.0f, 0.90f, 0.55f), 0.60f, 0f, new Color(1.1f, 0.90f, 0.32f)),
                waterGlow = Mat("M_MonArt_WaterGlow", new Color(0.45f, 0.85f, 0.98f), 0.90f, 0f, new Color(0.15f, 0.55f, 0.85f)),

                // RoyalWarden
                armor = Mat("M_MonArt_BossArmor", new Color(0.15f, 0.15f, 0.21f), 0.38f, 0.45f),
                armorLight = Mat("M_MonArt_BossArmorLight", new Color(0.27f, 0.28f, 0.37f), 0.42f, 0.45f),
                gold = Mat("M_MonArt_BossGold", new Color(0.86f, 0.66f, 0.26f), 0.50f, 0.60f),
                steel = Mat("M_MonArt_BossSteel", new Color(0.60f, 0.63f, 0.70f), 0.62f, 0.75f),
                cape = Mat("M_MonArt_BossCape", new Color(0.38f, 0.09f, 0.12f), 0.08f),
                navy = Mat("M_MonArt_BossNavy", new Color(0.09f, 0.11f, 0.22f), 0.10f),
                bossEye = Mat("M_MonArt_BossEye", new Color(1.0f, 0.16f, 0.08f), 0.50f, 0f, new Color(1.9f, 0.14f, 0.07f)),
                gem = Mat("M_MonArt_BossGem", new Color(0.82f, 0.08f, 0.08f), 0.72f, 0f, new Color(1.3f, 0.08f, 0.05f)),
                shaft = Mat("M_MonArt_BossShaft", new Color(0.20f, 0.15f, 0.12f), 0.20f),
                ember = Mat("M_MonArt_BossEmber", new Color(1.0f, 0.35f, 0.12f), 0.20f, 0f, new Color(1.3f, 0.26f, 0.08f)),

                // pickup
                partGold = Mat("M_MonArt_PartGold", new Color(0.93f, 0.72f, 0.26f), 0.50f, 0.35f, new Color(0.55f, 0.36f, 0.08f)),
                partGoldLight = Mat("M_MonArt_PartGoldLight", new Color(1.0f, 0.84f, 0.42f), 0.55f, 0.30f, new Color(0.80f, 0.55f, 0.15f)),
                partBase = Mat("M_MonArt_PartBase", new Color(0.14f, 0.16f, 0.22f), 0.50f, 0.50f),
            };
            return _m;
        }

        // ------------------------------------------------------------------ part helpers

        private static Vector3 Mir(Vector3 v, int s) { return new Vector3(v.x * s, v.y, v.z); }

        private static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                if (!shadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static GameObject MeshPart(Mesh mesh, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => Prim(PrimitiveType.Cube, p, n, pos, size, mat, euler, sh);
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => Prim(PrimitiveType.Sphere, p, n, pos, size, mat, euler, sh);
        private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => Prim(PrimitiveType.Cylinder, p, n, pos, size, mat, euler, sh);
        private static GameObject Cone(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => MeshPart(_cone, p, n, pos, size, mat, euler, sh);
        private static GameObject Shard(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => MeshPart(_shard, p, n, pos, size, mat, euler, sh);
        private static GameObject Feather(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => MeshPart(_feather, p, n, pos, size, mat, euler, sh);

        // ------------------------------------------------------------------ ManaSlime (~0.98 m tall)

        private static void BuildSlime(Transform root, MMats m)
        {
            // main gel body
            Sph(root, "Body", new Vector3(0f, 0.40f, 0f), new Vector3(1.00f, 0.82f, 0.98f), m.slimeBody);

            // melted puddle base
            Transform puddle = Group(root, "Puddle");
            Sph(puddle, "Puddle_Main", new Vector3(0f, 0.115f, 0f), new Vector3(1.16f, 0.23f, 1.14f), m.slimeBase);
            Sph(puddle, "Puddle_Lobe_L", new Vector3(-0.46f, 0.09f, 0.16f), new Vector3(0.38f, 0.18f, 0.42f), m.slimeBase);
            Sph(puddle, "Puddle_Lobe_R", new Vector3(0.45f, 0.085f, -0.10f), new Vector3(0.40f, 0.17f, 0.44f), m.slimeBase);
            Sph(puddle, "Puddle_Lobe_Front", new Vector3(0.06f, 0.08f, 0.46f), new Vector3(0.46f, 0.16f, 0.34f), m.slimeBase);

            // top crest + floating mana drops
            Transform drops = Group(root, "Drops");
            Shard(drops, "Drop_Crest", new Vector3(0.02f, 0.72f, -0.02f), new Vector3(0.26f, 0.26f, 0.26f), m.manaDrop);
            Shard(drops, "Drop_Float_A", new Vector3(0.58f, 0.44f, 0.18f), new Vector3(0.13f, 0.15f, 0.13f), m.manaDrop);
            Shard(drops, "Drop_Float_B", new Vector3(-0.55f, 0.62f, -0.06f), new Vector3(0.10f, 0.12f, 0.10f), m.manaDrop);
            Shard(drops, "Drop_Float_C", new Vector3(0.30f, 0.86f, -0.26f), new Vector3(0.09f, 0.10f, 0.09f), m.manaDrop);

            // glossy highlight
            Sph(root, "Gloss", new Vector3(-0.24f, 0.66f, 0.24f), new Vector3(0.16f, 0.08f, 0.12f), m.gloss, new Vector3(10f, -15f, 25f), false);

            // face
            Transform eyes = Group(root, "Eyes");
            Sph(eyes, "Eye_L", new Vector3(-0.185f, 0.46f, 0.40f), new Vector3(0.24f, 0.27f, 0.15f), m.eyeWhite);
            Sph(eyes, "Eye_R", new Vector3(0.185f, 0.46f, 0.40f), new Vector3(0.24f, 0.27f, 0.15f), m.eyeWhite);
            Sph(eyes, "Pupil_L", new Vector3(-0.175f, 0.445f, 0.468f), new Vector3(0.105f, 0.115f, 0.06f), m.pupil, default, false);
            Sph(eyes, "Pupil_R", new Vector3(0.175f, 0.445f, 0.468f), new Vector3(0.105f, 0.115f, 0.06f), m.pupil, default, false);
            Sph(eyes, "Glint_L", new Vector3(-0.205f, 0.478f, 0.49f), new Vector3(0.04f, 0.04f, 0.03f), m.glint, default, false);
            Sph(eyes, "Glint_R", new Vector3(0.145f, 0.478f, 0.49f), new Vector3(0.04f, 0.04f, 0.03f), m.glint, default, false);
            Sph(eyes, "Brow_L", new Vector3(-0.19f, 0.60f, 0.40f), new Vector3(0.28f, 0.085f, 0.12f), m.slimeBrow, new Vector3(0f, 0f, -18f));
            Sph(eyes, "Brow_R", new Vector3(0.19f, 0.60f, 0.40f), new Vector3(0.28f, 0.085f, 0.12f), m.slimeBrow, new Vector3(0f, 0f, 18f));
            Sph(root, "Mouth", new Vector3(0f, 0.30f, 0.462f), new Vector3(0.20f, 0.06f, 0.07f), m.slimeBrow, default, false);
        }

        // ------------------------------------------------------------------ StormBird (~1.83 m tall, wingspan ~2.5 m)

        private static void BuildBird(Transform root, MMats m)
        {
            Sph(root, "Body", new Vector3(0f, 0.98f, 0f), new Vector3(0.64f, 0.72f, 0.84f), m.stormBody);
            Sph(root, "Chest", new Vector3(0f, 0.94f, 0.26f), new Vector3(0.46f, 0.54f, 0.40f), m.stormChest);
            Sph(root, "Head", new Vector3(0f, 1.42f, 0.22f), new Vector3(0.44f, 0.42f, 0.44f), m.stormBody);

            // crest feathers
            Transform crest = Group(root, "Crest");
            Feather(crest, "Crest_Center", new Vector3(0f, 1.58f, 0.12f), new Vector3(0.46f, 0.30f, 0.46f), m.stormAccent, new Vector3(-32f, 0f, 0f));
            Feather(crest, "Crest_L", new Vector3(-0.11f, 1.57f, 0.14f), new Vector3(0.36f, 0.24f, 0.36f), m.stormMid, new Vector3(-28f, 0f, 14f));
            Feather(crest, "Crest_R", new Vector3(0.11f, 1.57f, 0.14f), new Vector3(0.36f, 0.24f, 0.36f), m.stormMid, new Vector3(-28f, 0f, -14f));

            // beak
            Transform beak = Group(root, "Beak");
            Cone(beak, "Beak_Upper", new Vector3(0f, 1.42f, 0.40f), new Vector3(0.24f, 0.36f, 0.18f), m.stormBeak, new Vector3(90f, 0f, 0f));
            Cone(beak, "Beak_Lower", new Vector3(0f, 1.365f, 0.40f), new Vector3(0.18f, 0.26f, 0.11f), m.stormBeak, new Vector3(100f, 0f, 0f));

            // eyes + brows
            Transform eyes = Group(root, "Eyes");
            Sph(eyes, "Eye_L", new Vector3(-0.14f, 1.47f, 0.37f), new Vector3(0.11f, 0.10f, 0.08f), m.stormEye, default, false);
            Sph(eyes, "Eye_R", new Vector3(0.14f, 1.47f, 0.37f), new Vector3(0.11f, 0.10f, 0.08f), m.stormEye, default, false);
            Sph(eyes, "Pupil_L", new Vector3(-0.14f, 1.468f, 0.405f), new Vector3(0.035f, 0.075f, 0.03f), m.pupil, default, false);
            Sph(eyes, "Pupil_R", new Vector3(0.14f, 1.468f, 0.405f), new Vector3(0.035f, 0.075f, 0.03f), m.pupil, default, false);
            Sph(eyes, "Brow_L", new Vector3(-0.14f, 1.535f, 0.355f), new Vector3(0.17f, 0.055f, 0.09f), m.stormDark, new Vector3(0f, 0f, -18f));
            Sph(eyes, "Brow_R", new Vector3(0.14f, 1.535f, 0.355f), new Vector3(0.17f, 0.055f, 0.09f), m.stormDark, new Vector3(0f, 0f, 18f));

            // wings (s = -1 left, +1 right)
            Transform wings = Group(root, "Wings");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Transform wing = Group(wings, "Wing_" + side);
                Sph(wing, "Wing_" + side + "_Arm", new Vector3(s * 0.44f, 1.24f, -0.02f), new Vector3(0.50f, 0.14f, 0.16f), m.stormDark, new Vector3(0f, 0f, s * 22f));

                Feather(wing, "Wing_" + side + "_Feather_0", new Vector3(s * 0.40f, 1.28f, -0.03f), new Vector3(0.34f, 0.38f, 0.34f), m.stormAccent, new Vector3(0f, s * 14f, -s * 38f));
                Feather(wing, "Wing_" + side + "_Feather_1", new Vector3(s * 0.50f, 1.32f, -0.04f), new Vector3(0.36f, 0.46f, 0.36f), m.stormDark, new Vector3(0f, s * 14f, -s * 58f));
                Feather(wing, "Wing_" + side + "_Feather_2", new Vector3(s * 0.60f, 1.34f, -0.04f), new Vector3(0.38f, 0.54f, 0.38f), m.stormMid, new Vector3(0f, s * 14f, -s * 78f));
                Feather(wing, "Wing_" + side + "_Feather_3", new Vector3(s * 0.66f, 1.32f, -0.04f), new Vector3(0.36f, 0.54f, 0.36f), m.stormDark, new Vector3(0f, s * 14f, -s * 98f));
                Feather(wing, "Wing_" + side + "_Feather_4", new Vector3(s * 0.62f, 1.24f, -0.03f), new Vector3(0.32f, 0.44f, 0.32f), m.stormMid, new Vector3(0f, s * 14f, -s * 118f));

                Feather(wing, "Wing_" + side + "_Covert_0", new Vector3(s * 0.34f, 1.32f, -0.01f), new Vector3(0.28f, 0.28f, 0.28f), m.stormMid, new Vector3(0f, s * 10f, -s * 44f));
                Feather(wing, "Wing_" + side + "_Covert_1", new Vector3(s * 0.46f, 1.35f, -0.01f), new Vector3(0.30f, 0.32f, 0.30f), m.stormMid, new Vector3(0f, s * 10f, -s * 66f));
                Feather(wing, "Wing_" + side + "_Covert_2", new Vector3(s * 0.56f, 1.35f, -0.01f), new Vector3(0.28f, 0.32f, 0.28f), m.stormAccent, new Vector3(0f, s * 10f, -s * 88f));
            }

            // tail fan
            Transform tail = Group(root, "Tail");
            Feather(tail, "Tail_0", new Vector3(0f, 0.90f, -0.33f), new Vector3(0.48f, 0.64f, 0.48f), m.stormAccent, new Vector3(-124f, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Feather(tail, "Tail_" + side + "1", new Vector3(s * 0.07f, 0.91f, -0.33f), new Vector3(0.44f, 0.58f, 0.44f), m.stormMid, new Vector3(-122f, -s * 16f, 0f));
                Feather(tail, "Tail_" + side + "2", new Vector3(s * 0.12f, 0.92f, -0.32f), new Vector3(0.40f, 0.50f, 0.40f), m.stormDark, new Vector3(-118f, -s * 30f, 0f));
            }

            // legs + talons
            Transform claws = Group(root, "Claws");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Transform leg = Group(claws, "Leg_" + side);
                Sph(leg, "Thigh", new Vector3(s * 0.18f, 0.66f, 0.06f), new Vector3(0.20f, 0.34f, 0.24f), m.stormMid);
                Prim(PrimitiveType.Capsule, leg, "Shin", new Vector3(s * 0.18f, 0.30f, 0.10f), new Vector3(0.10f, 0.18f, 0.10f), m.stormTalon);
                Sph(leg, "Foot", new Vector3(s * 0.18f, 0.08f, 0.12f), new Vector3(0.20f, 0.10f, 0.28f), m.stormTalon);
                Cone(leg, "Toe_Mid", new Vector3(s * 0.18f, 0.09f, 0.22f), new Vector3(0.085f, 0.22f, 0.075f), m.stormBeak, new Vector3(96f, 0f, 0f));
                Cone(leg, "Toe_Outer", new Vector3(s * 0.235f, 0.09f, 0.19f), new Vector3(0.075f, 0.19f, 0.07f), m.stormBeak, new Vector3(96f, s * 22f, 0f));
                Cone(leg, "Toe_Inner", new Vector3(s * 0.125f, 0.09f, 0.19f), new Vector3(0.075f, 0.19f, 0.07f), m.stormBeak, new Vector3(96f, -s * 20f, 0f));
                Cone(leg, "Toe_Back", new Vector3(s * 0.18f, 0.085f, 0.02f), new Vector3(0.07f, 0.14f, 0.065f), m.stormBeak, new Vector3(96f, 180f, 0f));
            }
        }

        // ------------------------------------------------------------------ WaterCrab (~1.09 m tall, ~1.62 m wide)

        private static void BuildCrab(Transform root, MMats m)
        {
            Sph(root, "Body", new Vector3(0f, 0.55f, 0f), new Vector3(1.02f, 0.50f, 0.80f), m.crabShell);
            Sph(root, "Shell_Plate", new Vector3(0f, 0.70f, 0.02f), new Vector3(0.74f, 0.30f, 0.58f), m.crabShellLight);
            Sph(root, "Belly", new Vector3(0f, 0.42f, 0.06f), new Vector3(0.84f, 0.30f, 0.66f), m.crabBelly);

            Transform spikes = Group(root, "ShellSpikes");
            Cone(spikes, "Spike_C", new Vector3(0f, 0.82f, -0.10f), new Vector3(0.16f, 0.20f, 0.16f), m.crabShellLight, new Vector3(-20f, 0f, 0f));
            Cone(spikes, "Spike_L", new Vector3(-0.26f, 0.78f, -0.06f), new Vector3(0.15f, 0.18f, 0.15f), m.crabShellLight, new Vector3(-22f, 0f, 24f));
            Cone(spikes, "Spike_R", new Vector3(0.26f, 0.78f, -0.06f), new Vector3(0.15f, 0.18f, 0.15f), m.crabShellLight, new Vector3(-22f, 0f, -24f));
            Cone(spikes, "Spike_Back", new Vector3(0f, 0.74f, -0.30f), new Vector3(0.16f, 0.20f, 0.16f), m.crabShellLight, new Vector3(-50f, 0f, 0f));

            // eye stalks
            Transform eyes = Group(root, "Eyes");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Cyl(eyes, "Stalk_" + side, new Vector3(s * 0.20f, 0.86f, 0.20f), new Vector3(0.085f, 0.10f, 0.085f), m.crabShell, new Vector3(12f, 0f, 0f));
                Sph(eyes, "Eye_" + side, new Vector3(s * 0.20f, 1.00f, 0.235f), new Vector3(0.17f, 0.17f, 0.17f), m.crabEye, default, false);
                Sph(eyes, "Pupil_" + side, new Vector3(s * 0.20f, 1.00f, 0.305f), new Vector3(0.075f, 0.085f, 0.05f), m.pupil, default, false);
            }

            // claws
            Transform claws = Group(root, "Claws");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Transform claw = Group(claws, "Claw_" + side);
                Sph(claw, "Arm_Upper", new Vector3(s * 0.50f, 0.54f, 0.20f), new Vector3(0.30f, 0.26f, 0.30f), m.crabLeg);
                Sph(claw, "Claw_Palm", new Vector3(s * 0.62f, 0.70f, 0.42f), new Vector3(0.34f, 0.30f, 0.36f), m.crabClaw);
                Sph(claw, "Claw_Ridge", new Vector3(s * 0.62f, 0.83f, 0.40f), new Vector3(0.24f, 0.10f, 0.26f), m.crabShellLight);
                Cone(claw, "Claw_Finger_Lower", new Vector3(s * 0.60f, 0.62f, 0.56f), new Vector3(0.16f, 0.36f, 0.14f), m.crabClaw, new Vector3(76f, -s * 12f, 0f));
                Cone(claw, "Claw_Finger_Upper", new Vector3(s * 0.66f, 0.84f, 0.54f), new Vector3(0.15f, 0.34f, 0.13f), m.crabClawTip, new Vector3(100f, -s * 10f, 0f));
            }

            // six walking legs
            Transform legs = Group(root, "Legs");
            float[] legZ = { 0.16f, -0.04f, -0.22f };
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                for (int k = 0; k < legZ.Length; k++)
                {
                    float z = legZ[k];
                    Transform leg = Group(legs, "Leg_" + side + "_" + k);
                    Sph(leg, "Femur", new Vector3(s * 0.56f, 0.52f, z * 0.95f), new Vector3(0.36f, 0.10f, 0.12f), m.crabLeg, new Vector3(0f, 0f, s * 24f));
                    Sph(leg, "Knee", new Vector3(s * 0.69f, 0.56f, z), new Vector3(0.13f, 0.11f, 0.13f), m.crabShell);
                    Cone(leg, "Leg_Lower", new Vector3(s * 0.68f, 0.50f, z), new Vector3(0.10f, 0.50f, 0.09f), m.crabLeg, new Vector3(180f, 0f, -s * 14f));
                }
            }

            // bubbles
            Transform bubbles = Group(root, "Bubbles");
            Sph(bubbles, "Bubble_A", new Vector3(0.34f, 0.92f, 0.30f), new Vector3(0.08f, 0.08f, 0.08f), m.waterGlow, default, false);
            Sph(bubbles, "Bubble_B", new Vector3(-0.40f, 0.90f, 0.16f), new Vector3(0.06f, 0.06f, 0.06f), m.waterGlow, default, false);
            Sph(bubbles, "Bubble_C", new Vector3(-0.28f, 0.86f, 0.32f), new Vector3(0.05f, 0.05f, 0.05f), m.waterGlow, default, false);
        }

        // ------------------------------------------------------------------ RoyalWarden (~3.0 m tall boss)

        private static void BuildWarden(Transform root, MMats m)
        {
            // torso (direct child "Body" is an unscaled group so the armour plates keep their own scale)
            Transform bt = Group(root, "Body");
            Sph(bt, "Torso", new Vector3(0f, 1.94f, 0.04f), new Vector3(1.02f, 0.82f, 0.68f), m.armor);
            Box(bt, "Cuirass", new Vector3(0f, 1.98f, 0.12f), new Vector3(0.94f, 0.62f, 0.54f), m.armorLight);
            Box(bt, "Chest_Trim", new Vector3(0f, 2.20f, 0.34f), new Vector3(0.86f, 0.09f, 0.10f), m.gold);
            Box(bt, "Chest_Emblem", new Vector3(0f, 1.99f, 0.39f), new Vector3(0.24f, 0.24f, 0.07f), m.gold, new Vector3(0f, 0f, 45f));
            Sph(bt, "Chest_Gem", new Vector3(0f, 1.99f, 0.43f), new Vector3(0.10f, 0.10f, 0.05f), m.gem, default, false);
            Box(bt, "Waist", new Vector3(0f, 1.62f, 0.02f), new Vector3(0.80f, 0.22f, 0.56f), m.armor);
            Box(bt, "Ab_Plate", new Vector3(0f, 1.73f, 0.29f), new Vector3(0.62f, 0.16f, 0.12f), m.armorLight);

            // legs
            Transform legs = Group(root, "Legs");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Transform leg = Group(legs, "Leg_" + side);
                Box(leg, "Sabaton", new Vector3(s * 0.30f, 0.13f, 0.10f), new Vector3(0.42f, 0.26f, 0.64f), m.armor);
                Box(leg, "Toe_Cap", new Vector3(s * 0.30f, 0.13f, 0.43f), new Vector3(0.36f, 0.18f, 0.10f), m.gold);
                Box(leg, "Greave", new Vector3(s * 0.30f, 0.52f, 0.02f), new Vector3(0.36f, 0.54f, 0.40f), m.armorLight);
                Box(leg, "Greave_Trim", new Vector3(s * 0.30f, 0.60f, 0.235f), new Vector3(0.26f, 0.10f, 0.04f), m.gold);
                Sph(leg, "Knee", new Vector3(s * 0.30f, 0.86f, 0.14f), new Vector3(0.36f, 0.30f, 0.34f), m.armor);
                Cone(leg, "Knee_Spike", new Vector3(s * 0.30f, 0.88f, 0.28f), new Vector3(0.14f, 0.20f, 0.14f), m.gold, new Vector3(70f, 0f, 0f));
                Box(leg, "Thigh", new Vector3(s * 0.27f, 1.12f, 0f), new Vector3(0.36f, 0.44f, 0.40f), m.armor);
                Box(leg, "Thigh_Trim", new Vector3(s * 0.27f, 1.02f, 0.21f), new Vector3(0.28f, 0.08f, 0.04f), m.gold);
            }

            // hips / tassets
            Transform tassets = Group(root, "Tassets");
            Box(tassets, "Hip", new Vector3(0f, 1.38f, 0f), new Vector3(0.92f, 0.34f, 0.60f), m.armor);
            Box(tassets, "Belt", new Vector3(0f, 1.54f, 0f), new Vector3(1.00f, 0.13f, 0.68f), m.gold);
            Box(tassets, "Belt_Buckle", new Vector3(0f, 1.54f, 0.36f), new Vector3(0.22f, 0.20f, 0.08f), m.gold);
            Sph(tassets, "Belt_Gem", new Vector3(0f, 1.54f, 0.41f), new Vector3(0.09f, 0.09f, 0.05f), m.gem, default, false);
            Box(tassets, "Tasset_Front", new Vector3(0f, 1.06f, 0.30f), new Vector3(0.38f, 0.62f, 0.07f), m.cape);
            Box(tassets, "Tabard_Trim", new Vector3(0f, 1.32f, 0.335f), new Vector3(0.42f, 0.08f, 0.07f), m.gold);
            Box(tassets, "Tabard_Emblem", new Vector3(0f, 1.10f, 0.345f), new Vector3(0.16f, 0.16f, 0.05f), m.gold, new Vector3(0f, 0f, 45f));
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Box(tassets, "Tasset_Side_" + side, new Vector3(s * 0.50f, 1.30f, 0f), new Vector3(0.20f, 0.42f, 0.54f), m.armorLight, new Vector3(0f, 0f, s * 8f));
                Box(tassets, "Tasset_Side_Trim_" + side, new Vector3(s * 0.53f, 1.10f, 0f), new Vector3(0.20f, 0.07f, 0.56f), m.gold, new Vector3(0f, 0f, s * 8f));
            }

            // pauldrons
            Transform pauldrons = Group(root, "Pauldrons");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Sph(pauldrons, "Pauldron_" + side, new Vector3(s * 0.64f, 2.22f, 0.02f), new Vector3(0.64f, 0.46f, 0.68f), m.armor);
                Sph(pauldrons, "Pauldron_" + side + "_Plate", new Vector3(s * 0.66f, 2.32f, 0.04f), new Vector3(0.54f, 0.30f, 0.58f), m.armorLight);
                Sph(pauldrons, "Pauldron_" + side + "_Trim", new Vector3(s * 0.64f, 2.19f, 0.02f), new Vector3(0.67f, 0.10f, 0.71f), m.gold);
                Shard(pauldrons, "Pauldron_" + side + "_Spike", new Vector3(s * 0.74f, 2.38f, 0f), new Vector3(0.17f, 0.30f, 0.17f), m.gold, new Vector3(0f, 0f, -s * 24f));
            }

            // arms
            Transform arms = Group(root, "Arms");
            {
                Transform armL = Group(arms, "Arm_L");
                Box(armL, "UpperArm", new Vector3(-0.66f, 1.92f, 0.04f), new Vector3(0.28f, 0.44f, 0.32f), m.armor);
                Sph(armL, "Elbow", new Vector3(-0.68f, 1.68f, 0.06f), new Vector3(0.28f, 0.24f, 0.30f), m.armorLight);
                Box(armL, "Forearm", new Vector3(-0.67f, 1.44f, 0.18f), new Vector3(0.32f, 0.46f, 0.36f), m.armorLight, new Vector3(-32f, 0f, 0f));
                Box(armL, "Bracer_Trim", new Vector3(-0.67f, 1.32f, 0.30f), new Vector3(0.34f, 0.09f, 0.38f), m.gold, new Vector3(-32f, 0f, 0f));
                Sph(armL, "Gauntlet", new Vector3(-0.67f, 1.20f, 0.38f), new Vector3(0.28f, 0.26f, 0.28f), m.armor);
            }
            {
                Transform armR = Group(arms, "Arm_R");
                Box(armR, "UpperArm", new Vector3(0.68f, 1.94f, 0.06f), new Vector3(0.28f, 0.44f, 0.32f), m.armor, new Vector3(0f, 0f, -8f));
                Sph(armR, "Elbow", new Vector3(0.72f, 1.72f, 0.12f), new Vector3(0.28f, 0.24f, 0.30f), m.armorLight);
                Box(armR, "Forearm", new Vector3(0.80f, 1.54f, 0.28f), new Vector3(0.32f, 0.46f, 0.34f), m.armorLight, new Vector3(-42f, 0f, -14f));
                Box(armR, "Bracer_Trim", new Vector3(0.85f, 1.44f, 0.37f), new Vector3(0.34f, 0.09f, 0.36f), m.gold, new Vector3(-42f, 0f, -14f));
                Sph(armR, "Gauntlet", new Vector3(0.90f, 1.36f, 0.44f), new Vector3(0.28f, 0.26f, 0.28f), m.armor);
            }

            // cape
            Transform cape = Group(root, "Cape");
            Box(cape, "Cape_Main", new Vector3(0f, 1.52f, -0.44f), new Vector3(1.24f, 1.76f, 0.07f), m.cape, new Vector3(6f, 0f, 0f));
            Box(cape, "Cape_Stripe", new Vector3(0f, 1.51f, -0.487f), new Vector3(0.56f, 1.74f, 0.04f), m.navy, new Vector3(6f, 0f, 0f));
            Box(cape, "Cape_Hem", new Vector3(0f, 0.70f, -0.526f), new Vector3(1.25f, 0.10f, 0.07f), m.gold, new Vector3(6f, 0f, 0f));
            Box(cape, "Tail_0", new Vector3(-0.42f, 0.58f, -0.54f), new Vector3(0.22f, 0.34f, 0.05f), m.cape, new Vector3(6f, 0f, 14f));
            Box(cape, "Tail_1", new Vector3(-0.14f, 0.56f, -0.555f), new Vector3(0.20f, 0.38f, 0.05f), m.cape, new Vector3(6f, 0f, -6f));
            Box(cape, "Tail_2", new Vector3(0.14f, 0.565f, -0.555f), new Vector3(0.22f, 0.36f, 0.05f), m.cape, new Vector3(6f, 0f, 6f));
            Box(cape, "Tail_3", new Vector3(0.42f, 0.58f, -0.54f), new Vector3(0.20f, 0.32f, 0.05f), m.cape, new Vector3(6f, 0f, -14f));
            Box(cape, "Collar_Back", new Vector3(0f, 2.36f, -0.24f), new Vector3(0.56f, 0.24f, 0.14f), m.navy, new Vector3(-14f, 0f, 0f));
            Box(cape, "Collar_Trim", new Vector3(0f, 2.49f, -0.272f), new Vector3(0.58f, 0.06f, 0.15f), m.gold, new Vector3(-14f, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Box(cape, "Collar_" + side, new Vector3(s * 0.31f, 2.45f, -0.14f), new Vector3(0.12f, 0.34f, 0.20f), m.navy, new Vector3(-8f, 0f, -s * 18f));
            }

            // head + helm
            Transform head = Group(root, "Head");
            Cyl(head, "Neck", new Vector3(0f, 2.32f, 0.02f), new Vector3(0.30f, 0.12f, 0.30f), m.armor);
            Sph(head, "Helm", new Vector3(0f, 2.47f, 0.06f), new Vector3(0.48f, 0.48f, 0.48f), m.armor);
            Box(head, "Visor", new Vector3(0f, 2.47f, 0.27f), new Vector3(0.38f, 0.22f, 0.10f), m.armorLight);
            Box(head, "Visor_Brow", new Vector3(0f, 2.60f, 0.25f), new Vector3(0.44f, 0.07f, 0.16f), m.gold);
            Box(head, "Visor_Slit", new Vector3(0f, 2.485f, 0.318f), new Vector3(0.36f, 0.085f, 0.03f), m.navy);
            Transform eyes = Group(head, "Eyes");
            Sph(eyes, "Eye_L", new Vector3(-0.105f, 2.49f, 0.328f), new Vector3(0.10f, 0.055f, 0.05f), m.bossEye, default, false);
            Sph(eyes, "Eye_R", new Vector3(0.105f, 2.49f, 0.328f), new Vector3(0.10f, 0.055f, 0.05f), m.bossEye, default, false);
            Box(head, "Cheek_L", new Vector3(-0.24f, 2.40f, 0.14f), new Vector3(0.09f, 0.32f, 0.30f), m.armorLight);
            Box(head, "Cheek_R", new Vector3(0.24f, 2.40f, 0.14f), new Vector3(0.09f, 0.32f, 0.30f), m.armorLight);
            Box(head, "Chin", new Vector3(0f, 2.31f, 0.20f), new Vector3(0.26f, 0.12f, 0.16f), m.armorLight);

            // crown (root child, same name as the old greybox boss crown)
            Transform crown = Group(root, "Crown");
            Cyl(crown, "Crown_Ring", new Vector3(0f, 2.75f, 0.05f), new Vector3(0.46f, 0.06f, 0.46f), m.gold);
            Shard(crown, "Crown_Point_Front", new Vector3(0f, 2.80f, 0.25f), new Vector3(0.15f, 0.20f, 0.09f), m.gold);
            Shard(crown, "Crown_Point_FL", new Vector3(-0.19f, 2.80f, 0.155f), new Vector3(0.13f, 0.17f, 0.08f), m.gold, new Vector3(0f, 40f, 0f));
            Shard(crown, "Crown_Point_FR", new Vector3(0.19f, 2.80f, 0.155f), new Vector3(0.13f, 0.17f, 0.08f), m.gold, new Vector3(0f, -40f, 0f));
            Shard(crown, "Crown_Point_BL", new Vector3(-0.18f, 2.80f, -0.06f), new Vector3(0.12f, 0.16f, 0.08f), m.gold, new Vector3(0f, 138f, 0f));
            Shard(crown, "Crown_Point_BR", new Vector3(0.18f, 2.80f, -0.06f), new Vector3(0.12f, 0.16f, 0.08f), m.gold, new Vector3(0f, -138f, 0f));
            Sph(crown, "Crown_Gem", new Vector3(0f, 2.90f, 0.275f), new Vector3(0.075f, 0.10f, 0.065f), m.gem, default, false);
            Sph(crown, "Crown_Gem_L", new Vector3(-0.15f, 2.815f, 0.232f), new Vector3(0.055f, 0.055f, 0.045f), m.gem, default, false);
            Sph(crown, "Crown_Gem_R", new Vector3(0.15f, 2.815f, 0.232f), new Vector3(0.055f, 0.055f, 0.045f), m.gem, default, false);

            // royal halberd
            Transform weapon = Group(root, "Weapon");
            Cyl(weapon, "Weapon_Shaft", new Vector3(0.92f, 1.40f, 0.44f), new Vector3(0.07f, 1.32f, 0.07f), m.shaft);
            Cyl(weapon, "Weapon_Band_Low", new Vector3(0.92f, 0.30f, 0.44f), new Vector3(0.095f, 0.05f, 0.095f), m.gold);
            Cyl(weapon, "Weapon_Band_Mid", new Vector3(0.92f, 1.16f, 0.44f), new Vector3(0.095f, 0.05f, 0.095f), m.gold);
            Cyl(weapon, "Weapon_Band_Head", new Vector3(0.92f, 2.42f, 0.44f), new Vector3(0.115f, 0.08f, 0.115f), m.gold);
            Shard(weapon, "Weapon_Butt", new Vector3(0.92f, 0.20f, 0.44f), new Vector3(0.12f, 0.18f, 0.12f), m.gold, new Vector3(180f, 0f, 0f));
            Shard(weapon, "Weapon_Tip", new Vector3(0.92f, 2.52f, 0.44f), new Vector3(0.22f, 0.48f, 0.16f), m.steel);
            Shard(weapon, "Weapon_Blade", new Vector3(1.00f, 2.42f, 0.44f), new Vector3(0.62f, 0.44f, 0.12f), m.steel, new Vector3(0f, 0f, -90f));
            Box(weapon, "Blade_Collar", new Vector3(1.03f, 2.42f, 0.44f), new Vector3(0.10f, 0.30f, 0.20f), m.gold);
            Sph(weapon, "Blade_Gem", new Vector3(1.19f, 2.42f, 0.44f), new Vector3(0.09f, 0.13f, 0.15f), m.gem, default, false);
            Shard(weapon, "Weapon_BackSpike", new Vector3(0.86f, 2.44f, 0.44f), new Vector3(0.26f, 0.24f, 0.10f), m.steel, new Vector3(0f, 0f, 90f));

            // floating cursed embers
            Transform embers = Group(root, "Embers");
            Sph(embers, "Ember_A", new Vector3(-0.92f, 2.62f, 0.06f), new Vector3(0.075f, 0.075f, 0.075f), m.ember, default, false);
            Sph(embers, "Ember_B", new Vector3(0.62f, 2.86f, -0.06f), new Vector3(0.055f, 0.055f, 0.055f), m.ember, default, false);
            Sph(embers, "Ember_C", new Vector3(-0.52f, 1.78f, 0.48f), new Vector3(0.05f, 0.05f, 0.05f), m.ember, default, false);
        }

        // ------------------------------------------------------------------ prefab rebuild

        private static void RebuildMonster(MonsterKind kind, Action<Transform, MMats> build)
        {
            string path = MonsterPrefabBuilder.PrefabPathFor(kind);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) { Debug.LogError("[MonsterArtBuilder] Missing monster prefab " + path); return; }
            try
            {
                // keep (or restore) the gameplay contract on the root
                NetworkObject no = root.GetComponent<NetworkObject>();
                if (no == null) no = root.AddComponent<NetworkObject>();
                NetworkTransform nt = root.GetComponent<NetworkTransform>();
                if (nt == null) nt = root.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
                nt.Interpolate = true;
                MonsterAgent agent = root.GetComponent<MonsterAgent>();
                if (agent == null) agent = root.AddComponent<MonsterAgent>();
                var so = new SerializedObject(agent);
                SerializedProperty kindProp = so.FindProperty("kind");
                if (kindProp != null) kindProp.enumValueIndex = (int)kind;
                so.ApplyModifiedPropertiesWithoutUndo();

                // replace visual children only
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                }
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                build(root.transform, _m);

                // monsters must never carry a Collider
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
                if (!ok) Debug.LogError("[MonsterArtBuilder] Failed to save " + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (saved == null) { Debug.LogError("[MonsterArtBuilder] Saved prefab missing " + path); return; }
            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(saved);
            NetworkObject savedNo = saved.GetComponent<NetworkObject>();
            if (savedNo == null || savedNo.PrefabIdHash == 0)
            {
                Debug.LogError("[MonsterArtBuilder] NetworkObject hash is 0 for " + path);
            }
            else
            {
                Debug.Log("[MonsterArtBuilder] " + kind + " built: hash=" + savedNo.PrefabIdHash + " renderers=" + saved.GetComponentsInChildren<Renderer>(true).Length);
            }
        }

        // ------------------------------------------------------------------ MonsterPartPickup

        private static void RebuildPartPickup(MMats m)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PartPickupPath);
            if (root == null) { Debug.LogError("[MonsterArtBuilder] Missing pickup prefab " + PartPickupPath); return; }
            try
            {
                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box != null) box.isTrigger = false;
                MeshRenderer rootRenderer = root.GetComponent<MeshRenderer>();
                if (rootRenderer != null) rootRenderer.enabled = false; // hide the grey cube, keep the component

                Transform old = root.transform.Find("Art");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                // root keeps its original 0.4 scale + BoxCollider; Art is scaled 2.5 so inside it 1 unit = 1 m.
                Transform art = Group(root.transform, "Art");
                art.localPosition = Vector3.zero;
                art.localRotation = Quaternion.identity;
                art.localScale = new Vector3(2.5f, 2.5f, 2.5f);

                // default: amber monster-core shard (royal warden crown shard look)
                Transform shardStyle = Group(art, "Style_Shard");
                Shard(shardStyle, "Shard_Main", new Vector3(0f, -0.17f, 0f), new Vector3(0.20f, 0.36f, 0.20f), m.partGold);
                Shard(shardStyle, "Shard_Side_L", new Vector3(-0.085f, -0.10f, 0.02f), new Vector3(0.10f, 0.20f, 0.10f), m.partGoldLight, new Vector3(0f, 0f, 20f));
                Shard(shardStyle, "Shard_Side_R", new Vector3(0.085f, -0.11f, -0.01f), new Vector3(0.09f, 0.18f, 0.09f), m.partGoldLight, new Vector3(0f, 0f, -18f));
                Cyl(shardStyle, "Socket", new Vector3(0f, -0.15f, 0f), new Vector3(0.12f, 0.03f, 0.12f), m.partBase);

                Transform gelStyle = Group(art, "Style_Gel");
                Sph(gelStyle, "Gel_Main", new Vector3(0f, -0.01f, 0f), new Vector3(0.28f, 0.24f, 0.28f), m.slimeBody);
                Shard(gelStyle, "Gel_Drop_A", new Vector3(0.13f, 0.05f, 0.06f), new Vector3(0.07f, 0.10f, 0.07f), m.manaDrop);
                Shard(gelStyle, "Gel_Drop_B", new Vector3(-0.10f, -0.02f, 0.02f), new Vector3(0.055f, 0.075f, 0.055f), m.manaDrop);
                gelStyle.gameObject.SetActive(false);

                Transform featherStyle = Group(art, "Style_Feather");
                Feather(featherStyle, "Feather_Main", new Vector3(0f, -0.19f, 0f), new Vector3(0.42f, 0.38f, 0.42f), m.stormAccent, new Vector3(0f, 0f, 24f));
                Feather(featherStyle, "Feather_Dark", new Vector3(0.02f, -0.17f, 0.01f), new Vector3(0.34f, 0.34f, 0.34f), m.stormBody, new Vector3(0f, 0f, -22f));
                Cyl(featherStyle, "Feather_Binding", new Vector3(0f, -0.165f, 0f), new Vector3(0.07f, 0.03f, 0.07f), m.partGold);
                featherStyle.gameObject.SetActive(false);

                Transform shellStyle = Group(art, "Style_Shell");
                Sph(shellStyle, "Shell_Plate", new Vector3(0f, 0f, 0f), new Vector3(0.30f, 0.16f, 0.24f), m.crabShell);
                Sph(shellStyle, "Shell_Ridge", new Vector3(0f, 0.04f, 0f), new Vector3(0.20f, 0.10f, 0.16f), m.crabShellLight);
                Cone(shellStyle, "Shell_Spike", new Vector3(0f, 0.07f, -0.04f), new Vector3(0.07f, 0.10f, 0.07f), m.crabShellLight, new Vector3(-18f, 0f, 0f));
                Sph(shellStyle, "Shell_Bubble", new Vector3(0.09f, 0.05f, 0.08f), new Vector3(0.05f, 0.05f, 0.05f), m.waterGlow, default, false);
                shellStyle.gameObject.SetActive(false);

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PartPickupPath, out ok);
                if (!ok) Debug.LogError("[MonsterArtBuilder] Failed to save " + PartPickupPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ public entry points

        [MenuItem("ChromaDemo/Art/Monsters/Rebuild Monster Art Prefabs")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();
            EnsureMeshes();
            MMats m = EnsureMaterials();

            RebuildMonster(MonsterKind.ManaSlime, BuildSlime);
            RebuildMonster(MonsterKind.StormBird, BuildBird);
            RebuildMonster(MonsterKind.WaterCrab, BuildCrab);
            RebuildMonster(MonsterKind.RoyalWarden, BuildWarden);
            RebuildPartPickup(m);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MonsterArtBuilder] Built monster art in " + MonstersDir);
        }

        /// <summary>Contract check: returns a multi-line report (used by the menu and by verification scripts).</summary>
        public static string VerifyPrefabs()
        {
            var sb = new System.Text.StringBuilder();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                foreach (MonsterKind kind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
                {
                    string name = MonsterRules.MonsterPrefabNameFor(kind);
                    string path = MonsterPrefabBuilder.PrefabPathFor(kind);
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) { sb.AppendLine(name + ": MISSING PREFAB"); continue; }
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, temp);
                    inst.transform.position = Vector3.zero;
                    Physics.SyncTransforms();
                    NetworkObject no = inst.GetComponent<NetworkObject>();
                    NetworkTransform nt = inst.GetComponent<NetworkTransform>();
                    MonsterAgent agent = inst.GetComponent<MonsterAgent>();
                    bool hashOk = no != null && no.PrefabIdHash != 0;
                    bool ntOk = nt != null && nt.AuthorityMode == NetworkTransform.AuthorityModes.Server && nt.Interpolate;
                    bool kindOk = agent != null && agent.Kind == kind;
                    Transform body = inst.transform.Find("Body");
                    int colliders = inst.GetComponentsInChildren<Collider>(true).Length;
                    Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
                    Bounds b = new Bounds(); bool has = false; int greyboxMats = 0;
                    foreach (Renderer r in rends)
                    {
                        if (!r.enabled) continue;
                        if (r is MeshRenderer mr && mr.sharedMaterial != null && mr.sharedMaterial.name.StartsWith("M_Monster")) greyboxMats++;
                        if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                    }
                    sb.AppendLine(name + ": hash=" + (no != null ? no.PrefabIdHash.ToString() : "null") + " hashOk=" + hashOk + " ntOk=" + ntOk + " kindOk=" + kindOk + " Body=" + (body != null) + " colliders=" + colliders
                        + " renderers=" + rends.Length + " greyboxMats=" + greyboxMats
                        + " boundsMin=" + b.min.ToString("F2") + " boundsMax=" + b.max.ToString("F2") + " size=" + b.size.ToString("F2"));
                    UnityEngine.Object.DestroyImmediate(inst);
                }
                GameObject pickup = AssetDatabase.LoadAssetAtPath<GameObject>(PartPickupPath);
                if (pickup == null) sb.AppendLine("MonsterPartPickup: MISSING");
                else
                {
                    BoxCollider bc = pickup.GetComponent<BoxCollider>();
                    bool art = pickup.transform.Find("Art") != null;
                    sb.AppendLine("MonsterPartPickup: DungeonPartView=" + (pickup.GetComponent<DungeonPartView>() != null) + " BoxCollider=" + (bc != null) + " isTrigger=" + (bc != null && bc.isTrigger)
                        + " Art=" + art + " styles=" + (art ? pickup.transform.Find("Art").childCount : 0) + " renderers=" + pickup.GetComponentsInChildren<Renderer>(true).Length);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            return sb.ToString();
        }

        [MenuItem("ChromaDemo/Art/Monsters/Verify Monster Art Contract")]
        public static void VerifyPrefabsMenu()
        {
            Debug.Log("[MonsterArtBuilder] Contract check\n" + VerifyPrefabs());
        }

        // ------------------------------------------------------------------ preview shots

        private static void Shoot(Camera cam, string file, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevA = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevA;
            cam.targetTexture = null;
            File.WriteAllBytes("Screenshots/" + file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static Camera MakeCam(Scene scene, string name, Vector3 pos, Vector3 target, float fov, bool skybox)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = pos;
            go.transform.LookAt(target);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.clearFlags = skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (!skybox) cam.backgroundColor = new Color(0.035f, 0.038f, 0.055f, 1f);
            cam.allowHDR = false;
            cam.allowMSAA = false;
            return cam;
        }

        [MenuItem("ChromaDemo/Art/Monsters/Capture Monster Preview Views")]
        public static void CapturePreviewViews()
        {
            Directory.CreateDirectory("Screenshots");
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                // studio lighting: dark dungeon mood with a warm key light and a cool rim
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.26f, 0.25f, 0.30f);
                RenderSettings.fog = false;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = null;
                RenderSettings.reflectionIntensity = 0.35f;

                Light key = new GameObject("KeyLight").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(key.gameObject, temp);
                key.type = LightType.Directional;
                key.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
                key.intensity = 1.45f;
                key.color = new Color(1f, 0.93f, 0.82f);
                key.shadows = LightShadows.Soft;

                Light rim = new GameObject("RimLight").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(rim.gameObject, temp);
                rim.type = LightType.Directional;
                rim.transform.rotation = Quaternion.Euler(24f, 150f, 0f);
                rim.intensity = 0.55f;
                rim.color = new Color(0.55f, 0.68f, 0.95f);
                rim.shadows = LightShadows.None;

                var floorGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floorGo, temp);
                floorGo.name = "PreviewFloor";
                floorGo.transform.position = new Vector3(0f, 0f, 0f);
                floorGo.transform.localScale = new Vector3(3f, 1f, 3f);
                var fm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fm.SetColor("_BaseColor", new Color(0.19f, 0.18f, 0.21f));
                fm.SetFloat("_Smoothness", 0.18f);
                floorGo.GetComponent<MeshRenderer>().sharedMaterial = fm;

                GameObject Load(MonsterKind k) => AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.PrefabPathFor(k));
                float[] xs = { -2.5f, -1.0f, 0.8f, 2.9f };
                MonsterKind[] kinds = { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden };
                var insts = new GameObject[4];
                for (int i = 0; i < 4; i++)
                {
                    insts[i] = (GameObject)PrefabUtility.InstantiatePrefab(Load(kinds[i]), temp);
                    insts[i].transform.position = new Vector3(xs[i], 0f, 0f);
                    insts[i].transform.rotation = Quaternion.identity;
                }
                Physics.SyncTransforms();

                Camera lineup = MakeCam(temp, "CamLineup", new Vector3(0.4f, 1.65f, 7.6f), new Vector3(0.35f, 1.05f, 0f), 40f, false);
                Shoot(lineup, "Monsters_05_Lineup.png", 1600, 900);
                UnityEngine.Object.DestroyImmediate(lineup.gameObject);

                // individual beauty shots (hide the others)
                (string file, Vector3 pos, Vector3 tgt, float fov)[] solo =
                {
                    ("Monsters_01_ManaSlime.png", new Vector3(1.05f, 0.95f, 2.35f), new Vector3(0f, 0.48f, 0f), 38f),
                    ("Monsters_02_StormBird.png", new Vector3(1.45f, 1.35f, 3.55f), new Vector3(0f, 1.02f, 0f), 46f),
                    ("Monsters_03_WaterCrab.png", new Vector3(1.35f, 1.20f, 2.85f), new Vector3(0f, 0.52f, 0f), 44f),
                    ("Monsters_04_RoyalWarden.png", new Vector3(2.35f, 2.15f, 6.6f), new Vector3(0.1f, 1.55f, 0f), 42f),
                    ("Monsters_04b_RoyalWarden_Back.png", new Vector3(-2.6f, 2.3f, -5.8f), new Vector3(0.2f, 1.5f, 0f), 44f),
                };
                int[] soloIdx = { 0, 1, 2, 3, 3 };
                for (int i = 0; i < solo.Length; i++)
                {
                    for (int j = 0; j < 4; j++) insts[j].SetActive(j == soloIdx[i]);
                    insts[soloIdx[i]].transform.position = Vector3.zero;
                    Physics.SyncTransforms();
                    Camera cam = MakeCam(temp, "CamSolo" + i, solo[i].pos, solo[i].tgt, solo[i].fov, false);
                    Shoot(cam, solo[i].file, 1280, 720);
                    UnityEngine.Object.DestroyImmediate(cam.gameObject);
                }
                for (int i = 0; i < 4; i++) UnityEngine.Object.DestroyImmediate(insts[i]);

                // in-dungeon context: real Room_Combat prefab with all four monsters inside
                GameObject room = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Dungeon/Rooms/Room_Combat.prefab");
                if (room != null)
                {
                    const float ox = 3000f;
                    var roomInst = (GameObject)PrefabUtility.InstantiatePrefab(room, temp);
                    roomInst.transform.position = new Vector3(ox, 0f, 0f);
                    Vector3[] rpos = { new Vector3(2.6f, 0f, 1.3f), new Vector3(-2.2f, 0f, -1.0f), new Vector3(-3.0f, 0f, 1.2f), new Vector3(0.9f, 0f, -0.3f) };
                    float[] ryaw = { 165f, 168f, 195f, 188f };
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(kinds[i]), temp);
                        g.transform.position = new Vector3(ox + rpos[i].x, 0f, rpos[i].z);
                        g.transform.rotation = Quaternion.Euler(0f, ryaw[i], 0f);
                    }
                    Physics.SyncTransforms();
                    Camera dc = MakeCam(temp, "CamDungeon", new Vector3(ox, 1.85f, -5.05f), new Vector3(ox, 1.35f, 0.3f), 66f, true);
                    Shoot(dc, "Monsters_06_InDungeon.png", 1280, 720);
                    UnityEngine.Object.DestroyImmediate(dc.gameObject);
                }

                // part pickup styles strip (preview only: toggle the style groups of 4 copies)
                GameObject pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PartPickupPath);
                if (pickupPrefab != null)
                {
                    string[] styleNames = { "Style_Shard", "Style_Gel", "Style_Feather", "Style_Shell" };
                    for (int i = 0; i < styleNames.Length; i++)
                    {
                        var pg = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab, temp);
                        pg.transform.position = new Vector3(-0.75f + i * 0.5f, 1.0f, 4.5f);
                        Transform art = pg.transform.Find("Art");
                        if (art != null)
                        {
                            foreach (Transform st in art) st.gameObject.SetActive(st.name == styleNames[i]);
                        }
                    }
                    var dark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    SceneManager.MoveGameObjectToScene(dark, temp);
                    dark.name = "PickupBackdrop";
                    dark.transform.position = new Vector3(0f, 0.98f, 4.30f);
                    dark.transform.localScale = new Vector3(4.2f, 1.6f, 0.05f);
                    UnityEngine.Object.DestroyImmediate(dark.GetComponent<Collider>());
                    dark.GetComponent<MeshRenderer>().sharedMaterial = fm;
                    var plGo = new GameObject("PickupLight");
                    SceneManager.MoveGameObjectToScene(plGo, temp);
                    plGo.transform.position = new Vector3(0.6f, 1.5f, 5.6f);
                    var pl = plGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.range = 6f;
                    pl.intensity = 3.2f;
                    pl.color = new Color(1f, 0.92f, 0.80f);
                    Camera pc = MakeCam(temp, "CamPickup", new Vector3(0f, 1.02f, 5.72f), new Vector3(0f, 0.99f, 4.5f), 32f, false);
                    Shoot(pc, "Monsters_07_PartPickup_Styles.png", 1280, 420);
                    UnityEngine.Object.DestroyImmediate(pc.gameObject);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
        }

        // ------------------------------------------------------------------ optional saved preview scene

        [MenuItem("ChromaDemo/Art/Monsters/Rebuild Monster Preview Scene")]
        public static void BuildPreviewScene()
        {
            EnsureMeshes();
            EnsureMaterials();
            Directory.CreateDirectory("Assets/Scenes/Art");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.25f, 0.30f);
            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
            key.intensity = 1.45f;
            key.color = new Color(1f, 0.93f, 0.82f);
            var rim = new GameObject("RimLight").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.transform.rotation = Quaternion.Euler(24f, 150f, 0f);
            rim.intensity = 0.55f;
            rim.color = new Color(0.55f, 0.68f, 0.95f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "PreviewFloor";
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fm.SetColor("_BaseColor", new Color(0.19f, 0.18f, 0.21f));
            fm.SetFloat("_Smoothness", 0.18f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = fm;
            float[] xs = { -2.5f, -1.0f, 0.8f, 2.9f };
            MonsterKind[] kinds = { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden };
            for (int i = 0; i < 4; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.PrefabPathFor(kinds[i]));
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.position = new Vector3(xs[i], 0f, 0f);
            }
            var camGo = new GameObject("PreviewCamera");
            camGo.transform.position = new Vector3(0.4f, 1.65f, 7.6f);
            camGo.transform.LookAt(new Vector3(0.35f, 1.05f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.038f, 0.055f, 1f);
            EditorSceneManager.SaveScene(scene, PreviewScenePath);
            Debug.Log("[MonsterArtBuilder] Saved " + PreviewScenePath);
        }
    }
}
