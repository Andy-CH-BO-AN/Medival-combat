# Villagers

Two characters by **Leonardo Carvalho** ([sketchfab.com/livrosparacriancas](https://sketchfab.com/livrosparacriancas)), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

| Folder | Original | Source GLB SHA-256 |
| --- | --- | --- |
| `VillagerMan` | [.Fuse Civilian 2](https://sketchfab.com/3d-models/fuse-civilian-2-671bd73d045f47b4952fe2899772e124) | `6a0b8829d65f0193ffa0eac9e04326bc2b956aab623cded15abf274cbe6afb9c` |
| `VillagerWoman` | [.Fuse Woman 1](https://sketchfab.com/3d-models/fuse-woman-1-c6436897da494b4e8e1f8188aea620c6) | `3351bcbc3c6674616f911d2244d2f85f31116b82c72aeec2292b2c0f5af12bd9` |

## Changes

- The specular/glossiness materials were converted to metallic/roughness, and each character's textures were packed into one set: `_BaseColor`, `_Normal`, `_MetallicSmoothness`.
- `<Name>.fbx` holds the armature and the skinned body only. The Mixamo clip in the woman's file was left out; no animation from these files is in this repository.
- The woman was given long wool sleeves and a long skirt for the winter, made for this project from her own arms and hem, and her hair was recoloured. The skin they cover was removed.
- `_BaseColorB` is a second set of clothing colours for each.
- Unity imports both as Humanoid; the builder is `Scripts/Editor/VikingTownBuilder.cs` (PR #59).
