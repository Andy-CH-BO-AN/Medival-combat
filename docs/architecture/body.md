# 身體、動畫與握持

## 兩層身體

`Mannequin`：11 節剛體（骨盆、胸、頭、左右上臂／前臂／大腿／小腿），站著時是 kinematic，由程式擺姿勢。每節碰撞體就是部位判定，也是 ragdoll。由 `MannequinFactory` 建立。

`SoldierBody`：把 Humanoid 士兵模型套在人偶外面，藏起人偶的幾何。

- 站著：有 Animator 就播 `SoldierAnimation`（走跑依速度，攻擊對準戰鬥階段）。人偶骨頭再跟上士兵的姿勢，所以打得到的位置就是看到的位置。
- 倒下或起身：士兵改抄人偶（ragdoll），站穩再混回動畫。
- 最後雙手 IK 握武器、副握點或盾，手指彎到碰到握把。
- 盾平常由 `SoldierBody.Shield.cs` 避開身體；一直舉著時（高舉、過頭）放在哪裡由 `SoldierBody.Overhead.cs` 決定。手臂不夠長時先保住高度，盾改往肩膀靠；拳頭留在盾板後面，不會穿出去。玩家自己的盾過頭時比較平，才不會垂下來擋住視線。

跑動中的上半身在 `SoldierBody.Carry.cs`（只管別人看到的身體，不管第一人稱）：雙手都有事（雙手武器、空手抱架）時胸口維持朝前，跑步動畫只動腿；武器和拳頭跟著胸口移動，出手時才回到眼睛瞄的位置。雙手武器的手肘會繞開軀幹，不會穿過胸口。

`ForearmTwist` 在開局替前臂加扭轉骨，不改模型檔。`HeadlessView`：把玩家的模型拆成「沒有頭的身體」和「頭」，另留一份只投影子的全身，見下一節。

士兵、武器和盾匯入時由 `SimplerMeshes` 產生四段較簡單的網格（Unity Mesh LOD，跟原本的放在同一個 mesh 裡，每段約少一半三角形）。鏡頭依畫面上差幾個像素自己挑，人越遠越簡單，不用 `LODGroup`，兩者也不要一起用。

- `mesh.triangles` 和 `GetTriangles` 只給最細的一段。
- 用程式改過三角形的網格，要把 `lodCount` 設回 1，否則遠看會變回改之前的樣子（`HeadlessView`）。
- 新的士兵和武器走 `SoldiersBuilder`、`WeaponsBuilder` 就會有。

跑步動作的腳速約每秒 5 公尺，跑得更快時步伐跟著加快（`SoldierAnimation.StrideFor`），腳才不會滑。

站著的人，手腳的碰撞體在圖層 `Limbs`，走路的人只被別人的膠囊擋住，不被手腳擋住。手腳每幀直接擺到新位置，會插進旁邊的人，`CharacterController` 為了脫離會把人往下壓穿地面。倒地的人不在這個圖層，照樣擋腳。`Limbs` 彼此不碰撞；刀、箭、視線的射線不受影響。死人掉在地上的武器和盾牌也在這個圖層，所以走路的人不會踢到；馬另外逐匹設定。人多時，沒有東西靠近的人這 11 塊會整組停用，見 [battles.md](battles.md) 的「人多時省著算」。

## 第一人稱

`SoldierBody.firstPerson`：武器維持第一人稱姿勢，肩膀跟著視線。手永遠跟著武器，不跟鏡頭亂轉。

頭平常一直都在，只有鏡頭位在玩家自己的眼睛（`ViewAnchor` 旁 `HeadlessView.AtHisEyes` 以內）時，才在畫那個鏡頭的期間藏起來。每個身體只認自己的眼睛、每個鏡頭各自判斷（不看是不是玩家或 `Camera.main`，所以場上有兩個玩家時，彼此都看得到對方的頭），所以新的鏡頭、旁觀、倒下或截圖都不用另外設定，也不要再加「顯示頭」的開關。倒地或死亡時，鏡頭在頭的眼睛位置（`Mannequin.Eyes`，不低於地面 12 cm），原本的低頭角度會放平，而且自己的眼睛也不畫自己的身體，才不會看進領口；別人還是看得到完整的人。挨打時的鏡頭震動由 `EyeShake` 限制在頭裡面，才不會晃出去看到自己的背。

## 動畫來源

移動和大部分揮砍來自 KayKit（CC0）。大斧和長劍的下劈／橫砍用另一段全身動畫。往左的揮砍用鏡像，由下往上的倒放。KayKit 的走路是卡通步伐（大腿抬得跟跑步一樣高），所以往前、往後走用的是 `PlainWalk` 在建 animator 時壓低抬腿後另存的 `Soldier_Walk`、`Soldier_WalkBack`；只有跑步抬膝。細節和授權見 [assets.md](assets.md)。

動畫檢視室 `AnimationStudio` 用來對角色、裝備和動作，見 [app.md](app.md)。

手、手腕、握持看起來不對：用 skill `fix-hand-animation`，不要只改動畫 clip。匯入新角色：skill `import-glb-assets`。

測試：`SoldierBodyTests`、`SoldierAnimationTests`、`SoldierMotionTests`、`FirstPersonBodyTests`、`HitReactionTests`。
