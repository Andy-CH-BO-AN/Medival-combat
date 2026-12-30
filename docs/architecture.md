# 架構索引

給改程式的人（含 agent）用。**先讀這一頁，再只打開跟這次工作有關的子檔。** 不要一次把 `docs/architecture/` 全部讀完。

專案簡介見 [README.md](../README.md)，完整玩法見 [guide.md](guide.md)。為什麼這樣設計，寫在各子檔裡。測試怎麼寫見 `medival_combat/Assets/_Project/Tests/AGENTS.md`。

## 怎麼用

1. 用下面的表對上這次要改的東西。
2. 只讀對應的那一兩個子檔。
3. 子檔會指出程式路徑；細節以程式為準，文件過期就改文件。

| 這次要動的 | 讀 |
| --- | --- |
| 資料夾、命名空間、資料資產、執行順序 | [overview.md](architecture/overview.md) |
| 場景清單、開場、單挑／會戰／逛街怎麼進場 | [scenes.md](architecture/scenes.md) |
| 開場競技場、視線選取、快速清單、記住的選擇 | [lobby.md](architecture/lobby.md) |
| 傭兵：任務、報酬、商店、錢、擁有的角色和裝備、存檔、玩家帶什麼進場 | [career.md](architecture/career.md) |
| 走路、視角、輸入、第一人稱鏡頭 | [player.md](architecture/player.md) |
| 揮砍、刺、格擋、parry、拚刀、踢、盾擊、耐力 | [combat.md](architecture/combat.md) |
| 武器數值、盾、空手、長矛換握 | [weapons.md](architecture/weapons.md) |
| 拉弓、箭、獵弓 | [archery.md](architecture/archery.md) |
| 關節人偶、士兵模型、動畫、握持 IK、第一人稱身體 | [body.md](architecture/body.md) |
| 部位、血量、盔甲、能力值、踉蹌／擊倒／死亡 | [hits.md](architecture/hits.md) |
| 單挑 NPC、難度、城鎮村民、會戰裡的小隊腦 | [ai.md](architecture/ai.md) |
| 坐騎、上下馬、騎槍、衝撞 | [mounts.md](architecture/mounts.md) |
| 會戰編隊、敵我、倒下後旁觀 | [battles.md](architecture/battles.md) |
| 梯子、箭塔 | [climbing.md](architecture/climbing.md) |
| 逛街時強盜來襲、敲鐘、守軍就位 | [raids.md](architecture/raids.md) |
| 攻打堡壘：吊橋、橋板車、衝撞車、誰去哪裡 | [siege.md](architecture/siege.md) |
| 日耳曼人入侵羅馬城：守點、騎兵、計時 | [invasion.md](architecture/invasion.md) |
| 場地怎麼在載入時產生、共用網格 | [places.md](architecture/places.md) |
| 羅馬競技場 | [colosseum.md](architecture/colosseum.md) |
| 競技場外的羅馬城 | [roman-city.md](architecture/roman-city.md) |
| 草地 | [grassland.md](architecture/grassland.md) |
| 中世紀城鎮 | [medieval-town.md](architecture/medieval-town.md) |
| 維京城鎮 | [viking-town.md](architecture/viking-town.md) |
| 中古堡壘 | [fortress.md](architecture/fortress.md) |
| 天氣、天空、雨雪 | [weather.md](architecture/weather.md) |
| 音效、粒子、傷口、HUD、戰鬥提示 | [feedback.md](architecture/feedback.md) |
| 暫停、設定、動畫檢視室、場景切換 | [app.md](architecture/app.md) |
| 編輯器選單、建場景、截圖、Mac 建置、開發環境 | [editor.md](architecture/editor.md) |
| 模型、貼圖、音檔來源與授權 | [assets.md](architecture/assets.md) |

畫面（打光、貼圖、APV）另見 skill `unity-scene-realism` 和 [apv.md](apv.md)。音效做法見 skill `unity-game-audio`。匯入模型見 skill `import-glb-assets`。手和握持見 skill `fix-hand-animation`。
