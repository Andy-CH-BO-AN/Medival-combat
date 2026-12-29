# Soldiers (bodies of the player and the NPCs)

Eighteen characters. Thirteen of them are described under "The later thirteen" below, the last one under "The knight in plate".

## The first four

Four ordinary-infantry models from SagaBurst-3D-Game (same owner as this repository), `public/models/characters/v2/<id>/lod0.glb`:

| Folder | SagaBurst id | Source GLB SHA-256 | Original Meshy file (from its ATTRIBUTION.md) |
| --- | --- | --- | --- |
| `RomanSoldierA` | `roman-t1` | `d25e114bf326c74c52ab48145ae72d886e05cda1190cac964a3686b9b856ffca` | `Meshy_AI_Roman_Soldier_Rigged_biped_Animation_Attack_frame_rate_30.fbx` |
| `RomanSoldierB` | `roman-t2` | `e4e38d246396922314b26dca43ab07d818755036417dba7db2c7fc2b4ae9f424` | `Meshy_AI_roman_soldier_rigged_biped_Meshy_Merged_Animations.fbx` |
| `VikingSoldierA` | `viking-t1` | `5e979e03a1fd5192b0403b84194880a5cd33c1810737ec2002e2ae9d3882bbdd` | `Meshy_AI_Rigged_Medieval_Warri_biped_Animation_Walking_frame_rate_30.fbx` |
| `VikingSoldierB` | `viking-t2` | `f32a9a5668c6939eca9eaacc777eb7d5d6f83d939f3ded85ba66cdb50e61ffc3` | `Meshy_AI_rigged_warrior_biped_Animation_Walking_frame_rate_30.fbx` |

- **Origin and licence:** Meshy-generated models supplied by the repository owner; SagaBurst records the owner's redistribution permission (confirmed 2026-10-25). No third-party licence is claimed.
- **No animation from SagaBurst.** The source GLBs carry 12 clips with mixed rights (Kevin Iglesias / Unity Asset Store EULA, a CGTrader Bandit strike, Quaternius CC0 and the owner's Meshy clips). Every clip was removed before these files were made; none is in this repository.

### Changes
- Textures: the KTX2 (Basis) maps decoded to PNG with `basisu -unpack`.
  - `<Name>_BaseColor.png`: the base colour map, 2048².
  - `<Name>_MetallicSmoothness.png`: Unity's metallic/smoothness map built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G), 1024².
- `<Name>.fbx`: exported from Blender 5.2 with the armature (64–65 bones, fingers included) and the skinned body only: no animation, no materials, and a stray 80-face helper sphere removed. Mesh, UVs, weights and bind pose are unchanged.
- Unity imports each as Humanoid with an explicit bone map (`Scripts/Editor/SoldiersBuilder.cs`).

## The later thirteen

Also from SagaBurst-3D-Game, `public/models/characters/v2/<id>/lod0.glb`, all generated with [Meshy](https://www.meshy.ai/).

### Licensed CC BY 4.0

Made on Meshy's free plan and supplied by the repository owner, licensed under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/). Credit: model generated with Meshy AI. Changed for this project as listed under "Changes" below.

| Folder | SagaBurst id | Source GLB SHA-256 | Original Meshy file, SHA-256 |
| --- | --- | --- | --- |
| `Bandit` | `bandit` | `44dbac8484e8d99ebbaa0d79f38d1206423d8eaead4771bd0eb0984e3a25b94e` | `Meshy_AI_ragged_warrior_rerigg_All_Animations.glb`, `fcc975506d11b7ecd2e3eaadee55f0b28ae280e05bb814bafa5e75e8588cef64` |
| `RomanStatesman` | `roman-civilian` | `deff90df05ddc4f350072a121ebe30f8c3b732b01c88e4522585dec5e430f43e` | `Meshy_AI_Roman_Statesman_Pose_1016083929_texture.glb`, `95ac717b6dde8aa07906b080aefe1a5d6bdffcc7b50b7d5152d2909c195e4274` |
| `NordicWarrior` | `viking-civilian` | `541fcfa98eb2b0b086fdcb60b853a73bd92d68882ab4b99d6571a23bdf01be95` | `Meshy_AI_Nordic_Warrior_1016085035_texture.glb`, `d793d2a8aa196d928bd2188ff66502a02eca2328d6024528a856c6787362172d` |
| `ShadowWarden` | `maki-archer-t4` (at commit `212f07b`) | `0db7823a7a45a39a55fa26265b20f3d1c72c24da413550642f77990a819af519` | `Meshy_AI_Shadow_Warden_1016080354_texture.glb`, `2a7a27018d759fe5130a132a791b1752a9009fba0ee4e3adfbb825210b291789` |

### Supplied by the repository owner

The owner's own Meshy models. SagaBurst's records say the owner supplied them for use in the project. No CC0 or other third-party licence is claimed.

| Folder | SagaBurst id | Source GLB SHA-256 | Original file named in SagaBurst's records |
| --- | --- | --- | --- |
| `RomanInfantry` | `roman` | `edf89a41365e5979840d681cb8c422f105ad24802ac9fefe306b92a61aaa8b99` | `Roman_Viking_Ordinary_LOD0_11Clips_Mock.zip` |
| `VikingInfantry` | `viking` | `a3d3754a397cbd521a27302947c664f6aac72d5da68241d8576dd5b49755f11a` | `Roman_Viking_Ordinary_LOD0_11Clips_Mock.zip` |
| `RomanCenturion` | `roman-centurion-t4` | `578a9b3dd8cfefb200a34ec8c4b18bcb3073b09ef4b78a8298cea83059a55e4c` | "Textured Roman Soldier" |
| `MaskedRoman` | `roman-hero-t5` | `2c96d3f5c720ac85c5536f5f3a91b41e52d6700a1c1a08ebd686ef1a993e866e` | `Roman_Steppe_Selected_Complete.zip` |
| `ByzantineCataphract` | `byzantine-cataphract-t5` | `d9053b6ded3dd62ae1df63dc2aed3d5157048a2117ab4eef5425811c7a6bcdf8` | `Meshy_AI_Byzantine_Warrior_Rigged_20261106_animated_mixamo_All_animation.glb` |
| `VikingChampion` | `viking-hero-t5` | `2b8dcd76898ca682d8de1c4dcec325846d5c3156e45c32fcf7e4a7dd4a4e21e6` | "Viking Warrior" |
| `VarangianCaptain` | `viking-hero-t4` (at commit `212f07b`) | `5831cf7d8b612294bbec1e1762977d3772347dc7b9c63db40967d35168daf217` | `Varangian_Captain_ReviewCandidate_Package.zip` |
| `DragonOathguard` | `viking-heavy-hero-t4` | `481d31a1ae1bbe3356ecea4672fa030d3392d02669803bbab8c1bd708d7a8d24` | `Meshy_AI_Viking_Warrior_Rigged_20261107_animated_mixamo_All_animation.glb` |
| `IronbloodWarlord` | `viking-heavy-hero-t5` | `c7348e29d12281dab2e742b5e3271b67bedbeb5e4e05cecc1b50eb535fa0a970` | `Meshy_AI_VikingWarriorRigged_20261107_animated_mixamo_All_animation.glb` |

### Left out of these files

- **Every animation clip.** Some come from Kevin Iglesias / the Unity Asset Store and CGTrader, whose terms do not allow the raw files in a public repository.
- **Two repaired hand meshes.** SagaBurst's current `viking-hero-t4` and `maki-archer-t4` carry hands from the Kevin Iglesias package, so the versions before that repair (commit `212f07b`) were used.
- **The bandit's hammer**, a CGTrader model.

### Changes

- Textures decoded to PNG as above: base colour 2048², metallic/smoothness and (where the source has one) normal map 1024². Models with several materials got one atlas.
- `<Name>.fbx`: exported from Blender 5.2 with the armature and the skinned body only, bones renamed to one set of names, all meshes joined into one.
- Scaled by the height of the head joint: 1.58 m, and 1.64 m for `DragonOathguard`, `IronbloodWarlord` and `VikingChampion`.
- Finger bones and their weights added (own work) where the rig had none: `ByzantineCataphract`, `DragonOathguard`, `IronbloodWarlord`, `VikingInfantry`, `Bandit`.
- Hands replaced with those of `RomanSoldierA` (the owner's own Meshy model, above), coloured from each character's own skin: `IronbloodWarlord`, `DragonOathguard`, `RomanCenturion`, `ByzantineCataphract`. Their own were too coarse to close (`replace_hands.py`).
- Arms lengthened or the elbow moved to a human place: `RomanInfantry`, `RomanCenturion`, `MaskedRoman`, `ByzantineCataphract`, `Bandit`.
- Dyed anew for the Germans who fall upon the Roman city (own work, in `Resources/Germans/`): `Undyed.jpg`, `Green.jpg` and `Madder.jpg` are the base colour of `NordicWarrior` (CC BY 4.0, as above) with other tunics, cloaks, hair and trousers; `Checked.jpg` and `Ochre.jpg` that of `VikingSoldierA`; `Mail.jpg` that of `VikingInfantry`.
- `VarangianCaptain`: the shoulder ends of the sleeves follow the chest, under the cloak.
- Unity imports each as Humanoid with an explicit bone map (`Scripts/Editor/SoldiersBuilder.cs`).

## The knight in plate

`PlateKnight`: generated with [Meshy](https://www.meshy.ai/) on its free plan and supplied by the repository owner (confirmed 2026-12-29), licensed under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/). Credit: model generated with Meshy AI.

- **Source:** `Meshy_AI_Knight_Armor_10k_20261229_texture_remesh_tri.fbx`, SHA-256 `3474b3b1ed73fad3f708748427dfd9c0dc3b316f12ade0ece507cb0f30f1cdd1`, with its four textures. It had no skeleton and no animation.

### Changes

- Skeleton, fingers and weights added (own work), with the bone names and joint places of the other soldiers. The inner skin of the armour follows the outer one, the helmet follows the head alone.
- Edges cut across the fingers of the gauntlets, so that they can close: 10,792 triangles instead of 10,000.
- Scaled to 1.58 m at the head joint. Eight faces got a back (`add_backs.py`).
- Textures: base colour 2048²; metallic/smoothness (from the metallic and the roughness map) and normal map 1024².
