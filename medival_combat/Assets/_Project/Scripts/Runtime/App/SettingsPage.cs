using System;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// The settings, one list: sound, blood, motion blur, depth of field, the hardcore mode of battles, how fast the mouse turns
    /// the view, what the keys do, and at the bottom the animation studio where it can be left for.
    /// </summary>
    public sealed class SettingsPage
    {
        private const float SensitivityStep = 0.02f;

        private readonly MenuList _list = new MenuList();
        private readonly MenuList _keys = new MenuList();
        private bool _showKeys;
        private GUIStyle _keyText;

        /// <summary>What the keys do, a line each: the key, then what it does.</summary>
        public static readonly (string key, string does)[] Keys =
        {
            ("WASD　Shift　空白鍵", "走、衝刺、跳"),
            ("滑鼠", "轉視角。揮砍前甩的方向就是刀的方向"),
            ("左鍵　Q", "揮砍、刺擊。拿弓時按住拉弓，放開射箭"),
            ("右鍵", "格擋。對手砍到前一瞬間按，就是 parry"),
            ("拉弓時", "按住 Shift 拉近看遠方，右鍵放下不射"),
            ("R　V", "盾擊、踢"),
            ("B", "接活時：放下背包，看著東西按住 E 吃喝"),
            ("F　滾輪", "換握法、換武器（開場時 F 是給對手）"),
            ("長按 E", "上馬、下馬"),
            ("騎馬時", "W 加速，S 減速，A D 轉彎，Shift 全速"),
            ("E", "開場時：用看著的東西"),
            ("Enter　Tab", "開場時：再打一場、開打或找路"),
            ("Tab　1　2　3　4　5", "會戰時：選一群人，跟隨、守住、進攻、結陣、停火"),
            ("按住 Tab", "會戰選沉浸時：看兩邊還剩幾人"),
            ("Esc", "暫停"),
        };

        /// <param name="back">Leaves the page.</param>
        /// <param name="studio">Offers the animation studio (only where nothing is lost by leaving).</param>
        public SettingsPage(Action back, bool studio)
        {
            _list.Add(MenuRow.Switch("音效", () => SoundSettings.Enabled, on => SoundSettings.Enabled = on))
                .Add(MenuRow.Switch("血跡", () => EffectSettings.Blood, on => EffectSettings.Blood = on))
                .Add(MenuRow.Switch("動態模糊", () => EffectSettings.MotionBlur, on => EffectSettings.MotionBlur = on))
                .Add(MenuRow.Switch("景深", () => EffectSettings.DepthOfField, on => EffectSettings.DepthOfField = on))
                .Add(MenuRow.Switch("鐵血模式", () => BattleSettings.Hardcore, on => BattleSettings.Hardcore = on));
            var reader = UnityEngine.Object.FindAnyObjectByType<PlayerInputReader>();
            if (reader != null)
            {
                _list.Add(MenuRow.Choose("滑鼠靈敏度", () => Mathf.RoundToInt(reader.MouseSensitivity * 100f).ToString(),
                    way => reader.MouseSensitivity += way * SensitivityStep));
            }

            _list.Add(MenuRow.Choose("戰鬥提示", () => CueSettings.Label, CueSettings.Step));
            _list.Add(MenuRow.Do("按鍵說明", () => _showKeys = true, apart: true));
            if (studio)
            {
                _list.Add(MenuRow.Do("動畫檢視室", () => Blink.Into(GameScenes.Studio)));
            }

            _list.Add(MenuRow.Do("返回", back));
            _keys.Add(MenuRow.Do("返回", () => _showKeys = false))
                .Add(MenuRow.Do("重新提示一遍", () =>
                {
                    UI.FirstTimeHints.Forget();
                    _showKeys = false;
                }));
            Back = back;
        }

        private Action Back { get; }
        public MenuList List => _showKeys ? _keys : _list;

        public void Handle(MenuInput input)
        {
            if (!input.Back)
            {
                List.Handle(input);
            }
            else if (_showKeys)
            {
                _showKeys = false;
            }
            else
            {
                Back();
            }
        }

        public void Draw(float x, float y, float width)
        {
            MenuStyle.Word(new Rect(x + 22f, y - 104f, width, 80f), _showKeys ? "按鍵說明" : "設定", MenuStyle.Name);
            if (!_showKeys)
            {
                _list.Draw(x, y, width);
                return;
            }

            _keyText ??= new GUIStyle(MenuStyle.Row) { fontSize = 23 };
            for (int i = 0; i < Keys.Length; i++)
            {
                MenuStyle.Word(new Rect(x + 22f, y + i * 44f, 250f, 44f), Keys[i].key, _keyText, 0.65f);
                MenuStyle.Word(new Rect(x + 282f, y + i * 44f, width - 282f, 44f), Keys[i].does, _keyText);
            }

            _keys.Draw(x, y + Keys.Length * 44f + 20f, width);
        }
    }
}
