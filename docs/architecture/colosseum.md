# 羅馬競技場

`Colosseum` 在啟用時依 `ColosseumLayout` 產生：沙地、矮牆與鐵柵門、三層看台、三層拱廊外牆、主門柱廊、皇帝包廂、雕像、火盆、旗、遮陽篷、外圍石板和柏樹。看台觀眾是剪影貼片，合成一個網格。沙地上有飄塵。反射探針只看 `Arena` 層。

全部標成不存檔，場景裡主要是這個元件、材質和兩座雕像網格。一種材質一個網格，把 draw call 壓在幾十次。沙地、牆、看台有碰撞。

`SandMarks` 在沙地上留血跡和腳印，舊痕跡會重用。

單挑出生點在 `GameScenesBuilder.DuelPlayerSpawn` / `DuelOpponentSpawn`。開場 `MainMenu` 也用這座競技場，另外擺武器架、馬廄、閘門，見 [lobby.md](lobby.md)。

貼圖與 HDRI 來源見 `Assets/_Project/Textures/Colosseum/ATTRIBUTION.md`、`Textures/Sky/ATTRIBUTION.md`、`Models/Statues/ATTRIBUTION.md`。

改競技場形狀之後，若已烘焙 APV，要重烘，見 [../apv.md](../apv.md)。截圖比較見 [editor.md](editor.md)。

測試：`ColosseumTests`。
