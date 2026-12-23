# Double-headed eagle shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/faction-shields/byzantine-eagle.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_Crimson_Byzantine_Aeg_1107021405_texture.glb`, SHA-256 `70f383bcc21857f72eb14a12fa501781ddc36747a1ccb790b3f2fdb862f278c5`) supplied by the repository owner. SagaBurst's record says the owner supplied it and asked for its use there; the owner confirmed redistribution rights for the Meshy equipment (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `EagleShield.obj`: the original 2,789 triangles, UVs and normals, scaled uniformly to 1.00 m tall, face towards +Z, with the hand grip at the origin.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `EagleShield_BaseColor.png`, `EagleShield_Normal.png` (OpenGL convention) and `EagleShield_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
