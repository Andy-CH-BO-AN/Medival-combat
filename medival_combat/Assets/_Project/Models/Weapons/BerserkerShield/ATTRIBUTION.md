# Berserker shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/faction-shields/viking-berserker.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_Wolfguard_Shield_1101110419_texture.glb`, SHA-256 `867a69e686e97745021771d86ebb639b771a365e9ca4a99a043aa04c0c44c25d`) supplied by the repository owner. SagaBurst's record says the owner confirmed the rights to generate, use and redistribute it on GitHub (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `BerserkerShield.obj`: the original 2,866 triangles, UVs and normals, scaled uniformly to 0.80 m tall, face towards +Z, with the hand grip at the origin.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `BerserkerShield_BaseColor.png`, `BerserkerShield_Normal.png` (OpenGL convention) and `BerserkerShield_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
