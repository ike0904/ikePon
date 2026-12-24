using System.Windows.Controls;
using ikePon.Audio;
using ikePon.Controller;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon;

/// <summary>
/// 連続再生（v2.1.3〜。v2.2.1 で「ループプレイ」から改名）。
/// 停止中のパッドを右クリック「BGM連続再生」「MOV連続再生」「PIC連続再生」で、そのパッドから同じバンク内の
/// 同じカテゴリのパッドだけを順に（左→右・上→下、4 段目の次は 1 段目）再生し続ける。ほかのカテゴリのパッドは飛ばす（SE は連続再生不可）。
/// v2.2.1〜 バンク内のカテゴリの組み合わせは問わない。始めたカテゴリだけが回る（BGM を始めても PIC は回らない。逆も同じ）。
/// 絵（MOV または PIC）と音（BGM）の連続再生はそれぞれ自分のバンクを持つ（Bank B の PIC と Bank C の BGM を同時に回せる）。
/// ループ設定のパッドに来たら、ループせず 1 回再生して次へ進む（PadSettings.SuppressLoop）。
/// 連続再生中に再生しているパッドは紫枠、連続再生中のバンクのボタンも紫枠。
/// </summary>
public partial class MainWindow
{
    private int  _loopBankMask;        // 前回描いたときのループ中のバンク（ビット）。変わったらバンクボタンを描き直す
    private int  _loopVisualKey = -1;  // 絵のループ（MOV または PIC）で今出しているパッドのキー（-1 = 回っていない）
    private int  _loopAudioKey  = -1;  // 音のループ（BGM）で今鳴らしているパッドのキー（-1 = 回っていない）
    private bool _loopVisualIsMov;     // 絵のループが MOV なら true、PIC なら false

    private enum LoopKind { Visual, Audio }

    private bool AnyLoop => _loopVisualKey >= 0 || _loopAudioKey >= 0;

    /// <summary>そのバンクで絵・音どちらかのループが回っていれば true（バンクボタンを紫にする）。</summary>
    private bool IsLoopBank(int bank) =>
        (_loopVisualKey >= 0 && PlaybackController.BankOfKey(_loopVisualKey) == bank)
        || (_loopAudioKey >= 0 && PlaybackController.BankOfKey(_loopAudioKey) == bank);

    /// <summary>そのバンクで回っているループだけを終える（そのバンクのパッドの入れ替え・削除など）。</summary>
    private void EndLoopInBank(int bank)
    {
        if (_loopVisualKey >= 0 && PlaybackController.BankOfKey(_loopVisualKey) == bank) _loopVisualKey = -1;
        if (_loopAudioKey  >= 0 && PlaybackController.BankOfKey(_loopAudioKey)  == bank) _loopAudioKey  = -1;
        UpdateLoopBankState();
    }

    /// <summary>ループプレイで今出しているパッドなら true（紫枠で表示する）。</summary>
    private bool IsLoopKey(int key) => key >= 0 && (key == _loopVisualKey || key == _loopAudioKey);

    /// <summary>右クリックの「BGM連続再生」「MOV連続再生」「PIC連続再生」。SE はグレーアウト。</summary>
    private MenuItem CreateLoopStartItem(int key)
    {
        var pad = PadAt(key);
        bool se = pad == null || pad.Category == AudioCategory.SE;
        var item = new MenuItem
        {
            // 文字列リソースは「{」で始められないため、カテゴリ名はコードで前に付ける
            Header    = se ? L.S("Str_CM_ContinuousSuffix").Trim() : KindName(pad!) + L.S("Str_CM_ContinuousSuffix"),
            IsEnabled = !se && !string.IsNullOrEmpty(pad!.FilePath)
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

    private static string KindName(PadSettings pad) => pad.Category switch
    {
        AudioCategory.Movie   => "MOV",
        AudioCategory.Picture => "PIC",
        _                     => "BGM"
    };

    /// <summary>そこで連続再生が事実上止まるパッドか（最終フレームで止める・再生終了位置が空欄の静止画）。
    /// ループ設定のパッドは v2.2.1〜 通常再生にして先へ進むので、ここには含めない。</summary>
    private static bool EndsLoopChain(PadSettings? pad) =>
        pad == null
        || pad.AfterPlayback == AfterPlaybackBehavior.FreezeLastFrame
        || (IsImageFile(pad.FilePath) && pad.EndPositionSec <= 0f);

    /// <summary>連続再生でループ設定のパッドを出すとき、ループしないようにする（静止画は対象外）。してあれば true。</summary>
    private bool SuppressLoopForChain(PadSettings pad)
    {
        bool suppress = pad.AfterPlayback == AfterPlaybackBehavior.Loop && !IsImageFile(pad.FilePath);
        pad.SuppressLoop = suppress;
        return suppress;
    }

    private void NotifyLoopSuppressed(int key, PadSettings pad)
    {
        Logger.Log($"[Loop] key={key} is set to loop: play once");
        SetInfo2Error(L.F("Str_Info_LoopSuppressed", KindName(pad))); // 設定と違う再生になるので警告色で知らせる（YES/NO は出さない）
    }

    // ------------------------------------------------------------------
    // 開始・終了
    // ------------------------------------------------------------------
    private void StartBankLoop(int key)
    {
        int bank = PlaybackController.BankOfKey(key);
        var pad  = PadAt(key);
        if (pad == null || pad.Category == AudioCategory.SE || !LoopPadUsable(key)) return;

        // 回っている連続再生のうち、新しく始めるものとぶつかるものだけ終える（再生中のパッドは普通の再生として続く）
        //   BGM → 音の連続再生と MOV の連続再生（BGM と MOV は同時に鳴らさない）、PIC → 絵の連続再生、MOV → 両方
        LoopKind kind;
        if (pad.Category == AudioCategory.BGM)
        {
            kind = LoopKind.Audio;
            _loopAudioKey = -1;
            if (_loopVisualIsMov) _loopVisualKey = -1;
        }
        else
        {
            kind = LoopKind.Visual;
            _loopVisualKey   = -1;
            _loopVisualIsMov = pad.Category == AudioCategory.Movie;
            if (_loopVisualIsMov) _loopAudioKey = -1;
        }
        Logger.Log($"[Loop] start bank={bank} key={key} kind={kind} cat={pad.Category}");

        if (!EndsLoopChain(pad)) SetInfo2(L.F("Str_Info_LoopStarted", BankNames[bank], KindName(pad)));
        StartLoopPad(kind, key); // ループ設定のパッドなら、開始のお知らせを「通常再生にします」で置き換える
        UpdateLoopBankState();
    }

    /// <summary>その種類の連続再生で次のパッドを出す。連続再生が事実上止まるパッドなら、出したうえでその種類の連続再生を終える。</summary>
    private void StartLoopPad(LoopKind kind, int key)
    {
        SetLoopKey(kind, key);
        if (key < 0) return;
        var pad = PadAt(key)!;
        Logger.Log($"[Loop] {kind} next key={key}");
        bool suppressed = SuppressLoopForChain(pad);
        TriggerPadWithMovie(key, fromLoop: true);
        if (suppressed) NotifyLoopSuppressed(key, pad);
        if (EndsLoopChain(pad))
        {
            Logger.Log($"[Loop] {kind} ends at key={key} (freeze / image without end)");
            SetLoopKey(kind, -1);
        }
    }

    private void SetLoopKey(LoopKind kind, int key)
    {
        if (kind == LoopKind.Visual) _loopVisualKey = key;
        else                         _loopAudioKey  = key;
    }

    /// <summary>
    /// BANK 見出しの右に、回っているループを表示する（なければ空）。
    /// 同じバンクなら「↻ LOOP  Bank B（PIC・BGM）」、別々のバンクなら「↻ LOOP  Bank B（PIC）・Bank C（BGM）」。
    /// </summary>
    private void UpdateLoopStatusLabel()
    {
        string sep = L.S("Str_Info_LoopStatusSep");
        string BankName(int b) => _project.Banks[b].BankLabel ?? $"Bank {BankNames[b]}";
        // 文字列リソースは「{」で始めると XAML の読み込みで失敗するため、バンク名はコードで前に付ける
        string Entry(int b, string kinds) => BankName(b) + L.F("Str_Info_LoopEntry", kinds);

        int vb = _loopVisualKey >= 0 ? PlaybackController.BankOfKey(_loopVisualKey) : -1;
        int ab = _loopAudioKey  >= 0 ? PlaybackController.BankOfKey(_loopAudioKey)  : -1;
        string visual = _loopVisualIsMov ? "MOV" : "PIC";
        var entries = new List<string>();
        if (vb >= 0 && vb == ab) entries.Add(Entry(vb, visual + sep + "BGM"));
        else
        {
            if (vb >= 0) entries.Add(Entry(vb, visual));
            if (ab >= 0) entries.Add(Entry(ab, "BGM"));
        }
        string text = entries.Count > 0 ? L.F("Str_Info_LoopStatus", string.Join(sep, entries)) : "";
        if (LoopStatusLabel.Text != text) LoopStatusLabel.Text = text;
    }

    /// <summary>ループの状態が変わったら、バンクボタンの紫枠と BANK 見出しの表示を更新する。</summary>
    private void UpdateLoopBankState()
    {
        int mask = 0;
        for (int b = 0; b < ProjectData.BankCount; b++)
            if (IsLoopBank(b)) mask |= 1 << b;
        UpdateLoopStatusLabel();
        if (mask != _loopBankMask)
        {
            Logger.Log($"[Loop] banks 0x{_loopBankMask:X2} -> 0x{mask:X2}");
            _loopBankMask = mask;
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
        if (!AnyLoop) return;

        // 連続再生中のパッド（紫）: 再生中タップと同じ。一時停止・再開なら連続再生は続け、止めるならその種類の連続再生を終える
        if (IsLoopKey(key))
        {
            bool pauseTap = !fadeOut && !stopImmediate
                            && pad?.TapBehavior == TapBehavior.PauseResume && !IsImageFile(pad.FilePath)
                            && StateAt(key) is PadPlayState.Playing or PadPlayState.Paused;
            if (!pauseTap) EndLoopChainOf(key);
            return;
        }

        if (pad == null || string.IsNullOrEmpty(pad.FilePath) || fadeOut || stopImmediate) return;

        // 新しく出すパッド: そのループのバンクの同じ種類なら、そこへ飛んでループを続ける。
        // それ以外は排他のルールどおり（BGM → 音のループ・MOV のループを終える、MOV → すべて終える、PIC → 絵のループを終える）
        int  bank       = PlaybackController.BankOfKey(key);
        bool inVisualBank = _loopVisualKey >= 0 && PlaybackController.BankOfKey(_loopVisualKey) == bank;
        bool inAudioBank  = _loopAudioKey  >= 0 && PlaybackController.BankOfKey(_loopAudioKey)  == bank;
        switch (pad.Category)
        {
            case AudioCategory.BGM:
                if (inAudioBank) { JumpLoop(LoopKind.Audio, key, pad); return; }
                _loopAudioKey = -1;
                if (_loopVisualIsMov) _loopVisualKey = -1;
                break;
            case AudioCategory.Movie:
                if (inVisualBank && _loopVisualIsMov) { JumpLoop(LoopKind.Visual, key, pad); return; }
                _loopVisualKey = -1;
                _loopAudioKey  = -1;
                break;
            case AudioCategory.Picture:
                if (inVisualBank && !_loopVisualIsMov) { JumpLoop(LoopKind.Visual, key, pad); return; }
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
        // 連続再生に加わるので、ループ設定なら通常再生にする（呼び出し元がこのあと再生する）
        if (SuppressLoopForChain(pad)) NotifyLoopSuppressed(key, pad);
        UpdateLoopBankState();
    }

    // ------------------------------------------------------------------
    // 進行（UI タイマーから 30fps で呼ばれる）
    // ------------------------------------------------------------------
    private void TickBankLoop()
    {
        if (!AnyLoop) return;
        TickVisualLoop();
        TickAudioLoop();
        UpdateLoopBankState();
    }

    /// <summary>絵の連続再生: 今のパッドが完全に消えたら（終了位置のフェードアウトが終わってから）次を出す。</summary>
    private void TickVisualLoop()
    {
        int v = _loopVisualKey;
        if (v < 0 || IsVisualLoopPadActive(v)) return;
        int next = FindNextLoopPad(PlaybackController.BankOfKey(v), PlaybackController.PadOfKey(v), LoopKind.Visual);
        StartLoopPad(LoopKind.Visual, next);
    }

    private bool IsVisualLoopPadActive(int key)
    {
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
        if (a < 0) return;
        var st = StateAt(a);
        if (st is PadPlayState.Playing or PadPlayState.Paused) return;

        int next = FindNextLoopPad(PlaybackController.BankOfKey(a), PlaybackController.PadOfKey(a), LoopKind.Audio);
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
