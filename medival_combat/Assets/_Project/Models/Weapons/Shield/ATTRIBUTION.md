# Shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/faction-shields/centurion-aquila.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model ("Aquila's Bulwark", `Meshy_AI_Aquila_s_Bulwark_1107160911_texture.glb`, SHA-256 `dc66ccd3021258206de3b1944a0c850c8d8f3c2b120eb37c088fea411d06402c`) supplied by the repository owner. SagaBurst's record says the owner supplied the file and asked for it to be integrated (2026-11-10). No third-party license is claimed.
- **Use here:** the repository owner allowed weapons and shields from that folder to be used in this game (issue #14).

## Changes
- `Shield.obj`: the original 3,059 vertices, 2,710 triangles, UVs and normals. Scaled uniformly to 0.90 m tall (0.53 m wide). The face points to +Z, and the origin is the hand grip, 4 cm behind the centre of the board.
- Textures: the three KTX2 (ETC1S) maps were decoded to 1024² PNGs with `basisu -unpack`.
  - `Shield_BaseColor.png`: the base colour map.
  - `Shield_Normal.png`: the normal map, OpenGL convention as in glTF.
  - `Shield_MetallicSmoothness.png`: Unity's metallic/smoothness map, built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation.
