# Spear

- **Source:** SagaBurst-3D-Game, `public/models/weapons/high-tier/spear.glb` (same owner as this repository).
- **Origin:** a Meshy-generated model ("Shadowsteel Spear", `Meshy_AI_Shadowsteel_Spear_1101105959_texture.glb`, SHA-256 `5bf59710d12bebfb2d92618b3761fe0697e5793081c2163c2f1112ed9d023b22`) supplied by the repository owner. SagaBurst's record says the owner confirmed the rights to generate, use and redistribute it on GitHub (2026-11-02). No third-party license is claimed.
- **Use here:** the repository owner chose it for this game's spear (issue #14).

## Changes
- `Spear.obj`: the original 2,984 vertices, 3,040 triangles, UVs and normals. Scaled uniformly from 1.90 m to 2.20 m, with the long axis on +Y, the butt at y = 0 and the tip at y = 2.2. The spearhead runs from about y = 1.82 to the tip.
- Textures: the three KTX2 (ETC1S) maps were decoded to 1024² PNGs with `basisu -unpack`.
  - `Spear_BaseColor.png`: the base colour map.
  - `Spear_Normal.png`: the normal map, OpenGL convention as in glTF.
  - `Spear_MetallicSmoothness.png`: Unity's metallic/smoothness map, built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation.
