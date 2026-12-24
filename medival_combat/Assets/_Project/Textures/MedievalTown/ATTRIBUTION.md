# Medieval Town textures

All from [Poly Haven](https://polyhaven.com), licensed **CC0** (public domain, no attribution required; listed here for reference).

| Folder | Poly Haven asset | Resolution | Real size | Changes |
| --- | --- | --- | --- | --- |
| Dirt | dirt_floor | 2K | 2.07 m | roughness packed into the smoothness map |
| Wood | weathered_brown_planks | 2K | 1.80 m | turned 90° so the grain runs along V; roughness packed into the smoothness map |
| Bark | bark_brown_02 | 1K | 1.00 m | roughness packed into the smoothness map |
| Plaster | beige_wall_001 | 2K | 3.00 m | roughness packed into the smoothness map |
| RoofTile | clay_roof_tiles_02 | 2K | 2.50 m | roughness packed into the smoothness map |
| Thatch | reed_roof_04 | 2K | 2.50 m | ridge band cropped away and the edge blended to tile; roughness packed into the smoothness map |
| StoneWall | medieval_blocks_03 | 2K | 2.00 m | roughness packed into the smoothness map |
| RoofSlate | roof_slates_03 | 1K | 3.00 m | ridge band cropped away and the edge blended to tile; roughness packed into the smoothness map |
| Beam | wood_planks_grey | 1K | 1.60 m | roughness packed into the smoothness map |
| Rock | rock_face_03 | 2K | 2.20 m | most of the colour taken out; roughness packed into the smoothness map |

Each folder holds `T_<Name>_BaseColor.jpg` (Poly Haven diffuse), `T_<Name>_Normal.jpg` (Poly Haven OpenGL normal, `nor_gl`) and `T_<Name>_MetallicSmoothness.png` (URP Lit metallic/smoothness map: metallic 0 in RGB, smoothness = 1 − Poly Haven roughness in alpha).

Grass, linen canvas and the HDRI sky are shared from `../Colosseum/` and `../Sky/`.

## Water & Foliage

Procedural art made for this project, under the project's own licence:

- `Water/T_Water_Normal.png`: tileable river ripple normal map.
- `Foliage/T_Town_Leaves.png`: 2 × 2 atlas of leaf sprays, drawn by `scripts/gen-town-leaves.py`.
- `Foliage/T_Town_Spruce.png`: green spruce branch of the fortress, drawn by `scripts/gen-spruce-branch.py --bare`.
- `Foliage/T_Town_Tufts.png`: grass tufts for the distance, from `scripts/gen-field-textures.py` in PR #54.
