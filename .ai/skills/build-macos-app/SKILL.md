---
name: build-macos-app
description: Use when building the playable macOS app of the Medival-combat Unity project, whether the user asks for a Mac build ("build the Mac app", "輸出到 macos app", "建 Mac 版") or a gameplay PR is ready for its manual play-test. Covers when to build, running scripts/build-macos.sh, the headless smoke check, and what to report.
---

# Build the macOS app (Medival-combat)

`scripts/build-macos.sh` builds the Unity project in `medival_combat/` in batch
mode, producing `medival_combat/Builds/macOS/MedievalCombat.app` (git-ignored).

## When to build

- Whenever the user asks for a Mac build.
- For every gameplay PR (`FEATURE:` or `FIX:` that changes how the game plays),
  once the PR is open: build from the PR branch, so the user can do the manual
  play-test listed under the PR's Validation.

## Before building

1. **The editor must be closed.** Batch mode cannot open a project the editor
   has open, and the script stops if `medival_combat/Temp/UnityLockfile` is held.
   Ask the user to close the editor; never kill it.
2. **Check out what you mean to test, with a clean tree.** The build uses
   whatever is checked out, uncommitted changes included. Note the branch and
   commit (the script prints them).
3. **In a new git worktree, clone `Library/` first.** Without it Unity imports
   every asset again before it builds. The commands are under 「新的 git worktree」
   in `docs/architecture/editor.md`.
4. **IL2CPP.** The app is built with IL2CPP, not Mono. It needs Unity's module
   "Mac Build Support (IL2CPP)" for this Unity version and Apple's Command Line
   Tools (not all of Xcode). The script stops and says how to add what is missing.
   Ask the user before installing either.

## Build

From the repo root:

```bash
scripts/build-macos.sh --smoke
```

- Without `--smoke` it only builds.
- `--scenes` first runs **Medieval Combat > Build All Scenes** in batch mode, then
  builds. The player packs the scenes as they are, so use it when a PR changed the
  scene builders (`Scripts/Editor`) or models that go into prefabs, and the rebuilt
  scenes are not committed yet; the script prints a note when that looks to be so.
  It rewrites tracked scenes, prefabs and materials: ask the user before committing them.
- With `--smoke` it also runs the app headless (`-batchmode -nographics`) for
  8 s and fails if the log has any error or exception line.
- Unity ignores files with the macOS `hidden` flag and still reports success, so the
  script clears the flag first (it prints a note) and fails with "does not hold the game"
  when the app lacks the game's code or scenes. Do not hand over an app after that message.
- The script reads the Unity version from `ProjectSettings/ProjectVersion.txt`
  and finds it under Unity Hub. Set `UNITY=/path/to/Unity` to use another editor.
- Logs: `medival_combat/Logs/build-macos.log` (build),
  `medival_combat/Logs/build-scenes.log` (`--scenes`) and
  `medival_combat/Logs/smoke-macos.log` (headless run). Read them when it fails.
- With `Library/` in place a build takes a few minutes, most of it compiling the C++ that
  IL2CPP writes. Run it in the background and wait for it.
- `MedievalCombat_BackUpThisFolder_ButDontShipItWithYourGame` next to the app only helps to read
  crash logs. It is not needed to play and is not handed over.

## After building

- **Report**:
  - the app path;
  - the branch and commit it was built from;
  - that it is unsigned, so the first launch may need right-click > Open (打開);
  - that the headless run only shows the app starts without errors.
- **Leave feel and visuals to the user.** Feel, visuals and controls still need
  their own play-test, so leave that Validation item unchecked.
- **Files the build changed.** If the script warns that the build changed
  tracked files, that is editor noise. Keep it out of the feature PR and put it
  in its own `CHORE:` PR (see the `git-change-conventions` skill).
- **The PR's Validation.** When you built for a PR, add this line:
  `- [x] macOS build: scripts/build-macos.sh --smoke passed`.
- **Never commit anything under `Builds/`.**
