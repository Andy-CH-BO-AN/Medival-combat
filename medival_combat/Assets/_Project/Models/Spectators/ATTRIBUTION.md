# Spectators

`Spectators.txt` holds the seated and standing figures that fill the stands of the colosseum, each at three levels of detail. `scripts/gen-spectators.py` makes it from characters that are already in this project; it holds no texture and no animation.

| Figures | Made from | Licence |
| --- | --- | --- |
| `m-…` and `w-…` | `VillagerMan` and `VillagerWoman` by **Leonardo Carvalho** ([sketchfab.com/livrosparacriancas](https://sketchfab.com/livrosparacriancas)): [.Fuse Civilian 2](https://sketchfab.com/3d-models/fuse-civilian-2-671bd73d045f47b4952fe2899772e124) and [.Fuse Woman 1](https://sketchfab.com/3d-models/fuse-woman-1-c6436897da494b4e8e1f8188aea620c6) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `s-…` | `RomanStatesman`, generated with Meshy AI | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

Changes: bent into new poses with bone rotations made for this project, remeshed and thinned to at most 1,100 triangles, and the colours of the textures moved into the points. `../Characters/Villagers/ATTRIBUTION.md` and `../Characters/Soldiers/ATTRIBUTION.md` describe the characters themselves.

# People in the streets

`StreetFolk.bytes` and `T_StreetFolk_BaseColor.png` hold the people of the Roman city round the arena, each in a few recorded movements and at three levels of detail. `scripts/gen-street-folk.py` makes them from characters that are already in this project, with movements posed for this project.

| Figures | Made from | Licence |
| --- | --- | --- |
| Women | `VillagerWoman` by **Leonardo Carvalho**, as above | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| Men, statesmen, guards, gladiators | `RomanSoldierA`, `RomanStatesman` and `RomanInfantry`, generated with Meshy AI, see `../Characters/Soldiers/ATTRIBUTION.md` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| Horses | `Horse` by **MAXDESIGN-3D** and others, see `../Mounts/ATTRIBUTION.md` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

Changes: thinned, their textures shrunk into one shared picture, and the movements stored as positions of points.
