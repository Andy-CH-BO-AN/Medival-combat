# Banner lance

- **Source:** SagaBurst-3D-Game, `public/models/weapons/byzantine/standard-lance.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_Byzantine_Standard_Sp_1107021416_texture.glb`, SHA-256 `e46c068d6d36b6afe680ca962611ce37c9970d8e9381d304edb03e7f335e3900`) supplied by the repository owner. SagaBurst's record says the owner supplied it and asked for its use there; the owner confirmed redistribution rights for the Meshy equipment (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `BannerLance.obj`: the original 2,815 triangles, UVs and normals, scaled uniformly from 3.30 m to 3.00 m, shaft along +Y with the rear hand's grip at the origin.
- The shaft was slimmed to 2.1 cm in radius below the flag.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `BannerLance_BaseColor.png`, `BannerLance_Normal.png` (OpenGL convention) and `BannerLance_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
