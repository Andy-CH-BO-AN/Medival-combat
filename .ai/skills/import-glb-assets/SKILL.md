---
name: import-glb-assets
description: Use when bringing a GLB/glTF model or animation into the Medival-combat Unity project (a weapon, shield, character, mount or animation clip, for example from SagaBurst or Meshy; "把這個 glb 搬進來", "加新角色", "加新武器", "加新坐騎", "接這段動畫"). Covers the licence check, conversion scripts, Humanoid setup, rigs without fingers or with bad arm proportions, builders, and avoiding noisy diffs.
---

# Import GLB assets (Medival-combat)

Unity gets FBX (characters, clips) or OBJ (props) plus PNG textures, never the GLB. The converters
are in `scripts/` next to this file; each prints its options with its head comment. For hands,
grips and wrists that look wrong afterwards, use the `fix-hand-animation` skill.

## 1. Licence first

The repository is **public**: a file in it is redistributed. Check before converting.

- Find who made the model, the textures **and each animation clip**. One GLB often mixes several
  licences. Look for an `ATTRIBUTION.md` or `manifest.json` beside it, and in git history.
- Usable: CC0; CC BY / CC BY-SA with credit; the owner's own work (own Meshy generations).
- Not usable here even if the game may ship them: Unity Asset Store, Kevin Iglesias and CGTrader
  files. This includes meshes and clips *derived* from them. An earlier version of the file, from
  before such a part was added, may be clean: `git log -- <file>`.
- Take only the model from a character GLB; the converter drops its clips.
- Look at the texture too. A recognisable emblem from a film or a game is a problem whatever the
  licence of the mesh says.
- No stated source: leave it out and tell the user which file and why. If the user says that they made
  it, look at the file before taking it: node, material and image names, the exporter and a render show
  whether that fits. Ask about the ones that do not.

Write the result in the folder's `ATTRIBUTION.md`: source, SHA-256 of the source file, author,
licence with link, everything that was changed, everything that was left out.

## 2. Convert

Work in a temp folder; the source is read-only. Blender runs without a window:
`BLENDER=/Applications/Blender.app/Contents/MacOS/Blender`.

```bash
# KTX2 textures to PNG; drops the clips. Needs `basisu` for KTX2.
python3 -I scripts/glb_to_png_textures.py IN.glb png/NAME.glb work/NAME

# weapon or shield
$BLENDER -b --factory-startup -P scripts/prop_to_obj.py -- png/NAME.glb OUT NAME --length 1.0 --grip 0.12
$BLENDER -b --factory-startup -P scripts/prop_to_obj.py -- png/NAME.glb OUT NAME --height 0.9 --shield

# character, with a picture sheet to check by eye
$BLENDER -b --factory-startup -P scripts/character_to_fbx.py -- png/NAME.glb OUT NAME --head 1.58 --sheet sheets

# animal to ride, three levels of detail and its clips; keep the clips in step one
python3 -I scripts/glb_to_png_textures.py --keep-animations IN.glb png/NAME.glb work/NAME
$BLENDER -b --factory-startup -P scripts/mount_to_fbx.py -- png/NAME.glb OUT NAME --lod0 BODY,SADDLE \
  --lod1 … --lod2 … --clips idle,walk,trot,gallop,hit,death --fall death --sheet sheets
```

Run at most two Blender or Unity processes at once on a 16 GB machine.

**Check that the FBX was really written** (time and size) before testing in Unity. When the script
fails half way, the old file stays and the test measures the old model.

### Props

- Origin = grip, +Z along the weapon, +Y = edge and knuckles. Unity's OBJ import mirrors X, so a
  one-sided blade can come out turned: `--turn`.
- A haft thicker than a hand can close round: `--shaft`, `--shaft-end`.
- A bow: `--bow-tips`, `--bow-string` and `--drop` its string. The converter lets the limbs out to the
  string distance the game uses and prints the tips for the prefab (`WeaponsBuilder.BuildHuntingBow`).
- Read the start and end of the blade from the printed widths; they set the hit points.

### Characters

- **Scale by the head joint** (`--head`), not by the top of the mesh: helmets and crests differ.
  Ordinary men 1.58 m, big ones 1.64 m.
- **Look at the arm the script prints.** Shoulder to wrist at least about 0.50 m, forearm 45–52 %
  of it. Generated rigs often have the elbow in the wrong place. It looks fine standing and breaks
  every two-handed pose. Fix the model with `--arm` and `--forearm`, not the runtime code.
- **Specular/glossiness materials** (many Sketchfab files; Blender shows them grey): run
  `python3 -I scripts/spec_gloss_to_metal_rough.py IN.glb OUT.glb` first.
- **More than four textures:** `character_to_fbx.py --quadrants A B C` gives those three materials a
  quarter of the atlas each and packs up to four more in the last one. `--cutout HAIR` keeps the alpha of hair cards.
- **No finger bones:** `finger_rig.py` finds the fingers in the mesh and adds them. Check both hands
  in the sheet, open and bent. The thumb must start inside the palm near the wrist, or it looks cut off.
- **Hands too coarse to close** (100 to 300 faces, each finger one long prism): they look fine open and
  break into shards round a handle, whatever the weights. `replace_hands.py` puts the hands of
  `RomanSoldierA` in their place, in the character's own skin colour and inside its own cuffs. Then run
  `add_backs.py`, and look at them closed, from both sides and in first person. Skin through the cuff:
  lower `--fit`; too small beside the arm: raise `--size`.
- **Sleeves that are loose pieces under a cloak** stick out when the arm moves: `--tuck-sleeves`.
- **Props or parts by others in the mesh:** `--drop NAME`.
- **Pale patches on armour or cloth that are not in the texture:** the inner skin of the shell comes
  through the outer one in a pose, and drawn from both sides its back is lit the wrong way round.
  Soldiers are therefore drawn from the front only, and a single sheet would then be a hole. Run
  `scripts/add_backs.py -- NAME.fbx` on every new character; with a cloak of loose strips that still
  tears open in motion, add `--all`. Check it in poses, not only at rest.

### Mounts

- **Clips of another animal:** `--gaits DONOR.glb:walk=…,trot=…` puts them on this skeleton
  (`four_leg_gaits.py`): paws follow the donor's path scaled to these legs, by IK. `--supple` is how
  much of the back's bending to keep. The script prints the ground speed each gait is made for; put
  those into the recipe, or the feet slide.
- **Blend gaits over a short range of speeds.** Half a walk mixed with half a trot sets each foot
  down twice. `MountFeedbackTests` counts the footfalls in a stride.
- **Harness made for another pose** floats or sinks in when the back bends: `--stiff` ties a saddle to
  the back's bones, `--cling` lets straps follow the skin beside them.
- **A saddle made for a wider back** stands off the spine: `--fit MESH,MESH` (`saddle_fit.py`) wraps
  the harness onto this back in every level of detail, `--girth FORWARD,WIDTH` adds a girth. Then
  move the rider's `foot` in the recipe to where the stirrups went. Look at it without a rider, from
  the side, above and below; with one on top the gap is hidden.
- **A fall made for another build** ends in the air or in the ground: `--fall`. Photograph the dead
  animal level with the ground; from above it looks fine.
- **Inside-out meshes** look right in viewers that draw both sides; the script turns them and says so.
- Then a recipe in `MountsBuilder` (at the end: the menu saves the number): seat, stirrups, zones by
  bone, the last bone of each leg for the footfalls, speeds. The seat is right when hips, knees and
  boots look right from both sides with a sword, a great axe and a bow, standing and at a gallop.

### Animation clips

- Export the skeleton only: no mesh, no textures, only the body bones.
- Turn the rest pose from A to T before the export. Unity's Humanoid measures every angle from it.
- Take the full take. A clip cut down to its strike has no windup or recovery to blend with.
- A clip that swings a weapon needs the weapon's path too: bake haft, fists, elbows and pelvis per
  frame into a `.haft.json` next to the FBX (`BodySwingTrack` reads it), so that the visible weapon
  is also what hits. `scripts/meshy-axe/` at the repo root is the worked example.

## 3. Bring it into Unity

Assets are made by editor code in `Assets/_Project/Scripts/Editor/`, not by hand.

| What | Where |
| --- | --- |
| Character | files in `Models/Characters/Soldiers/<Name>/`, one line in `SoldiersBuilder.Roster` (**at the end**: the menu saves the index) |
| Weapon, shield | files in `Models/Weapons/<Name>/`, its definition in the arena builder, then the weapon catalogue |
| Mount | files in `Models/Mounts/<Name>/`, a recipe in `MountsBuilder`, then `MountsBuilder.BuildAll` |
| Clip | `SoldierAnimationBuilder`: a bone map for its rig, a state in the controller, `Loops` if it repeats |

Things that go wrong:

- **Arms that hang in the rest pose** (more than 35° below level) need a real T-pose skeleton in the
  avatar; `SoldiersBuilder.TPose` makes it.
- **Legs apart and toes out in the rest pose** make a body run duck-footed: Humanoid adds the avatar's
  own turn to every step. `SoldiersBuilder.StraightenLegs` makes the avatar's legs straight;
  `SoldierBody.StandAtEase` gives the modelled stance back while he stands.
- **Bones changed and the FBX was converted again:** the avatar in the `.meta` still has the old
  skeleton. Reset `humanDescription.human` and `.skeleton`, import again, and check that
  `avatar.isValid && avatar.isHuman` for every character. A skeleton that `SoldiersBuilder.TPose` made
  is lost that way: if only the fingers changed, put just their new positions and rotations into it.
- **A new default for a serialized field** does not reach existing assets, and definitions are only
  created when missing (`LoadOrCreate`). Change the asset as well.
- **Rebuilding prefabs and scenes rewrites every file ID**, which buries the change in the diff. For
  a small change write a temporary editor method, run it with `-executeMethod`, delete it and its
  `.meta`, and commit only the lines that matter. Restore files that changed only by noise.
- Files added from outside have no `.meta` until Unity has imported them. Run the editor once in
  batch mode and commit each `.meta` with its asset.

## 4. Check

1. Tests: `python3 .ai/skills/fix-hand-animation/scripts/muted_unity.py test <suites>`, with only the
   suites for what you imported (section 7 of `medival_combat/Assets/_Project/Tests/AGENTS.md`). For
   a character: `SoldierBodyTests SoldierMotionTests BowTests FirstPersonBodyTests
   AnimationStudioTests`. They go over the whole roster, so a new character is covered once
   it is in the list.
2. Measure: `… muted_unity.py capture …/photos/wrists.cs`.
3. Look: `photos/hands.cs`, `photos/bodies.cs` and `photos/first_person.cs`. Zoom in on both hands.
   Passing numbers do not mean that it looks right.
4. Update `ATTRIBUTION.md` and `docs/architecture/assets.md`, then follow `git-change-conventions`. Models and
   textures go through Git LFS.
