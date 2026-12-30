# 武器與盾

定義在 `WeaponDefinition`、`ShieldDefinition`。清單是 `Data/Weapons/WeaponCatalog.asset`。編輯器裡用 `WeaponsBuilder` 寫入資產；改數值後要確認 builder 和資產一致。

一種握法一份定義。長矛的單手、雙手是兩份，用 `AlternateGrip` 互相指，換握就是換定義。

## 欄位裡真正影響規則的

- 刃的 `bladeStart`／`bladeEnd`／`bladeRadius`，以及 `edgeStart`（刃從哪裡開始才算全額）
- 蓄力／出手／收招、刺的時間、攻擊距離 `reach`
- `cutDamage`、參考刃速、速度倍率範圍
- `lanceDamage`：平舉騎槍時的傷害，0 就跟刺擊一樣（`LanceDamage`）。目前只有聖騎槍有設
- `canThrust`、`swings`、`risingSwings`（斧和釘頭錘沒有由下往上的撩）
- `isBow`、`bareHanded`、`axeHead`、`maceHead`（鈍器，穿甲多，不留刀口）、`hooksShield`
- `crushesOneHandBlock`、`piercesOneHandBlock`
- `shieldStaminaScale`、`shieldDamage`：被盾擋下時，扣對方多少耐力、傷盾多少
- `headHitKills`（拳頭關掉）
- 雙手武器的副握點 `supportGrip`；大斧和長劍是右手在靠近頭部那端（`rightHandOnSupportGrip`）

目前 catalog 裡的武器：單手劍、單手矛、雙手矛、手斧、大斧、長劍、空手、弓、獵弓、闊刃長槍、軍旗槍、重型戰弓、聖騎槍、釘頭錘。帶盾時滾輪會跳過雙手武器。

## 鞘

`WeaponDefinition.scabbardPrefab` 有東西的武器可以掛在腰上（目前只有羅馬短劍 `W_Gladius`，不在 catalog 裡，玩家選不到）。

- 規則在 `MeleeCombatant.Sheath`：`Sheathe()`、`Unsheathe()`、`TakeInHand()`。`InHand` 從 0（在鞘裡）到 1（在手裡），拔 0.95 秒、收 1.2 秒；到 1 之前不能出手也不能擋。帶盾時不能收。
- 樣子在 `SoldierBody.Sheath`：伸手去握、抽出、舉起。鞘掛在骨盆上，跟著走路擺。被打倒時還沒拔的留在鞘裡（`Mannequin`）。
- 別的場景要用：給角色這把武器，開始時 `Sheathe(atOnce: true)`，要打時 `Unsheathe()`。`TownVillagerBrain` 自己會叫。
- 模型用 `scripts/gen-gladius.py` 產生。

## 盾

`ShieldDefinition`：格擋半角、擋一下扣多少耐力、耐久、盾擊時間。七面：鷹徽、聖騎士、雙頭鷹、狂戰士、龍紋、月桂、鐵壁。鐵壁盾是全鐵的（`metal`）：被打是金屬聲和火花，箭彈開，不留刀痕。舉盾比武器擋得寬，但不能 parry。

模型路徑和授權見 [assets.md](assets.md)。測試：`ArmoryTests` 對模型和數值；鞘在 `MeleeAttackTests`；各武器特性在 `ShieldTests`、`AxeTests`、`SpearTests`、`LongswordTests`、`UnarmedKickTests`、`BowTests`。
