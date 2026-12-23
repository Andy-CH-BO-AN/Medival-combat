---
name: unity-game-audio
description: 在 Unity 遊戲裡做音效時使用：找可用的音檔、轉檔和調音量、音效庫、打擊聲、腳步聲、環境音、同時播放上限、暫停和靜音。聲音出問題要修時也用，例如沒聲音、太吵、爆音、重複播放、腳步聲亂響、音效測試時好時壞。
---

# Unity 遊戲音效做法與除錯

適用 Unity 內建音效，不含 FMOD、Wwise。已經有問題要修，直接看「症狀對照表」。

核心做法：程式只說「發生了什麼、在哪裡」，要播哪個檔、多大聲由音效庫決定。沒有音檔的項目就安靜，不報錯。這樣程式和素材可以分開做，換聲音也不用改程式。

## 做的順序

1. 列出事件清單：打到什麼材質、揮空、擋住、受傷、死亡、腳步、環境、勝負。
2. 寫音效庫和播放器，先不放音檔。
3. 接上遊戲事件，跑測試。
4. 找音檔、轉檔、放進資料夾，用選單填進音效庫。
5. 實際玩一場，調各類音量。

## 1. 找音檔和授權

- 優先用 CC0。OpenGameArt 這類網站是混合授權，要看每個素材自己的頁面。
- 「可以用在遊戲裡」不等於「可以把音檔放進公開 repo」。很多音效庫和 AI 音效服務禁止單獨散布原始檔，下載或產生前先查。
- 非商用素材和 MIT 這種允許商用的 repo 會衝突。
- 每個檔在 `ATTRIBUTION.md` 記來源頁、作者、授權、原始檔名、做過的修改。
- 簡單的聲音可以用 numpy 合成：短噪音加指數衰減是撞擊，低頻諧波衰減是弓弦。沒有授權問題。
- 找不到合適的，先借用相近的聲音並記下來，或保持安靜。

## 2. 轉檔

統一成 44.1 kHz Ogg。3D 音效要單聲道，環境音和勝負音樂留立體聲。先把峰值拉齊，之後調音量才有意義。

```bash
clip() { # clip 來源 輸出.ogg [mono|stereo，預設 mono]
  local f="aformat=sample_fmts=flt:sample_rates=44100:channel_layouts=${3:-mono}" p
  p=$(ffmpeg -nostdin -hide_banner -i "$1" -vn -af "$f,astats=measure_perchannel=none" -f null - 2>&1 | sed -n 's/.*Peak level dB: //p')
  case "$p" in ''|-inf) echo "讀不到或沒有聲音：$1" >&2; return 1;; esac
  ffmpeg -nostdin -v error -y -i "$1" -vn -af "$f,volume=$(awk "BEGIN{print -2-($p)}")dB" -c:a libvorbis -q:a 5 "$2"
}
```

- 目標設 -2 dB，因為 Ogg 壓縮後峰值可能再高約 1 dB。先轉單聲道再量峰值，反過來會爆音。量峰值用 `astats`，不要用 `volumedetect`：它量不到超過 0 dB 的部分，太大聲的來源轉完還是會爆音。
- 開頭的空白要剪掉，否則打擊聲會慢半拍。結尾加短淡出，避免喀一聲。
- 循環音要聽接縫。Ogg 可以無縫循環，MP3 不行。
- 每種聲音準備 3 到 4 個版本，常聽到的（腳步、揮砍）最需要。

Unity 匯入：短音效用 Decompress On Load。長的環境音或音樂用 Compressed In Memory 或 Streaming，省記憶體。

## 3. 音效庫和播放器

資料夾名稱等於音效 ID：`Audio/Clips/<SoundId>/*.ogg`。寫一個編輯器選單掃資料夾填進音效庫，加新版本只要丟檔案。選單也要照起始音量表填 group、音量和音高變化，音量預設是 0，不填會完全沒聲音。

```csharp
public enum SoundId { HitFlesh, HitMetal, HitWood, Block, Whoosh, Pain, Death, StepSoft, StepHard, Cheer, Victory } // 只往後加，資產存的是編號
public enum SoundGroup { Impact, Block, Whoosh, Cry, Step, Cheer, Result }

[CreateAssetMenu(menuName = "Audio/Sound Library")]
public sealed class SoundLibrary : ScriptableObject
{
    [System.Serializable]
    public struct Entry
    {
        public SoundId id;
        public SoundGroup group;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume;
        [Range(0f, 0.3f)] public float pitchSpread;
    }

    public Entry[] entries = System.Array.Empty<Entry>();

    public bool TryPick(SoundId id, out Entry entry, out AudioClip clip)
    {
        foreach (Entry e in entries)
        {
            if (e.id != id || e.clips == null || e.clips.Length == 0) continue;
            entry = e;
            clip = e.clips[Random.Range(0, e.clips.Length)];
            return clip != null;
        }
        entry = default;
        clip = null;
        return false;
    }
}

public sealed class GameAudio : MonoBehaviour
{
    [SerializeField] private SoundLibrary library;
    public SoundLibrary Library { get => library; set => library = value; } // 測試用這個換音效庫
    private const int PoolSize = 24;
    // 順序同 SoundGroup：每一類最多同時幾個
    private static readonly int[] MaxVoices = { 6, 4, 4, 3, 4, 1, 1 };
    private readonly List<(AudioSource source, SoundGroup group)> _voices = new List<(AudioSource, SoundGroup)>();

    public event System.Action<SoundId, Vector3> Played; // 給測試用

    public bool Play(SoundId id, Vector3 position, float scale = 1f)
    {
        if (AudioListener.pause) return false; // 暫停中的聲音可能被當成閒置而蓋掉
        if (library == null || !library.TryPick(id, out SoundLibrary.Entry entry, out AudioClip clip)) return false;

        int playing = 0, idle = -1;
        for (int i = 0; i < _voices.Count; i++)
        {
            if (!_voices[i].source.isPlaying) { if (idle < 0) idle = i; }
            else if (_voices[i].group == entry.group) playing++;
        }
        if (playing >= MaxVoices[(int)entry.group]) return false;
        if (idle < 0)
        {
            if (_voices.Count >= PoolSize) return false;
            _voices.Add((NewSource(), entry.group));
            idle = _voices.Count - 1;
        }

        AudioSource source = _voices[idle].source;
        _voices[idle] = (source, entry.group);
        source.transform.position = position;
        source.spatialBlend = entry.group == SoundGroup.Cheer || entry.group == SoundGroup.Result ? 0f : 1f;
        source.clip = clip;
        source.volume = Mathf.Clamp01(entry.volume * scale);
        source.pitch = 1f + Random.Range(-entry.pitchSpread, entry.pitchSpread);
        source.Play();
        Played?.Invoke(id, position);
        return true;
    }

    public void Stop(SoundGroup group)
    {
        foreach (var voice in _voices)
            if (voice.group == group) voice.source.Stop(); // 不看 isPlaying，暫停中的聲音也要停掉
    }

    private AudioSource NewSource()
    {
        var go = new GameObject("Voice");
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1.5f;
        source.maxDistance = 45f; // Logarithmic 不會降到 0，要完全聽不到就用 Linear 或 Custom
        source.dopplerLevel = 0f;
        return source;
    }
}
```

這是精簡過的骨架，檔案開頭要加 `using System.Collections.Generic;` 和 `using UnityEngine;`。兩個類別各放一個同名檔案，兩個 enum 放在 `SoundLibrary.cs`。

### 起始音量

| 類別 | 音量 | 音高變化 |
| --- | --- | --- |
| 打擊、格擋 | 0.55 到 0.7 | ±6% |
| 受傷、死亡叫聲 | 0.5 到 0.55 | ±6% |
| 揮空 | 0.35 | ±6% |
| 腳步 | 0.22 | ±10% |
| 環境循環 | 0.3 | 0 |
| 歡呼、勝負 | 0.5 到 0.6 | 0 |

音樂和人群不要變音高，聽起來會怪。

## 4. 接遊戲事件

- **打擊：** 看被打到的材質選聲音，不看武器。金屬對金屬用清脆聲，打到木盾就用木頭聲。
- **致命一擊：** 只播死亡聲，不要連受傷聲一起播。確認扣血發生在事件之前，才判斷得出是不是死了。
- **腳步：** 每走約 0.75 m 播一次，往下打射線看地面材質，忽略角色自己的 collider。一幀移動超過 3 m 是傳送或重生，不算腳步。
- **環境循環：** 單獨一個 AudioSource，不佔播放器名額。
- **勝負和歡呼：** 各自一類、上限 1，才不會被打擊聲擠掉。結束時先用 `Stop(SoundGroup.Cheer)` 停掉正在播的歡呼，再播完整的。
- **角色晚出現：** 最好在角色生成時直接註冊。用定時搜尋的話，新角色會有一小段時間沒聲音。
- **取消訂閱：** `OnDisable` 要解除所有事件。關掉 domain reload 時，靜態事件會留到下一次 play。

### 暫停和靜音

- 暫停用 `AudioListener.pause`，離開場景或停用元件時要設回 `false`。暫停中不要重新啟動循環音。暫停選單的按鈕聲用另一個 AudioSource，設 `ignoreListenerPause = true`。
- 音效開關用 `AudioListener.volume`，存在 `PlayerPrefs`，在 `BeforeSceneLoad` 套用，靜音的人開遊戲才不會先聽到一聲。
- 兩個分開用，暫停結束才不會把靜音打開。
- 需要分開調音樂和音效時，改用 AudioMixer。

## 5. 測試

- 用 `AudioClip.Create` 做靜音音檔，不依賴真的素材。測試聽 `Played` 事件，不檢查聲音本身。
- 至少測四件事：缺音檔時安靜不報錯、每類上限、不同地面的腳步、格擋和揮空。
- 移動或縮放地面後先 `Physics.SyncTransforms()`，再走路測腳步。
- 播放器若定時搜尋角色，測試要等超過那個間隔。
- 測「沒有聲音」前，先確認角色真的被播放器注意到，否則這個測試永遠會過。
- 腳步測試用 0.05 秒的短音檔，不然前幾步會佔滿名額。
- 批次模式也要跑一次。幀率不同，時序問題常在那時才出現。

## 症狀對照表

| 遇到什麼 | 可能原因 | 怎麼修 |
| --- | --- | --- |
| 完全沒聲音 | 沒有 AudioListener、`AudioListener.volume` 是 0、還在 pause、Game 視窗按了 Mute Audio | 依序檢查這四個 |
| 只有某個聲音沒有 | 音效庫那項是空的，或音量是 0 | 重跑填音效庫的選單，看資料夾名稱和音量 |
| 音檔是幾百 bytes、匯入失敗 | Git LFS 只有指標檔 | `git lfs pull` |
| 換場景後全部沒聲音 | 暫停時離開，pause 沒還原 | `OnDisable` 設回 `false` |
| 打擊聲變吵、爆音 | 同時太多聲音疊加 | 降低每類上限和音量 |
| 聲音像機關槍一樣重複 | 版本太少、沒有音高變化 | 3 個以上版本，加 ±6% |
| 重要音效沒播出來 | 名額被小聲音佔滿 | 勝負、歡呼獨立一類 |
| 死亡時叫兩聲 | 受傷和死亡都觸發 | 死了就不播受傷聲 |
| 重生時多一聲腳步 | 瞬間移動被當成走路 | 超過 3 m 不算 |
| 腳步聲材質不對 | 射線打到自己，或地面沒標材質 | 忽略自己的 collider，補材質標記 |
| 遠近聽起來一樣 | `spatialBlend` 是 0 | 位置音效設 1 |
| 走動時音調怪怪的 | Doppler | `dopplerLevel = 0` |
| 循環音有喀聲或停頓 | MP3 空白，或接縫沒處理 | 改 Ogg，重剪接縫 |
| 打擊聲慢半拍 | 音檔開頭有空白，或長檔沒預載 | 剪掉空白，短音效預先載入 |
| 加了新 ID 後聲音全錯位 | enum 插在中間 | 只往最後加。已經插了就先把新值移到最後，再重建音效庫 |
| 第二次 play 聲音變兩倍 | 事件重複訂閱 | `OnDisable` 解除，靜態訂閱先減再加 |
| 測試在編輯器過、批次失敗 | 射線或搜尋時序 | 先同步 transform，等角色被注意到 |

## 完成前確認

- 每個音檔和腳本都有 `.meta`，音檔走 LFS。
- `ATTRIBUTION.md` 列到每一個檔案。
- 自己戴耳機玩一場，聽音量平衡和循環接縫。沒有編輯器或聽不到時，明講這部分還沒驗證。
