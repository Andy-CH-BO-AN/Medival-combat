# Longsword

- **Model:** the bastard sword from "[Paladin](https://sketchfab.com/3d-models/paladin-4f1c320f2cec49dc9bf38c6aad2d8ea9)" by [DJMaesen](https://sketchfab.com/bumstrum), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- **Taken from:** SagaBurst-3D-Game, `public/models/weapons/paladin/sword.glb` (same owner as this repository). SagaBurst extracted the original `bastardsword_weapons_0` mesh, rotated and scaled it to its right-hand grip, and resized the textures to 1024 px (source SHA-256 `ea73c6eaea636f927197d400d9b8c4a778e9d4e6363efd500e250c6ed5bd7e63`).

## Changes made here
- `Longsword.obj`: the 730 vertices, 790 triangles, first UV set and normals of SagaBurst's mesh, moved so that the lower hand is at the origin (12 cm below SagaBurst's grip point). The length (1.34 m) is unchanged.
- Textures: the three KTX2 (ETC1S) maps were decoded to 1024² PNGs with `basisu -unpack`.
  - `Longsword_BaseColor.png`: the base colour map.
  - `Longsword_Normal.png`: the normal map, OpenGL convention as in glTF.
  - `Longsword_MetallicSmoothness.png`: Unity's metallic/smoothness map, built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation.
