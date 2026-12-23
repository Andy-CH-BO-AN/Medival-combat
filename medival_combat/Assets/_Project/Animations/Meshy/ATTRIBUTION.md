# Meshy two-handed axe attack

- **Clip:** `Melee_2H_Axe_Attack` in `Meshy_2H_Axe_Attack.fbx`, 2.83 s, skeleton only (no mesh, no textures).
- **Weapon path:** `Meshy_2H_Axe_Attack.haft.json`, baked from the same take: where the haft, fists, elbows and pelvis are at each frame (read by `BodySwingTrack`).
- **Made by:** the repository owner, with [Meshy](https://www.meshy.ai/) (their "Attack" take), for SagaBurst-3D-Game.
- **Taken from:** SagaBurst-3D-Game commit `e29e6a46`, `public/models/characters/v2/roman/lod0.glb`, clip `axeAttack2H`: the full take, before SagaBurst cut it to its 0.48 s strike. SagaBurst had already fitted the arms to the haft (right hand near the head, left at the butt). Its records name the source as "Meshy", unlike some other clips in the same file, none of which is used here.
- **Changed here:** only the 21 body bones are kept; the rest pose is turned from an A to a T pose, for Unity's Humanoid avatar; baked at 60 fps. The clip's motion is unchanged; the weapon path is lightly smoothed.
- **Made again with** `scripts/meshy-axe/` (Blender 5, see the head of each script).
