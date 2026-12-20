# Axe (hand axe and great axe)

- **Source:** SagaBurst-3D-Game, `public/models/weapons/paladin/axe.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model (`Meshy_AI_slender_handle_battle_1025140134_texture.glb`, SHA-256 `7bce3b5be271e96319610e09c56553acd4543268943466f48ffc2410f319997e`) supplied by the repository owner. No third-party license is claimed.
- **Use here:** the repository owner allowed weapons from that folder to be used in this game (issue #14). One mesh serves both axes: the hand axe prefab scales it to 0.70 m overall, the great axe prefab to 1.50 m.

## Changes
- `Axe.obj`: the original 2,758 vertices, 3,150 triangles, UVs and normals, in SagaBurst's attachment space (1.6 m, shaft along +Y), moved so that the hand grip is at the origin.
- Textures: the three KTX2 (ETC1S) maps were decoded to 1024² PNGs with `basisu -unpack`.
  - `Axe_BaseColor.png`: the base colour map.
  - `Axe_Normal.png`: the normal map, OpenGL convention as in glTF.
  - `Axe_MetallicSmoothness.png`: Unity's metallic/smoothness map, built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation.
