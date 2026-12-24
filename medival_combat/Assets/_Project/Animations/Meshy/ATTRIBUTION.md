# Meshy animations

## Two-handed axe attack

- **Clip:** `Melee_2H_Axe_Attack` in `Meshy_2H_Axe_Attack.fbx`, 2.83 s, skeleton only (no mesh, no textures).
- **Weapon path:** `Meshy_2H_Axe_Attack.haft.json`, baked from the same take: where the haft, fists, elbows and pelvis are at each frame (read by `BodySwingTrack`).
- **Made by:** the repository owner, with [Meshy](https://www.meshy.ai/) (their "Attack" take), for SagaBurst-3D-Game.
- **Taken from:** SagaBurst-3D-Game commit `e29e6a46`, `public/models/characters/v2/roman/lod0.glb`, clip `axeAttack2H`: the full take, before SagaBurst cut it to its 0.48 s strike. SagaBurst had already fitted the arms to the haft (right hand near the head, left at the butt). Its records name the source as "Meshy", unlike some other clips in the same file, none of which is used here.
- **Changed here:** only the 21 body bones are kept; the rest pose is turned from an A to a T pose, for Unity's Humanoid avatar; baked at 60 fps. The clip's motion is unchanged; the weapon path is lightly smoothed.
- **Made again with** `scripts/meshy-axe/` (Blender 5, see the head of each script).

## Unarmed punch

- **Clip:** `Melee_Unarmed_Punch` in `Meshy_Punch.fbx`, 0.80 s, skeleton only (no mesh, no textures).
- **Made by:** the repository owner, with [Meshy](https://www.meshy.ai/) (`Punch_Combo_1` on `Meshy_AI_Byzantine_Warrior_Rigged_20261106_animated_mixamo_All_animation.glb`), for SagaBurst-3D-Game.
- **Taken from:** SagaBurst-3D-Game `public/models/characters/v2/byzantine-cataphract-t5/lod0.glb` (SHA-256 `d9053b6ded3dd62ae1df63dc2aed3d5157048a2117ab4eef5425811c7a6bcdf8`), clip `punchCombo` (source `Punch_Combo_1`, owner-supplied Meshy animation; none of the Kevin Iglesias / Quaternius clips in that file are used).
- **Changed here:** only the 22 body bones are kept (`hips` through `upper_chest`, head, arms and legs); the arm rest pose is turned into a T pose for Unity's Humanoid avatar; the first boxing-guard-to-left-jab strike (0.167–0.667 s) is extracted at 60 fps with a 0.30 s smooth recovery back to the boxing guard; Unity mirrors the clip for the right punch.
- **Made again with** `scripts/meshy-punch/export_clip.py` (Blender 5).
