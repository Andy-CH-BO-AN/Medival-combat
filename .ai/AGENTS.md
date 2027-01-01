# Medival-combat — AI 協作指引

第一人稱中古冷兵器戰鬥遊戲（Unity 6.7 LTS，URP）。專案簡介見 [README.md](../README.md)，完整玩法見 [docs/guide.md](../docs/guide.md)。

## 架構（按需載入）

改程式前先讀 [docs/architecture.md](../docs/architecture.md)，再用裡面的表**只打開這次工作需要的子檔**。不要一次讀完 `docs/architecture/`。畫面烘焙見 [docs/apv.md](../docs/apv.md)。

## 共用 AI 設定（單一來源）

所有 AI 工具共用 `.ai/`，其他入口都是 symlink，**只改 `.ai/` 底下的檔案**（資料夾專屬的規範除外，見下）：

| 入口 | 指向 | 讀取的工具 |
| --- | --- | --- |
| `AGENTS.md` | `.ai/AGENTS.md` | Codex、Grok、Antigravity |
| `CLAUDE.md` | `.ai/AGENTS.md` | Claude Code |
| `GEMINI.md` | `.ai/AGENTS.md` | Gemini CLI |
| `.claude/skills` | `.ai/skills` | Claude Code |
| `.agents/skills` | `.ai/skills` | Codex、Grok、Antigravity |

新增 skill：建立 `.ai/skills/<name>/SKILL.md`（含 `name`、`description` frontmatter），每個工具會自動看到。

只管一個資料夾的規範放在那個資料夾的 `AGENTS.md`，旁邊放一行 `@AGENTS.md` 的 `CLAUDE.md`。目前只有測試有：`medival_combat/Assets/_Project/Tests/`。

## 專案慣例

- Unity 專案在 `medival_combat/`；Git LFS 管理模型、貼圖、音效。
- 分支、commit、PR 規則：見 skill `git-change-conventions`（不直接推 `main`，一律走 PR、簽章 commit）。PR 標題和內文預設用繁體中文。
- 建 Mac 版：見 skill `build-macos-app`（`scripts/build-macos.sh --smoke`）。
- 匯入 GLB 模型、角色或動畫：見 skill `import-glb-assets`（授權檢查、轉檔腳本、Unity 設定）。
- 手、握持、手腕或手臂看起來不對，或改完角色和動畫要檢查：見 skill `fix-hand-animation`（近拍截圖、量測、靜音跑測試）。
- 做場景畫面（打光、貼圖、反射、STP、APV）或修畫面問題：見 skill `unity-scene-realism`。
- 做音效（找音檔、轉檔、音效庫、腳步聲）或修聲音問題：見 skill `unity-game-audio`。
- 寫、改、刪或 review 測試：先讀 `medival_combat/Assets/_Project/Tests/AGENTS.md`。
- 在本機只跑跟改動相關的測試 suite，發 PR 前也一樣，不要每次跑全部：見同一份的第 8 節。
- 新的 git worktree 沒有 `Library/`，Unity 會從頭匯入。建置、測試或開編輯器前，先從主要的 worktree 複製：見 [docs/architecture/editor.md](../docs/architecture/editor.md) 的「新的 git worktree」。
- 提交 Unity 資產時要一併提交 `.meta`，不要提交 `Library/`、`Temp/`、`Builds/`。
