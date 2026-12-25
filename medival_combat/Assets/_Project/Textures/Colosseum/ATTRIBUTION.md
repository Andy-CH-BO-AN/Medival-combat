# Colosseum textures

## Poly Haven

From [Poly Haven](https://polyhaven.com), licensed **CC0** (public domain, no attribution required; listed here for reference).

| Folder | Poly Haven asset | Resolution | Real size | Changes |
| --- | --- | --- | --- | --- |
| Sand | dense_sand | 2K | 1.8 m | roughness packed into the smoothness map |
| Stone | rough_concrete | 2K | 1.23 m | roughness packed into the smoothness map |
| Linen | rough_linen | 1K | 0.27 m | albedo converted to greyscale (the material tints it); roughness packed |
| Grass | grass_ground | 1K | 2.51 m | roughness packed into the smoothness map |
| Marble | marble_01 | 2K | 1.5 m | albedo converted to greyscale (the material tints it white); roughness packed |

Each folder holds `T_<Name>_BaseColor.jpg` (Poly Haven diffuse), `T_<Name>_Normal.jpg` (Poly Haven OpenGL normal, `nor_gl`) and `T_<Name>_MetallicSmoothness.png` (URP Lit metallic/smoothness map: metallic 0 in RGB, smoothness = 1 - Poly Haven roughness in alpha).

The stonework no longer uses `Stone` and `Marble` (concrete, and a small marble tile that repeated); they are kept for now.

## Roman stonework

Original art drawn for this project by `scripts/gen-roman-stone.py`, from noise only, with no photograph or third-party picture in it. It falls under the project's own licence.

| Folder | What | Real size |
| --- | --- | --- |
| Ashlar | squared travertine blocks in courses of 0.6 m: walls | 2.4 m |
| Travertine | the same stone in long slabs: benches, copings, paving | 3.2 m |
| Veined | white marble with grey veins: columns, panels, the Imperial box | 2 m |
| Brick | thin Roman bricks in thick mortar: vaults and passages | 1.2 m |
| Stucco | limewashed plaster, cracked and fallen off in places: the city's houses | 5.4 m |
| Basalt | many-cornered paving stones: the city's streets | 3.2 m |

## Crowd and sand marks

`Crowd/T_Crowd_Atlas.png` (the earlier spectators, no longer used) and `../Marks/T_Blood_Atlas.png` and `../Marks/T_Footprint.png` (blood and footprints on the sand) are original art drawn for this project by `scripts/gen-arena-sprites.py`; they fall under the project's own licence.
