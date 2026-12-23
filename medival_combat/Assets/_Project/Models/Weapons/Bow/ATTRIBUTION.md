# Bow

- **Source:** `public/models/weapons/maki-ranger-bow/bow.glb` of the repository owner's earlier 3D game test (same owner as this repository), SHA-256 `26f815e1793412b85ac0fe109dc654eedb3be5e30354c7866c2704cc9ce2e338`.
- **Origin:** a Meshy-generated model (`Meshy_AI_tactical_forest_longb_1025131328_texture.glb`) made by the repository owner. No third-party license is claimed.

## Changes
- `Bow.obj`: the bow's body only (3,324 vertices, 3,020 triangles), with the hand grip at the origin, the limbs along Z and the shot along +Y; 1.85 m overall. The 42 unused vertices of the model's fixed string were left out: the game draws its own string (`Bow` component) and bends the limbs with it.
- Textures: the three KTX2 maps were decoded to 1024² PNGs with `basisu -unpack`.
  - `Bow_BaseColor.png`: the base colour map.
  - `Bow_Normal.png`: the normal map, OpenGL convention as in glTF.
  - `Bow_MetallicSmoothness.png`: Unity's metallic/smoothness map, built from glTF metallic-roughness (R = metal, from glTF B; A = 1 − roughness, from glTF G).
- No skin and no animation.

The arrow and the quiver are built in code (`WeaponsBuilder`).
