---
name: git-change-conventions
description: Use when creating or naming branches, commits, or pull requests in the Medival-combat Unity repo. Every change goes through a typed branch and a ready-for-review PR; covers PR title prefixes, detailed commit messages, Unity file hygiene (.meta, Library, LFS), and the PR body with Unity validation.
---

# Git Change Conventions (Medival-combat)

Use this skill whenever the task includes:

- creating a branch, commit, or pull request
- updating the README or docs
- naming a PR or proposing naming conventions
- following up on PR review comments

## Ground rules

1. **Never push to `main`.** Every change goes on a branch and lands through a
   pull request. Branch off an up-to-date `main` (`git switch main && git pull --ff-only`).
2. **Merge only when the user says so.** Do not merge, enable auto-merge, or
   delete branches unasked. After a merge: switch to `main`, `git pull --ff-only`,
   `git fetch --prune`.
3. **Signed commits only.** The `main` ruleset ("push to main") requires
   signed commits, blocks force pushes and deletion, and requires a PR. This
   repo signs with SSH (`gpg.format=ssh`, `user.signingkey=~/.ssh/id_ed25519.pub`,
   `commit.gpgsign=true` in the repo-local git config). Before opening or
   merging a PR, check GitHub sees every commit as verified:
   `gh api repos/Andy-CH-BO-AN/Medival-combat/commits/<sha> -q .commit.verification`.
   If signing fails because the key is locked, ask the user to run
   `ssh-add --apple-use-keychain ~/.ssh/id_ed25519`; never enter the passphrase.
   Unsigned commits on a feature branch can be re-signed with
   `git rebase --force-rebase --gpg-sign origin/main` and
   `git push --force-with-lease` (feature branches only, never `main`).
4. **One topic per PR.** Unrelated work (a docs change found while doing a
   milestone, editor-generated noise) goes in its own branch/PR or stays unstaged.

## PR title format

Pull request titles must use this exact format:

- `<TYPE>: <summary>`

Allowed `<TYPE>` values:

- `FEATURE:` new gameplay feature or system (combat, AI, movement, VFX, ...)
- `FIX:` bug fix
- `REFACTOR:` code refactor with no behavior change
- `DOCS:` documentation only (README, `docs/`, skills)
- `TEST:` tests only
- `STYLE:` formatting-only changes
- `PERF:` performance improvement
- `CHORE:` maintenance: packages, project settings, `.gitignore`, tooling
- `CI:` continuous integration configuration or scripts

When a PR delivers (part of) a milestone from `docs/survey.md`, put the milestone
first in the summary: `FEATURE: M0 first-person controller and test arena`.

## Branch format

Branch names cannot contain `:` or spaces, so use:

- `<type>/<summary-in-kebab-case>`

| Branch prefix | PR title TYPE |
|---------------|---------------|
| `feat`        | `FEATURE`     |
| `fix`         | `FIX`         |
| `refactor`    | `REFACTOR`    |
| `docs`        | `DOCS`        |
| `test`        | `TEST`        |
| `style`       | `STYLE`       |
| `perf`        | `PERF`        |
| `chore`       | `CHORE`       |
| `ci`          | `CI`          |

Rules:

1. Use the same logical type for branch and PR title. The PR title uses the full
   TYPE name from the table, not an uppercased branch prefix (`feat` → `FEATURE`).
2. Keep the text after the prefix specific to the actual change.
3. Do not invent new prefixes unless the user changes the convention.
4. If a change spans categories, pick the prefix for the primary player- or
   developer-facing outcome.
5. Branch summaries are lowercase kebab-case; include the milestone when there
   is one: `feat/m0-first-person-controller`, `feat/m1-hit-zones-and-weapon-traces`.

## Unity file hygiene (check before every commit)

The Unity project lives in `medival_combat/`.

- **Commit every `.meta` with its asset**, and delete/move them together.
  A missing or orphaned `.meta` breaks GUID references in scenes and prefabs.
  Check: `git status` shows `X` and `X.meta` side by side.
- **Never commit generated folders or files**: `Library/`, `Temp/`, `Logs/`,
  `UserSettings/`, `obj/`, `Build*/`, `*.csproj`, `*.sln*`, `.vscode/`.
  `.gitignore` covers them; if one shows up in `git status`, fix `.gitignore`
  instead of committing it.
- **Binary assets go through Git LFS** (models, textures, audio, video, fonts,
  native plugins; see `.gitattributes`). Before committing new binaries, run
  `git lfs status` and confirm they are listed as LFS objects, not Git blobs.
- **Editor-generated noise**: opening the editor can touch files such as
  `ProjectSettings/*.asset` or render pipeline assets. Stage them only when they
  belong to the change (or in a `CHORE:` PR); otherwise leave them unstaged.
- **Paid / licensed third-party assets** (Asset Store packs, PuppetMaster, ...)
  must not be committed while the repo is public. Ask the user first.
- **No secrets or account IDs**: `ProjectSettings` must not contain
  `cloudProjectId`, `organizationId`, or tokens. Scan staged settings before committing.

## Commit message rules

- Commit messages must be detailed, not terse.
- Subject line: imperative, states intent and affected area
  (e.g. `Add first-person motor with walk, sprint and jump`).
- Use a multi-line message for any non-trivial change. The body summarizes:
  - what changed
  - why it was needed
  - implementation or validation notes (tests run, editor version, caveats)
- End every commit message with the co-author trailer Claude Code is told to
  use, e.g. `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## GitHub CLI environment

- Run `gh` on the local host with its own credential store (`gh auth status`).
- If local `gh` authentication fails, stop and report the blocker; do not work
  around it with other credentials.

## PR creation with GitHub CLI

```bash
git push -u origin <type>/<summary>
gh pr create \
  --base main \
  --title "TYPE: summary" \
  --body "## Summary
<what this PR does; milestone if any>

## Why
<why the change was needed>

## Changes
- <file/area>: <description>

## Validation
- [x] Unity <version> batchmode: project opens/compiles with no errors
- [x] PlayMode / EditMode tests: <suite> passed (<n> tests)
- [ ] Manual check in the editor: <what the user should try>

## Notes
<follow-ups, known gaps, assets that still need replacing>

🤖 Generated with [Claude Code](https://claude.com/claude-code)"
```

- Do not use `--draft`. Every PR is created ready for review.
- Validation must say what was actually run. Anything only the user can check
  (feel, visuals in Play mode) stays an unchecked box with clear steps.
- Add `--label <label>` when matching labels exist in the repo.

## PR review follow-ups

When addressing review comments: commit the fix on the same branch with a
detailed message, push, then reply on the PR summarizing what changed for each
comment (or why it was not changed).

## Output expectations

- When asked for names, give a branch and PR title that follow this convention exactly.
- When asked to commit, write a detailed message matching the change scope,
  never a one-line shorthand.
