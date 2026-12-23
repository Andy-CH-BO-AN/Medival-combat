# Medival-combat — AI 協作指引

第一人稱中古冷兵器戰鬥遊戲（Unity 6.7 LTS，URP）。專案概覽、操作與進度見 [README.md](../README.md)，設計調查見 [docs/survey.md](../docs/survey.md)。

## 共用 AI 設定（單一來源）

所有 AI 工具共用 `.ai/`，其他入口都是 symlink，**只改 `.ai/` 底下的檔案**：

| 入口 | 指向 | 讀取的工具 |
| --- | --- | --- |
| `AGENTS.md` | `.ai/AGENTS.md` | Codex、Grok、Antigravity |
| `CLAUDE.md` | `.ai/AGENTS.md` | Claude Code |
| `GEMINI.md` | `.ai/AGENTS.md` | Gemini CLI |
| `.claude/skills` | `.ai/skills` | Claude Code |
| `.agents/skills` | `.ai/skills` | Codex、Grok、Antigravity |

新增 skill：建立 `.ai/skills/<name>/SKILL.md`（含 `name`、`description` frontmatter），每個工具會自動看到。

## 專案慣例

- Unity 專案在 `medival_combat/`；Git LFS 管理模型、貼圖、音效。
- 分支、commit、PR 規則：見 skill `git-change-conventions`（不直接推 `main`，一律走 PR、簽章 commit）。
- 建 Mac 版：見 skill `build-macos-app`（`scripts/build-macos.sh --smoke`）。
- 做場景畫面（打光、貼圖、反射、STP、APV）或修畫面問題：見 skill `unity-scene-realism`。
- 做音效（找音檔、轉檔、音效庫、腳步聲）或修聲音問題：見 skill `unity-game-audio`。
- 提交 Unity 資產時要一併提交 `.meta`，不要提交 `Library/`、`Temp/`、`Builds/`。
