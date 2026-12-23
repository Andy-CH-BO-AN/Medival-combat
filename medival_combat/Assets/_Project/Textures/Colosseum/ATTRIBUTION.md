# Colosseum textures

All from [Poly Haven](https://polyhaven.com), licensed **CC0** (public domain, no attribution required; listed here for reference).

| Folder | Poly Haven asset | Resolution | Real size | Changes |
| --- | --- | --- | --- | --- |
| Sand | dense_sand | 2K | 1.8 m | roughness packed into the smoothness map |
| Stone | rough_concrete | 2K | 1.23 m | roughness packed into the smoothness map |
| Linen | rough_linen | 1K | 0.27 m | albedo converted to greyscale (the material tints it); roughness packed |
| Grass | grass_ground | 1K | 2.51 m | roughness packed into the smoothness map |
| Marble | marble_01 | 2K | 1.5 m | albedo converted to greyscale (the material tints it white); roughness packed |

Each folder holds `T_<Name>_BaseColor.jpg` (Poly Haven diffuse), `T_<Name>_Normal.jpg` (Poly Haven OpenGL normal, `nor_gl`) and `T_<Name>_MetallicSmoothness.png` (URP Lit metallic/smoothness map: metallic 0 in RGB, smoothness = 1 - Poly Haven roughness in alpha).

## Crowd and sand marks

`Crowd/T_Crowd_Atlas.png` (the seated spectators) and `../Marks/T_Blood_Atlas.png` and `../Marks/T_Footprint.png` (blood and footprints on the sand) are original art drawn for this project by `scripts/gen-arena-sprites.py`; they fall under the project's own licence.
