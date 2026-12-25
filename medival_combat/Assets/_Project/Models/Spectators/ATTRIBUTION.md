# Spectators

`Spectators.txt` holds the seated and standing figures that fill the stands of the colosseum, each at three levels of detail. `scripts/gen-street-folk.py` makes it from characters that are already in this project; it holds no texture and no animation.

They are the same people as those in the streets, below, bent into new poses with bone rotations made for this project, remeshed and thinned to at most 1,100 triangles, with the colours of the textures moved into the points.

# People in the streets

`StreetFolk.bytes`, `T_StreetFolk_BaseColor.jpg` and `T_StreetFolk_Normal.png` hold the people of the Roman city round the arena and those near the player in its stands: whole models with the movements of their bones, and the same movements recorded at three levels of detail. `scripts/gen-street-folk.py` makes them from characters that are already in this project, with movements posed for this project.

| Figures | Made from | Licence |
| --- | --- | --- |
| Women | `VillagerWoman` by **Leonardo Carvalho** ([sketchfab.com/livrosparacriancas](https://sketchfab.com/livrosparacriancas)): [.Fuse Woman 1](https://sketchfab.com/3d-models/fuse-woman-1-c6436897da494b4e8e1f8188aea620c6) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| Men, statesmen, guards, gladiators | `RomanSoldierA`, `RomanStatesman` and `RomanInfantry`, generated with Meshy AI, see `../Characters/Soldiers/ATTRIBUTION.md` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| Horses | `Horse` by **MAXDESIGN-3D** and others, see `../Mounts/ATTRIBUTION.md` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

Changes: the men have the statesman's head on the soldier's tunic, the woman's shirt was smoothed into a plain dress; cloth lost its colour so that it can be dyed; the textures went into one shared picture; thinned for the levels seen from afar. `../Characters/Villagers/ATTRIBUTION.md` and `../Characters/Soldiers/ATTRIBUTION.md` describe the characters themselves.
