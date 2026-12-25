# Townsfolk

Fifteen people of the medieval town, the castle and the Viking town. Made for this project by the scripts in `scripts/townsfolk/` from characters already in this repository. The clothes, furs, hats, boots, hair and the cloth they are painted with are the project's own.

| Folders | What they are made from | Licence of that |
| --- | --- | --- |
| all the women: `Goodwife`, `Maid`, `Widow`, `Marketer`, `Weaver`, `Housewife`, `Seafarer` | body, head and skeleton of `VillagerWoman` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Leonardo Carvalho |
| all the men: `Farmer`, `Burgher`, `Smith`, `Elder`, `Herder`, `Fisher`, `Greybeard`, `Hunter` | body and skeleton of `VillagerMan` (the `Farmer` his head too) | CC BY 4.0, Leonardo Carvalho |
| `Burgher` | head of `RomanStatesman` | CC BY 4.0, generated with Meshy AI |
| `Elder`, `Greybeard`, `Hunter` | head of `NordicWarrior` | CC BY 4.0, generated with Meshy AI |
| `Fisher` | head of `Bandit` | CC BY 4.0, generated with Meshy AI |
| `Smith`, `Herder` | head of `VikingSoldierA` | supplied by the repository owner |

Links to the originals and their checksums: `../Villagers/ATTRIBUTION.md` and `../Soldiers/ATTRIBUTION.md`. Use of these files needs the same credits.

## Changes

- Bodies made slimmer or broader, heads put on the villagers' skeletons, the women's faces reshaped so that no two are alike.
- New clothes drawn round the bodies and weighted to the skeleton; skin and clothes that are covered were taken away.
- One picture set each: `_BaseColor` is undyed; `_Mask` says what is hair (R), the first cloth (G) and the second (B), and holds smoothness and cut-out in A; `_Normal`.
- No animation in these files. Unity imports them as Humanoid (`Scripts/Editor/TownsfolkBuilder.cs`); the shader is `Shaders/FolkLit.shader`.

The look of the northerners follows what people wear in the period and in screen dramas about it in general; no costume, face, picture or texture of any production was copied.
