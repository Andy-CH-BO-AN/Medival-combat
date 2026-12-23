# Great axe

- **Source:** SagaBurst-3D-Game, `public/models/weapons/t5/axe.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_Wolfcarver_Battleaxe_1101110240_texture.glb`, SHA-256 `fa8cd1a947eedeea4dd0f373160724ffd8fa73df3a5c92bd4ce673db3beece73`) supplied by the repository owner. SagaBurst's record says the owner confirmed the rights to generate, use and redistribute it on GitHub (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `GreatAxe.obj`: the original 3,110 triangles, UVs and normals, scaled uniformly to 1.50 m, shaft along +Y with the lower hand's grip at the origin and the edge towards the knuckles.
- The haft was slimmed from about 3.8 cm to 2.2 cm in radius below the head, so that a hand closes round it; the head keeps its size.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `GreatAxe_BaseColor.png`, `GreatAxe_Normal.png` (OpenGL convention) and `GreatAxe_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
