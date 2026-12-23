# Hunting bow

- **Source:** SagaBurst-3D-Game, `public/models/weapons/high-tier/bow.glb` ("Starhunter Bow", same owner as this repository), SHA-256 `d26c8d73ff05207f973464370eb06862cace6cc385776d6633de2ffa08baafe4`, made there from the owner's `bow.glb`, SHA-256 `5e0a06c2ea4c9b040281f7ec967cc782399013a472385bd1416e38de29268206`.
- **Origin:** SagaBurst's record says "user-supplied" and that the file names no author or licence. The repository owner says that they made it (2026-12-23). No third-party license is claimed.

## Changes
- `HuntingBow.obj`: the bow's body only (927 triangles), without its string: the game draws its own (`Bow` component). Hand grip at the origin, limbs along Z, the shot along +Y, 1.65 m overall. The limbs are let out a little, so that the string stands as far from the grip as on the game's other bow.
- Textures: the KTX2 maps were decoded to 1024² PNG with `basisu` and written as `HuntingBow_BaseColor.png`, `HuntingBow_Normal.png` (OpenGL convention) and `HuntingBow_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
