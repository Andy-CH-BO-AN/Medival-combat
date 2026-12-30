# Mounts

Converted with `.ai/skills/import-glb-assets/scripts/mount_to_fbx.py` (three levels of detail in
one FBX, a Generic rig, textures as PNG) from the project owner's SagaBurst project.

| Mount | Model | Animation |
| --- | --- | --- |
| Horse | "[Horse](https://sketchfab.com/3d-models/horse-d9af6902210645d995e37ba4319957b6)" by MAXDESIGN-3D, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Mane and tail from [Blend Swap 28627](https://blendswap.com/blend/28627) by fdoss001, CC0. Saddle from [Blend Swap 17172](https://blendswap.com/blend/17172) by Tarnyloo, [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). | Made for SagaBurst, after CC0 reference motion by Quaternius |
| Armoured horse | Made by the project owner with Meshy | As the horse |
| Holy warhorse | Made by the project owner with [Meshy](https://www.meshy.ai) ("Armored Warhorse Textured"), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Source FBX SHA-256 `4662c0cff076bca2bebeeb3f3a53da1c14f38d2cdc747f673cb1c02138a69a96` | As the horse |
| Black, white and orange cat, serval, caracal, snow leopard | Made by the project owner with Meshy | Standing, walk, trot and gallop from the tiger below; hit and death made for SagaBurst |
| Corgi | Made by the project owner with [Meshy](https://www.meshy.ai) (free plan), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | As the cats |

The holy warhorse came without bones. It has the skeleton and clips of the other two horses, with the
joints moved to where this body has them; its feet were set back on the ground they stood on, the fore
feet lift less high (its elbows are lower), and when it is hit all four stay down. Scaled to 2.29 m at
the ears; 10,000 triangles as in the source, 6,400 and 3,400 further away, there without what the
plates hide.

The tiger: "[Siberian Tiger - Rigged, Animated, Fur (Amur)](https://sketchfab.com/3d-models/siberian-tiger-rigged-animated-fur-amur-860f119b7a9f485096136789eedee908)"
by [Animal Animator](https://animalanimator.com), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
Only its movement is used, carried over to each animal's own bones and proportions by
`four_leg_gaits.py`; the tiger itself is not in this project.

Changed from the originals: joined into one rig, lighter levels of detail, faces that pointed
inwards turned round, the tail moved up to the body, the saddle held by the back alone, falls brought
down to the ground, textures
baked and made smaller.
