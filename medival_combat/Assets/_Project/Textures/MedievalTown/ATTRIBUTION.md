# Medieval Town textures

All from [Poly Haven](https://polyhaven.com), licensed **CC0** (public domain, no attribution required; listed here for reference).

| Folder | Poly Haven asset | Resolution | Real size | Changes |
| --- | --- | --- | --- | --- |
| Dirt | dirt_floor | 2K | 2.07 m | roughness packed into the smoothness map |
| Wood | weathered_brown_planks | 2K | 1.80 m | roughness packed into the smoothness map |
| Bark | bark_brown_02 | 1K | 1.00 m | roughness packed into the smoothness map |
| Plaster | beige_wall_001 | 2K | 3.00 m | roughness packed into the smoothness map |
| RoofTile | clay_roof_tiles_02 | 2K | 2.50 m | roughness packed into the smoothness map |
| Thatch | reed_roof_04 | 2K | 2.50 m | roughness packed into the smoothness map |
| StoneWall | medieval_blocks_03 | 2K | 2.00 m | roughness packed into the smoothness map |
| RoofSlate | roof_slates_03 | 1K | 3.00 m | roughness packed into the smoothness map |

Each folder holds `T_<Name>_BaseColor.jpg` (Poly Haven diffuse), `T_<Name>_Normal.jpg` (Poly Haven OpenGL normal, `nor_gl`) and `T_<Name>_MetallicSmoothness.png` (URP Lit metallic/smoothness map: metallic 0 in RGB, smoothness = 1 − Poly Haven roughness in alpha).

Grass, linen canvas and the HDRI sky are shared from `../Colosseum/` and `../Sky/`.

## Water & Foliage

`Water/T_Water_Normal.png` (tileable river ripple normal map) and `Foliage/T_Town_Leaves.png` (2 × 2 painted oak leaf-spray atlas, after `scripts/gen-field-textures.py` from PR #54) are procedural art generated for this project; they fall under the project's own licence.
