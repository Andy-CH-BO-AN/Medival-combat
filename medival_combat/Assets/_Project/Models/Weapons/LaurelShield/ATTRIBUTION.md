# Laurel shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/t5/shield.glb` ("Laurelguard T5 Shield", same owner as this repository), SHA-256 `59eaab72031c43c981adb369e31ceb38828f3e1a152c3655e03b56d7e1a1c560`, made there from the owner's `Laurelguard_T5_1p20m_clean_centered.glb`, SHA-256 `d60d5b7cb75ffc286b2c5e4ce81e459b737487d4dfb43a660295dfd020715f50`.
- **Origin:** SagaBurst's record says that the user supplied it and that no author or licence was given. The repository owner says that they made it (2026-12-23). No third-party license is claimed.

## Changes
- `LaurelShield.obj`: the original 4,111 triangles, UVs and normals, scaled uniformly to 1.05 m tall, face towards +Z, with the hand grip at the origin.
- Textures: the KTX2 maps were decoded to 1024² PNG with `basisu` and written as `LaurelShield_BaseColor.png`, `LaurelShield_Normal.png` (OpenGL convention) and `LaurelShield_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
