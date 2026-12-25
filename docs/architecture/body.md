# 身體、動畫與握持

## 兩層身體

`Mannequin`：11 節剛體（骨盆、胸、頭、左右上臂／前臂／大腿／小腿），站著時是 kinematic，由程式擺姿勢。每節碰撞體就是部位判定，也是 ragdoll。由 `MannequinFactory` 建立。

`SoldierBody`：把 Humanoid 士兵模型套在人偶外面，藏起人偶的幾何。

- 站著：有 Animator 就播 `SoldierAnimation`（走跑依速度，攻擊對準戰鬥階段）。人偶骨頭再跟上士兵的姿勢，所以打得到的位置就是看到的位置。
- 倒下或起身：士兵改抄人偶（ragdoll），站穩再混回動畫。
- 最後雙手 IK 握武器、副握點或盾，手指彎到碰到握把。
- 盾平常由 `SoldierBody.Shield.cs` 避開身體；一直舉著時（高舉、過頭）放在哪裡由 `SoldierBody.Overhead.cs` 決定。手臂不夠長時先保住高度，盾改往肩膀靠；拳頭留在盾板後面，不會穿出去。玩家自己的盾過頭時比較平，才不會垂下來擋住視線。

`ForearmTwist` 在開局替前臂加扭轉骨，不改模型檔。`HeadlessView`：第一人稱把頭部拿掉，另留一份只投影子的全身。

## 第一人稱

`SoldierBody.firstPerson`：武器維持第一人稱姿勢，肩膀跟著視線，頭只給別人看（影子）。手永遠跟著武器，不跟鏡頭亂轉。

## 動畫來源

移動和大部分揮砍來自 KayKit（CC0）。大斧和長劍的下劈／橫砍用另一段全身動畫。往左的揮砍用鏡像，由下往上的倒放。KayKit 的走路是卡通步伐（大腿抬得跟跑步一樣高），所以往前、往後走用的是 `PlainWalk` 在建 animator 時壓低抬腿後另存的 `Soldier_Walk`、`Soldier_WalkBack`；只有跑步抬膝。細節和授權見 [assets.md](assets.md)。

動畫檢視室 `AnimationStudio` 用來對角色、裝備和動作，見 [app.md](app.md)。

手、手腕、握持看起來不對：用 skill `fix-hand-animation`，不要只改動畫 clip。匯入新角色：skill `import-glb-assets`。

測試：`SoldierBodyTests`、`SoldierAnimationTests`、`SoldierMotionTests`、`FirstPersonBodyTests`、`HitReactionTests`。
