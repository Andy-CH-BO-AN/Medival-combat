# Arming sword

- **Source:** SagaBurst-3D-Game, `public/models/weapons/t5/sword.glb` (same owner as this repository).
- **Origin:** [Paladin Longsword [Free Download]](https://sketchfab.com/3d-models/paladin-longsword-free-download-7baa85e6e5d74526b2dd461d15f2b4ea) by [Efarys](https://sketchfab.com/Efarys), licensed under [Creative Commons Attribution-ShareAlike 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Source file `paladin_longsword_free_download.glb`, SHA-256 `4575d1edabaa30b768329e76546e44e54c9a4da6a80a3e6429ab127c6cee034b`.
- **Use here:** the one-handed sword (the default weapon). The files in this folder are a modified version and **stay under CC BY-SA 4.0**; this does not extend to the rest of the repository.

## Changes
- `ArmingSword.obj`: all 3,544 triangles, UVs and normals of the four source meshes, joined into one and scaled uniformly to 1.13 m (0.93 m from the hand grip, at the origin, to the tip), blade along +Y.
- Textures: the KTX2 (ETC1S) maps were decoded to PNG with `basisu` and written as `ArmingSword_BaseColor.png`, `ArmingSword_Normal.png` (OpenGL convention) and `ArmingSword_MetallicSmoothness.png` (R = metal, from glTF B; A = 1 − roughness, from glTF G). The four materials share one atlas (2 × 2 tiles of 512²).
- No skin and no animation. Converted with the scripts in `.ai/skills/import-glb-assets/scripts/`.
