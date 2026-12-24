# Livestock

Realistic farm animals converted from Sketchfab GLB files into Unity-ready Generic-rigged FBX models with three levels of detail (`LOD0`, `LOD1`, `LOD2`) and PNG textures for the medieval town pastures.

| Animal | Original | Author | Source GLB SHA-256 | Licence |
| --- | --- | --- | --- | --- |
| `Cow` | [Farm Cow Animated Dairy cattle](https://sketchfab.com/3d-models/farm-cow-animated-dairy-cattle-0e780cb5ab6d457198ded7d4e191a03e) | [Rukh3D](https://sketchfab.com/rukh3d) | `d00bf0a2367bccc513aca2004ef3334d79afd7f5f060f5c10fdcbd2be4d02ba6` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `Sheep` | [Sheep](https://sketchfab.com/3d-models/sheep-08b05ae799d947f1a68c49b2d661eb53) (animation added to "Nz Inbred Sheep" by MightyGangsta13, [skfb.ly/oMADr](https://skfb.ly/oMADr)) | [kenchoo](https://sketchfab.com/kenchoo) / MightyGangsta13 | `6e5ae8e3fd808010d5b8e56749e8a731f60d61a34b40aaf1ab44827c9a57696c` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

## Changes

- **Cow (`Cow/Cow.fbx`)**:
  - Scaled uniformly to real-world height (1.48 m tall, 2.50 m long, 0.70 m wide) with feet at y = 0 and nose facing +Z in Unity.
  - Joined body and eyes into one skinned mesh per LOD (`Cow_LOD0` 9,546 tris, `Cow_LOD1` 3,817 tris, `Cow_LOD2` 1,431 tris).
  - Kept the two idle clips (`idle1`, `idle2`, baked at 30 fps); left out `Attack1`, `Attack2`, `Death` and the importer's helper `Icosphere`.
  - Extracted base-colour textures to `Cow_body_BaseColor.png` and `Cow_eyes_BaseColor.png`; non-metallic URP Lit hide material (replaced glTF's default metallic factor).
- **Sheep (`Sheep/Sheep.fbx`)**:
  - Scaled uniformly to real-world height (0.92 m tall, 1.24 m long, 0.37 m wide) with feet at y = 0 and nose facing +Z in Unity.
  - Generated three skinned levels of detail (`Sheep_LOD0`, `Sheep_LOD1`, `Sheep_LOD2`).
  - Baked the skeletal `Animation` clip as `idle` at 30 fps; removed blendshape morphs and the importer's helper `Icosphere`.
  - Extracted `Sheep_body_BaseColor.png`, `Sheep_body_Normal.png` (OpenGL normal map), and packed `Sheep_body_MetallicSmoothness.png` (R = metallic from glTF B, A = 1 − roughness from glTF G).
