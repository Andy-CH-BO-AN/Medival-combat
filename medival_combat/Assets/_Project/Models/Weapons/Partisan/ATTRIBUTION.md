# Partisan

- **Source:** SagaBurst-3D-Game, `public/models/weapons/t5/lance.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_A_legendary_Tier_5_Co_1025135854_texture.glb`, SHA-256 `6d6c61c47de71c9493cac25daaa3823b7af845b39757c3aab2709d8cc48c737e`) supplied by the repository owner. SagaBurst's record calls it user-supplied; the owner confirmed redistribution rights for the Meshy equipment (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `Partisan.obj`: the original 2,994 triangles, UVs and normals, scaled uniformly from 3.10 m to 2.50 m, shaft along +Y with the rear hand's grip at the origin.
- The shaft was slimmed from about 3.9 cm to 2.0 cm in radius below the blade.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `Partisan_BaseColor.png`, `Partisan_Normal.png` (OpenGL convention) and `Partisan_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
