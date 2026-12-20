# Soldiers (NPC bodies)

Four ordinary-infantry models from SagaBurst-3D-Game (same owner as this repository), `public/models/characters/v2/<id>/lod0.glb`:

| Folder | SagaBurst id | Source GLB SHA-256 | Original Meshy file (from its ATTRIBUTION.md) |
| --- | --- | --- | --- |
| `RomanSoldierA` | `roman-t1` | `d25e114bf326c74c52ab48145ae72d886e05cda1190cac964a3686b9b856ffca` | `Meshy_AI_Roman_Soldier_Rigged_biped_Animation_Attack_frame_rate_30.fbx` |
| `RomanSoldierB` | `roman-t2` | `e4e38d246396922314b26dca43ab07d818755036417dba7db2c7fc2b4ae9f424` | `Meshy_AI_roman_soldier_rigged_biped_Meshy_Merged_Animations.fbx` |
| `VikingSoldierA` | `viking-t1` | `5e979e03a1fd5192b0403b84194880a5cd33c1810737ec2002e2ae9d3882bbdd` | `Meshy_AI_Rigged_Medieval_Warri_biped_Animation_Walking_frame_rate_30.fbx` |
| `VikingSoldierB` | `viking-t2` | `f32a9a5668c6939eca9eaacc777eb7d5d6f83d939f3ded85ba66cdb50e61ffc3` | `Meshy_AI_rigged_warrior_biped_Animation_Walking_frame_rate_30.fbx` |

- **Origin and licence:** Meshy-generated models supplied by the repository owner; SagaBurst records the owner's redistribution permission (confirmed 2026-10-25). No third-party licence is claimed.
- **No animation from SagaBurst.** The source GLBs carry 12 clips with mixed rights (Kevin Iglesias / Unity Asset Store EULA, a CGTrader Bandit strike, Quaternius CC0 and the owner's Meshy clips). Every clip was removed before these files were made; none is in this repository.

## Changes
- Textures: the KTX2 (Basis) maps decoded to PNG with `basisu -unpack`.
  - `<Name>_BaseColor.png`: the base colour map, 2048².
  - `<Name>_MetallicSmoothness.png`: Unity's metallic/smoothness map built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G), 1024².
- `<Name>.fbx`: exported from Blender 5.2 with the armature (64–65 bones, fingers included) and the skinned body only: no animation, no materials, and a stray 80-face helper sphere removed. Mesh, UVs, weights and bind pose are unchanged.
- Unity imports each as Humanoid with an explicit bone map (`Scripts/Editor/SoldiersBuilder.cs`).
