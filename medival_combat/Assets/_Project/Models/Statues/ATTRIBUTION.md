# Arena statues: sources and terms

The two statue meshes are static, re-posed derivatives of character models from the
owner's SagaBurst project (`public/models/characters/v2/`, LOD1):

| File | Source model | Pose |
| --- | --- | --- |
| `Statue_Orator.obj` | `roman-hero-t5` (Masked Roman) | right arm raised in address (adlocutio), head turned |
| `Statue_Legionary.obj` | `roman` (Ordinary Roman Infantry) | standing at rest, head turned |

- **Mesh rights.** The meshes are user-supplied Meshy models. Their rights follow the owner's
  Meshy account and service terms; see each source folder's `ATTRIBUTION.md` in SagaBurst.
  No CC0 or blanket licence is claimed.
- **What was kept.** Only geometry and normals. The textures, UVs, materials, skin, skeleton
  and every animation clip were removed.
- **Licensed animations stay out.** The source GLBs embed Kevin Iglesias animations under the
  Unity Asset Store EULA, so they are not in this repository.
- **How they were made.** In Blender 5.2, the textures and animations were stripped, the
  skeleton was posed with our own bone rotations, and the armature was applied. The mesh was
  then grounded at the origin and exported as OBJ (forward -Z, up Y).
  Later the seams were sewn up, the surface subdivided once and thinned again to as many triangles as before,
  with smooth normals: as a gilded giant beside the arena the old ones showed every facet.
- **In the game.** The arena gives them a marble material (`M_Marble`), the city also bronze and gold.
