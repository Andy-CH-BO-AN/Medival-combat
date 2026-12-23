# Viking town textures

From [Poly Haven](https://polyhaven.com), licensed **CC0** (public domain, no attribution required; listed here for reference).

| Folder | Poly Haven asset | Changes |
| --- | --- | --- |
| Snow | snow_02 | brightened to fresh snow with a hint of blue |
| Track | mud_forest, snow_03 | the mud darkened, with the trampled snow left on it in patches; the normal map is snow_03's |
| Planks | weathered_planks | none |
| Wood | wood_planks_grey | none |
| Shingle | thatch_roof_angled | none |
| Thatch | reed_roof_04 | none |
| Pebbles | ganges_river_pebbles | none |
| Rock | rock_face_03 | most of the colour taken out |
| Bark | pine_bark | none |

Each folder holds `T_<Name>_BaseColor.jpg` (Poly Haven diffuse), `T_<Name>_Normal.jpg` (OpenGL normal, `nor_gl`) and, except for Snow and Track, `T_<Name>_MetallicSmoothness.png` (metallic 0 in RGB, smoothness = 1 - roughness in alpha). All were resized to 1K or 2K.

`Conifer/T_Conifer_Branch.png` (the snow-laden spruce branch) is original art drawn for this project by `scripts/gen-spruce-branch.py`; it falls under the project's own licence.
