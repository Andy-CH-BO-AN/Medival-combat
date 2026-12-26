# Dragon shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/faction-shields/viking-dragonward.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_Dragonward_Shield_1107194526_texture.glb`, SHA-256 `4fad0a47dd2048e61fac46daa45d711fd5322c090d7e74435ae369950fcff3cc`) supplied by the repository owner. SagaBurst's record says the owner supplied it and asked for its use there; the owner confirmed redistribution rights for the Meshy equipment (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `DragonShield.obj`: the original 2,785 triangles, UVs and normals, scaled uniformly to 0.80 m tall, face towards +Z, with the hand grip at the origin.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `DragonShield_BaseColor.png`, `DragonShield_Normal.png` (OpenGL convention) and `DragonShield_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
- `Resources/Germans/Shield*.jpg` and `ShieldBare_MetallicSmoothness.png`: its face painted anew with plain worn patterns, without the dragon (own work).
