# Credits & Third-Party Assets — Midnight Harvest / ChromaDemo

## Environment Pack: Free Forest Sample (Supercyan)
- **Asset:** Environment Pack: Free Forest Sample (v2.0.1), free asset from the Unity Asset Store
- **Author / Publisher:** Supercyan
- **Imported location (unmodified source):** `Assets/Supercyan Free Forest Sample/`
- **Used for:** tree / stone / stump / grass patch / mushroom / road-sign decorations of the
  Coop_Test home–farm zone (round "forest" batch).
- **Licence:** Unity Asset Store EULA (free asset). The raw source files are **not** redistributed
  as stand-alone files; they are used inside this Unity project and may be shipped only as part of
  builds made from this project under the Asset Store terms.

### What we added (our own adapted copies — source files untouched)
- URP/Lit materials (the pack's own materials use the Built-in Standard shader, which renders
  pink in URP): `Assets/Art/Environment/Forest/Materials/M_Forest_*.mat` — reuse the pack's
  diffuse textures with a warm tint to match the warm home/farm palette.
- Adapted prefabs: `Assets/Art/Environment/Forest/Prefabs/Forest_Tree_FirTall.prefab`,
  `Forest_Tree_Leaf.prefab`, `Forest_TreeStump.prefab`, `Forest_Stone_Large.prefab`,
  `Forest_Stone_Medium.prefab`, `Forest_RoadSign.prefab`, `Forest_GrassPatch_A.prefab`,
  `Forest_GrassPatch_B.prefab`, `Forest_Mushroom_BlueBig.prefab`,
  `Forest_Mushroom_RedSmall.prefab` — the pack is authored for ~1 m characters, so each prefab is
  auto-scaled to a target height that fits the 1.8 m player / 4.0 m ceiling room; colliders only
  on trees/stones/stump/road sign (grass and mushrooms are decoration without collider).
- Builder: `Assets/Editor/ForestAssetIntegrator.cs` (menu `ChromaDemo/Art/Forest/Rebuild Forest Integration`).

If the pack is later removed from the project, keep the adapted materials/prefabs (they reference
the pack's textures) and this credit; do not re-distribute the pack's raw FBX/textures/scenes.
