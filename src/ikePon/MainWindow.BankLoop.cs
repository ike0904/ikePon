using System.Windows.Controls;
using ikePon.Audio;
using ikePon.Controller;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon;

/// <summary>
/// バンクのループプレイ（v2.1.3〜）。
/// 停止中のパッドを右クリック「ループ再生開始」で、そのパッドからバンク内を順に（左→右・上→下、4 段目の次は 1 段目）再生し続ける。
/// 対応はバンク内が「MOV のみ」「PIC のみ」「BGM のみ」「PIC と BGM のみ」。PIC と BGM は別々に回る（絵のループ・音のループ）。
/// ループ中に再生しているパッドは紫枠、ループ中のバンクのボタンも紫枠。
/// </summary>
public partial class MainWindow
{
    private int  _loopBank = -1;       // ループ中のバンク（-1 = なし）。絵・音どちらか 1 つでも回っていれば設定されている
    private int  _loopVisualKey = -1;  // 絵のループ（MOV または PIC）で今出しているパッドのキー（-1 = 回っていない）
    private int  _loopAudioKey  = -1;  // 音のループ（BGM）で今鳴らしているパッドのキー（-1 = 回っていない）
    private bool _loopVisualIsMov;     // 絵のループが MOV（「MOV のみ」のバンク）なら true、PIC なら false

    private enum LoopKind { Visual, Audio }

    /// <summary>ループプレイで今出しているパッドなら true（紫枠で表示する）。</summary>
    private bool IsLoopKey(int key) => key >= 0 && (key == _loopVisualKey || key == _loopAudioKey);

    private MenuItem CreateLoopStartItem(int key)
    {
        var item = new MenuItem
        {
            Header    = L.S("Str_CM_LoopStart"),
            IsEnabled = !string.IsNullOrEmpty(PadAt(key)?.FilePath)
        };
        item.Click += (_, _) => StartBankLoop(key);
        return item;
    }

    /// <summary>パッドにファイルがあり、使える状態か（未リンクは飛ばす。音声・動画は読み込み済みのものだけ）。</summary>
    private bool LoopPadUsable(int key)
    {
        var pad = PadAt(key);
        if (pad == null || string.IsNullOrEmpty(pad.FilePath)) return false;
        if (_missingPads[PlaybackController.BankOfKey(key), PlaybackController.PadOfKey(key)]) return false;
        return IsImageFile(pad.FilePath) || SrcAt(key).FilePath != null;
    }

    private bool MatchesKind(PadSettings pad, LoopKind kind) => kind == LoopKind.Audio
        ? pad.Category == AudioCategory.BGM
        : pad.Category == (_loopVisualIsMov ? AudioCategory.Movie : AudioCategory.Picture);

    /// <summary>fromPad の次から順に探して、その種類の最初のパッドのキーを返す（一周して自分自身も候補。なければ -1）。</summary>
    private int FindNextLoopPad(int bank, int fromPad, LoopKind kind)
    {
        for (int i = 1; i <= BankData.PadCount; i++)
        {
            int key = PlaybackController.Key(bank, (fromPad + i) % BankData.PadCount);
            var pad = PadAt(key);
            if (pad != null && MatchesKind(pad, kind) && LoopPadUsable(key)) return key;
        }
        return -1;
    }

    /// <summary>そこでループが事実上止まるパッドか（ループ再生・最終フレームで止める・再生終了位置が空欄の静止画）。</summary>
    private static bool EndsLoopChain(PadSettings? pad) =>
        pad == null
        || pad.AfterPlayback is AfterPlaybackBehavior.Loop or AfterPlaybackBehavior.FreezeLastFrame
        || (IsImageFile(pad.FilePath) && pad.EndPositionSec <= 0f);

    // ------------------------------------------------------------------
    // 開始・終了
    // ------------------------------------------------------------------
    private void StartBankLoop(int key)
    {
        int bank  = PlaybackController.BankOfKey(key);
        int start = PlaybackController.PadOfKey(key);
        var startPad = PadAt(key);
        if (startPad == null || !LoopPadUsable(key)) return;

        // 対応する組み合わせか（ファイルのあるパッドのカテゴリで判定。PIC 動画は PIC）
        bool mov = false, pic = false, bgm = false, se = false;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            int k = PlaybackController.Key(bank, p);
            if (!LoopPadUsable(k)) continue;
            switch (PadAt(k)!.Category)
            {
                case AudioCategory.Movie:   mov = true; break;
                case AudioCategory.Picture: pic = true; break;
                case AudioCategory.BGM:     bgm = true; break;
                default:                    se  = true; break;
            }
        }
        bool supported = !se && (mov ? !pic && !bgm : pic || bgm);
        if (!supported)
        {
            Logger.Log($"[Loop] unsupported bank={bank} mov={mov} pic={pic} bgm={bgm} se={se}");
            SetInfo2Error(L.S("Str_Info_LoopUnsupported"));
            return;
        }

        EndBankLoop(); // 別のループが回っていれば終える（再生中のパッドは普通の再生として続く）
        _loopBank        = bank;
        _loopVisualIsMov = mov;

        // 押したパッドの種類から始める。PIC と BGM のバンクでは、もう片方は押したパッドの次から探して最初に見つかったものから始める
        bool startIsVisual = startPad.Category != AudioCategory.BGM;
        int visualFirst = startIsVisual ? key : pic ? FindNextLoopPad(bank, start, LoopKind.Visual) : -1;
        int audioFirst  = !startIsVisual ? key : bgm ? FindNextLoopPad(bank, start, LoopKind.Audio) : -1;
        Logger.Log($"[Loop] start bank={bank} visual={visualFirst} audio={audioFirst} mov={mov}");

        StartLoopPad(LoopKind.Visual, visualFirst);
        StartLoopPad(LoopKind.Audio, audioFirst);
        UpdateLoopBankState();
        UpdateBankHighlight(); // _loopBank は上で直接設定したので、UpdateLoopBankState では描き直されない
        if (_loopBank >= 0) SetInfo2(L.F("Str_Info_LoopStarted", BankNames[bank]));
    }

    /// <summary>その種類のループで次のパッドを出す。ループが事実上止まるパッドなら、出したうえでその種類のループを終える。</summary>
    private void StartLoopPad(LoopKind kind, int key)
    {
        SetLoopKey(kind, key);
        if (key < 0) return;
        Logger.Log($"[Loop] {kind} next key={key}");
        TriggerPadWithMovie(key, fromLoop: true);
        if (EndsLoopChain(PadAt(key)))
        {
            Logger.Log($"[Loop] {kind} ends at key={key} (loop / freeze / image without end)");
            SetLoopKey(kind, -1);
        }
    }

    private void SetLoopKey(LoopKind kind, int key)
    {
        if (kind == LoopKind.Visual) _loopVisualKey = key;
        else                         _loopAudioKey  = key;
    }

    /// <summary>BANK 見出しの右に「↻ LOOP  Bank B（PIC・BGM）」のように、回っているループを表示する（なければ空）。</summary>
    private void UpdateLoopStatusLabel()
    {
        string text = "";
        if (_loopBank >= 0)
        {
            var kinds = new List<string>();
            if (_loopVisualKey >= 0) kinds.Add(_loopVisualIsMov ? "MOV" : "PIC");
            if (_loopAudioKey  >= 0) kinds.Add("BGM");
            string bankName = _project.Banks[_loopBank].BankLabel ?? $"Bank {BankNames[_loopBank]}";
            text = L.F("Str_Info_LoopStatus", bankName, string.Join(L.S("Str_Info_LoopStatusSep"), kinds));
        }
        if (LoopStatusLabel.Text != text) LoopStatusLabel.Text = text;
    }

    /// <summary>絵・音のループがどちらも止まったらループプレイを終える。バンクボタンの紫枠と BANK 見出しの表示を更新する。</summary>
    private void UpdateLoopBankState()
    {
        int before = _loopBank;
        if (_loopVisualKey < 0 && _loopAudioKey < 0) _loopBank = -1;
        UpdateLoopStatusLabel();
        if (before != _loopBank)
        {
            if (_loopBank < 0) Logger.Log($"[Loop] end bank={before}");
            UpdateBankHighlight();
        }
    }

    /// <summary>ループプレイを終える（ALL CUT / ALL FADE など）。再生中のパッドは止めない。</summary>
    private void EndBankLoop()
    {
        _loopVisualKey = -1;
        _loopAudioKey  = -1;
        UpdateLoopBankState();
    }

    /// <summary>そのパッドがループ中なら、その種類のループだけ終える（PIC と BGM のループは別々に動く）。</summary>
    private void EndLoopChainOf(int key)
    {
        if (key < 0) return;
        if (key == _loopVisualKey) _loopVisualKey = -1;
        if (key == _loopAudioKey)  _loopAudioKey  = -1;
        UpdateLoopBankState();
    }

    // ------------------------------------------------------------------
    // 手で操作したとき（TriggerPadWithMovie の先頭から呼ばれる）
    // ------------------------------------------------------------------
    private void OnUserTriggerForLoop(int key, PadSettings? pad, bool fadeOut, bool stopImmediate)
    {
        if (_loopBank < 0) return;

        // ループ中のパッド（紫）: 再生中タップと同じ。一時停止・再開ならループは続け、止めるならその種類のループを終える
        if (IsLoopKey(key))
        {
            bool pauseTap = !fadeOut && !stopImmediate && _dipKey != key
                            && pad?.TapBehavior == TapBehavior.PauseResume && !IsImageFile(pad.FilePath)
                            && StateAt(key) is PadPlayState.Playing or PadPlayState.Paused;
            if (!pauseTap) EndLoopChainOf(key);
            return;
        }

        if (pad == null || string.IsNullOrEmpty(pad.FilePath) || fadeOut || stopImmediate) return;

        // 新しく出すパッド: ループ中のバンクの同じ種類なら、そこへ飛んでループを続ける。
        // それ以外は排他のルールどおり（BGM → 音のループ・MOV のループを終える、MOV → すべて終える、PIC → 絵のループを終える）
        bool inLoopBank = PlaybackController.BankOfKey(key) == _loopBank;
        switch (pad.Category)
        {
            case AudioCategory.BGM:
                if (inLoopBank && _loopAudioKey >= 0) { JumpLoop(LoopKind.Audio, key, pad); return; }
                _loopAudioKey = -1;
                if (_loopVisualIsMov) _loopVisualKey = -1;
                break;
            case AudioCategory.Movie:
                if (inLoopBank && _loopVisualKey >= 0 && _loopVisualIsMov) { JumpLoop(LoopKind.Visual, key, pad); return; }
                _loopVisualKey = -1;
                _loopAudioKey  = -1;
                break;
            case AudioCategory.Picture:
                if (inLoopBank && _loopVisualKey >= 0 && !_loopVisualIsMov) { JumpLoop(LoopKind.Visual, key, pad); return; }
                _loopVisualKey = -1;
                break;
            default:
                return; // SE はループと関係なく鳴らせる
        }
        UpdateLoopBankState();
    }

    private void JumpLoop(LoopKind kind, int key, PadSettings pad)
    {
        Logger.Log($"[Loop] {kind} jump to key={key}");
        SetLoopKey(kind, EndsLoopChain(pad) ? -1 : key);
        UpdateLoopBankState();
    }

    // ------------------------------------------------------------------
    // 進行（UI タイマーから 30fps で呼ばれる）
    // ------------------------------------------------------------------
    private void TickBankLoop()
    {
        if (_loopBank < 0) return;
        TickVisualLoop();
        TickAudioLoop();
        UpdateLoopBankState();
    }

    /// <summary>絵のループ: 今のパッドが完全に消えたら（フェードアウトが終わってから）次を出す。映像は黒を通してつなぐ。</summary>
    private void TickVisualLoop()
    {
        int v = _loopVisualKey;
        if (v < 0 || IsVisualLoopPadActive(v)) return;
        int next = FindNextLoopPad(_loopBank, PlaybackController.PadOfKey(v), LoopKind.Visual);
        StartLoopPad(LoopKind.Visual, next);
    }

    private bool IsVisualLoopPadActive(int key)
    {
        if (_dipKey == key) return true;
        if (IsImageFile(PadAt(key)?.FilePath))
            return _imageDisplayingKey == key || _imageFadingKey == key;
        return StateAt(key) != PadPlayState.Idle
            || _pendingAudioKey == key || _videoLoopingKey == key || _freezeLastFrameKey == key;
    }

    /// <summary>
    /// 音のループ: 今の BGM が終わったら次を鳴らす。
    /// 今の BGM が終了位置でフェードアウトしていて次の BGM がフェードイン ON なら、フェードアウトが始まった時点で次を始める（クロスフェード）。
    /// </summary>
    private void TickAudioLoop()
    {
        int a = _loopAudioKey;
        if (a < 0 || _dipKey == a) return;
        var st = StateAt(a);
        if (st is PadPlayState.Playing or PadPlayState.Paused) return;

        int next = FindNextLoopPad(_loopBank, PlaybackController.PadOfKey(a), LoopKind.Audio);
        if (next >= 0 && st == PadPlayState.FadingOut)
        {
            var cur = PadAt(a);
            var np  = PadAt(next);
            // クロスフェードしない組み合わせ・同じパッドの繰り返しは、フェードアウトが終わるまで待つ
            if (next == a || cur?.FadeOut != true || np?.FadeIn != true) return;
        }
        StartLoopPad(LoopKind.Audio, next);
    }
}
