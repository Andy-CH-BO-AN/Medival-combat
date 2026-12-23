# Paladin shield

- **Source:** SagaBurst-3D-Game, `public/models/weapons/paladin/shield.glb` (same owner as this repository).
- **Origin:** [Paladin Shield [Free Download]](https://sketchfab.com/3d-models/paladin-shield-free-download-0ae0f62030ad48d88364b327b7cd3fc3) by [Efarys](https://sketchfab.com/Efarys), licensed under [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/). Source file `paladin_shield_free_download.glb`, SHA-256 `23b1d47d99a06548ec9c33960b575a4f988790a30e77ae2819dd9add2be99fdf`. SagaBurst had already removed its strap and grip parts.
- **Use here:** the repository owner asked for SagaBurst's weapons in this game.

## Changes
- `PaladinShield.obj`: the original 3,168 triangles of both meshes, joined into one, UVs and normals, scaled uniformly to 0.95 m tall, face towards +Z, with the hand grip at the origin.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `PaladinShield_BaseColor.png`, `PaladinShield_Normal.png` (OpenGL convention) and `PaladinShield_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G). The two materials share one atlas.
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
