# 近戰

核心是 `MeleeCombatant`（`Scripts/Runtime/Combat/MeleeCombatant.cs`，弓／騎乘／爬梯拆在 partial）。它不讀輸入。

## 階段

`Idle` → `Windup` → `Release`（只有這段能打中）→ `Recovery`。另外有 `Block`、`Stunned`、`ChangingWeapon`。

兩種近戰：8 向揮砍，以及朝準心的刺。姿勢在 view anchor 空間裡用程式擺，所以跟著視線。大斧和長劍的下劈／橫砍可以改走全身動畫（`wholeBodySwing`），武器跟著手走。

## 判定

出手時把刃上的 capsule 從上一格掃到這一格，轉太快就加 substep，避免穿過去。每一刀每個身體最多打中一次。順序：

1. 別人的刃：對方在揮就拚刀（clash）；對方在格擋就走格擋／parry。
2. 身體的 `HitZone`：先問防禦，沒擋住才扣血。
3. 環境：刀彈開，這次揮砍結束。城牆、地形這類非凸 mesh 不能用 `Collider.ClosestPoint`（會報錯並回傳原來的點），接觸點改用射線找（`MeshContact`）。

打在 `edgeStart` 以內（矛桿、斧柄）傷害乘 `shaftDamageScale`（預設 0.3），而且不會一擊殺。

## 防禦

`ResolveIncoming`：

- 舉盾：盾吸收，不能 parry。盾放下時，真的砍到盾面也擋，一樣扣耐力。
- 武器格擋：準心前方約 60°（盾約 80°，各盾不同）。
- 剛按下格擋的 `ParryWindow` 內（乘武器的 `parryWindowScale`：長劍 1.5、單手劍 1.25、短劍 1.15）是 parry：不扣耐力，對方僵直，自己下一刀蓄力減半。
- 單手死擋接不住大斧揮砍（`crushesOneHandBlock`）和長矛／長槍／軍旗槍／聖騎槍的刺（`piercesOneHandBlock`）：破防，傷害乘 `crushThroughDamageScale`（0.5），而且這一下不致死。雙手武器、盾、準時 parry 仍擋得住。
  這是折衷：重武器和長槍要有分量，但技術（抓時機 parry）和裝備（雙手武器、盾）仍有解，所以穿透傷害減半、不致死。
- 平舉騎槍：沒舉盾就擋不住，也不能 parry。
- 空手只能擋空手，擋不住兵器，也不跟兵器拚刀。NPC 空手面對兵器時後退閃避，不舉手硬擋。
- 耐力不夠就破防，僵直約 1 秒。

**舉著盾不放**（`MeleeCombatant.HoldShieldUp`，`ShieldHold`）：`High` 直立在身前，盾緣到眉毛；`Overhead` 平舉過頭。給隊形和爬梯子的人用。

- 這不是格擋：碰到盾面的才擋下並扣耐力，從縫裡過去的照樣打中他。舉著時不能格擋、不能盾擊，可以刺。
- 踉蹌會放下來，1.2 秒後才能再舉。騎乘和推器械時不能舉。
- 舉過頭時，劍和斧斜收在胸前，矛平放在腰側，才不會頂到盾或戳到前面的人。

盾擊、踢：打中舉著格擋的人會破防不扣血；打中沒防備的人扣血並踉蹌。騎乘時不能踢、不能盾擊。

手斧砍在盾上會勾開盾（`hooksShield`）。

**盾會碎**：`ShieldAbsorb` 每擋一下，除了耐力還扣盾的耐久（`WeaponDefinition.ShieldDamage` 對 `ShieldDefinition.Durability`）。

- 扣完就碎：那一下仍算擋住，但人破防僵直。之後 `ShieldBroken` 是 `true`、`ShieldActive` 是 `false`，盾的模型和碰撞體關掉，一切跟沒帶盾一樣：用武器格擋、可以 parry、可以換單雙手和拿雙手武器。`Shield` 還記著原來那面，補好時長矛會自動換回單手。
- 戰鬥中不恢復。`SetShield`、`Health.Revive` 和訓練場單挑開始時補滿（`MendShield`）；其他模式靠重新載入場景。
- 踢、盾擊和拳頭不傷盾。所有人都適用，盾牆也會因此變薄。
- 平舉的騎槍不看武器數值，照兩人沿槍身的相對速度算（`ShieldRules`）。被騎槍破防或打碎盾的人不扣槍傷，但會落馬或倒地。
- `ShieldWorn` 事件給聲音、木屑和 HUD 用；剩 `ShieldRules.Cracked` 以下時提醒。

## 耐力

`Stamina`。格擋、盾擋、佯攻、盾擊、踢都會扣。盔甲重量降低恢復速度。數值在戰鬥元件和武器資產上，不要抄進測試。

相關：[weapons.md](weapons.md)、[hits.md](hits.md)、[archery.md](archery.md)。測試：`CombatRulesTests`、`MeleeAttackTests`、`MeleeDefenseTests`，以及各武器 suite。
