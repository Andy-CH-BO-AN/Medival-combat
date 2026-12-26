---
name: fix-hand-animation
description: Use when hands, grips, wrists, elbows or arms look wrong on a soldier in the Medival-combat Unity project, in first or third person (twisted "麻花捲" wrist, thumb cut off or sticking out, noodle fingers, reversed grip, elbow beside the head, hand off the weapon, clipping), or before calling any animation or character change done. Covers close-up captures, measuring, finding the cause, and running tests on muted copies.
---

# Fix hand and arm animation (Medival-combat)

The hands are placed by code (`SoldierBody`), after the Animator: the weapon goes where the fight
needs it, the arms reach for it, the fingers close until they touch. So a wrong-looking hand is
rarely a bad clip. It is a wrong model, a wrong rest pose, or a target no arm can reach.

## The loop

1. **See it.** Take close-ups before changing anything, so there is a "before".
2. **Measure it** per frame.
3. **Compare** a character that fails with one that passes, same weapon, same swing.
4. **Fix the cause**, in the model if the model is wrong.
5. **Look again** at every character and weapon, then run the related test suites.
6. **Remove every attempt that did not help.** Say plainly when a guess was wrong.

## Tools

In `scripts/`. They run on muted copies of the project: no sound, no window, and the editor may stay
open. At most two at once on a 16 GB machine.

```bash
M=.ai/skills/fix-hand-animation/scripts
python3 $M/muted_unity.py test BowTests SoldierBodyTests       # the related suites
python3 $M/muted_unity.py test                                 # all; when: Tests/AGENTS.md, section 8
python3 $M/muted_unity.py capture $M/photos/hands.cs           # pictures and numbers
LOOKS=0,11 WEAPONS=W_Fists python3 $M/muted_unity.py capture $M/photos/hands.cs
```

| Session | Shows |
| --- | --- |
| `photos/hands.cs` | both hands of every character, close up from two sides, per weapon |
| `photos/bodies.cs` | ten whole-body poses per character |
| `photos/shields.cs` | the shield held high and over the head, every character, one sheet per shield |
| `photos/shield_ranks.cs` | nine men shoulder to shoulder on the march with their shields up, and the player's own view |
| `photos/running.cs` | one soldier standing and running with every weapon, and how deep weapon and forearms go into everybody (cm); about 4 minutes for all, so narrow it with `LOOKS`, `WEAPONS`, `SPEEDS` |
| `photos/first_person.cs` | the player's own view, eight moments |
| `photos/wrists.cs` | numbers: wrist bend, elbow height, bow hand, all eight swings |

The player's head is left out only for a camera at his own eyes (`cam`, within
`HeadlessView.AtHisEyes`); any other camera shows a whole man, also in the same frame, with nothing to
switch. His arms are posed for first person, so judge third-person poses on a Duelist.

For a new question write a body of your own in a temp folder; `capture_template.cs` lists what it
can use. Log lines that start with `ZZ` are printed.

To choose between fixes, put them behind a temporary switch and photograph all of them on one sheet,
one row per fix. Then keep one and delete the switch.

## Look properly

- Two angles for each hand: the fingers' side and the back of the hand. One angle hides a bad thumb.
- Crop and enlarge. `sips --cropOffset 0 0` means the *centre*; use `1 1` for the top left.
- Look at the movement too, not only the pose: windup, strike, recovery, and a second swing right
  after the first.
- Look at every character. A fix for one build often shows a fault in another.
- Numbers inside their limits do not mean that it looks right. Judge the picture, then report what
  was checked by eye.

What right looks like: fingers wrapped round the handle and the thumb over them from the other side;
knuckles in line with the edge; handle across the palm on a slight diagonal; wrist nearly straight
at the strike; elbow below the hand, or out to the side, never beside the head.

## Symptoms and causes

| Seen | Usual cause | Fix |
| --- | --- | --- |
| Wrist twisted like a rope | the whole turn of the hand sits in one joint | spread it over the forearm (`ForearmTwist`), and choose hand turn and elbow together |
| Hand bent back or fingers across the handle | palm direction guessed from the bone's axes | take the palm from the bones: index to little knuckle × finger direction |
| Good on one character, bent on another | that model rests with a bent wrist or half-closed fingers | count a straight wrist as unbent; subtract the bend that is modelled in |
| All joints a little off | the Humanoid avatar was built from hanging arms | give the avatar a real T-pose |
| Thumb looks cut off | its first bone starts at the edge of the palm | root it inside the palm, near the wrist |
| Thumb stands off the handle in a hook, as if broken | only its tip is aimed, so the last joint folds back | lay every joint on the handle in turn (`WrapThumb`); look from the player's eye and from the far side |
| Hand breaks into shards when it closes, fine when open | the model's fingers have no edges at their joints | give it other hands: `replace_hands.py` in `import-glb-assets` |
| Thumb hooks off the handle on one character only | a bone past the fingertip still points where an older finger ended | move the `_04` bones along with the finger |
| Reversed grip | the hand picked the wrong way round the handle | fix the sign of the edge, not the elbow |
| The player's own shoulder shrugged, opponents' fine | first person puts the shoulder at its bind place under the eyes, higher than the posed chest has it (most mounted) | limit rise and spread from the posed shoulder (`SlideShoulder`); narrowing a folded arm's shoulder flares its elbow |
| Elbow thrown up beside the head | the wrist comes within a few cm of its own shoulder joint | turn the torso so that the shoulder goes back |
| Two-handed poses break on one character | forearm is not 45–52 % of the arm, or the arm is under 0.50 m | fix the model: `--arm`, `--forearm` in `import-glb-assets` |
| Hand floats off the weapon | the target is out of reach | bring the weapon nearer for that arm, do not stretch the arm |
| Weapon goes through the body | the path was made for another body | move the weapon with `BodyClearance`, then check the hands again |
| An arm goes through the chest or belly in a guard | the elbow was chosen without knowing where the trunk is | `KeepElbowsOut` gives the arm the trunk to bend round |
| Fine standing, clips or odd when running | the running clip leans, turns and drops the chest while the weapon keeps its place under the eyes | hold the chest to the front (`SteadyUpperBody`) and let the guard go with it (`MeasureCarry`) |
| An archer looks away from his target | the head kept the clip's turn, made for another body | `LookAlongArrow` |
| A two-handed spear's butt in the belly | the chest faces the enemy square, so the rear hand is in front of it | turn the body side on (`TurnBehindSpear`) and let the haft pass on the right (`PassesBeside`) |

Is it the frame rate? Run the same swing at 20, 60 and 120 fps (`Time.captureFramerate`). If the
picture is the same, it is the pose. If not, something moves a fixed amount per frame.

## Find the cause

Log for the failing and the passing character, per frame and in the same space (the view or the
chest): where the hand should be, where it is, and the wrist, elbow and shoulder. The first frame in
which they part shows the cause. Without that, each patch moves the fault to another swing.

Before patching runtime code, check that the model you test is the one you just converted, and that
no other part already corrects the same thing.

Turn what was found into a test over the whole roster (`SoldierBodyTests`, `SoldierMotionTests`,
`BowTests`), so that the next character is checked without anyone remembering.
