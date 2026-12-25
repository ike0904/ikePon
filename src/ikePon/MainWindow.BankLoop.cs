using ikePon.Audio;
using ikePon.Controller;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon;

/// <summary>
/// 「最後まで再生した後」＝「次の同じカテゴリを再生」（v2.3.1〜。v2.1.3〜v2.3.0 の右クリック「連続再生」を置き換え）。
/// そのパッドが最後まで再生したら、同じバンクの同じカテゴリの次のパッド（左→右・上→下、16 番の次は 1 番）を出す。
/// ほかのカテゴリ・ファイルなしのパッドは飛ばす。次のパッドも「次を再生」ならさらに続き、それ以外（停止・ループなど）ならそのパッドの設定どおりに終わる。
/// 絵（MOV または PIC）と音（BGM）は別々に進む（PIC と BGM は同時に回せる。BGM と MOV は同時に鳴らさない）。SE は対象外。
/// 枠の色は普通の再生と同じ黄色（v2.3.0 までの紫は廃止）。
/// </summary>
public partial class MainWindow
{
    private int  _loopVisualKey = -1;  // 絵（MOV または PIC）で「次を再生」のパッドとして今出しているキー（-1 = なし）
    private int  _loopAudioKey  = -1;  // 音（BGM）で「次を再生」のパッドとして今鳴らしているキー（-1 = なし）
    private bool _loopVisualIsMov;     // 絵が MOV なら true、PIC なら false

    private enum LoopKind { Visual, Audio }

    private bool AnyLoop => _loopVisualKey >= 0 || _loopAudioKey >= 0;

    private static bool IsPlayNext(PadSettings? pad) =>
        pad != null && pad.AfterPlayback == AfterPlaybackBehavior.PlayNext && pad.Category != AudioCategory.SE;

    private static LoopKind KindOf(PadSettings pad) =>
        pad.Category == AudioCategory.BGM ? LoopKind.Audio : LoopKind.Visual;

    /// <summary>そのバンクで進んでいる「次を再生」だけを終える（そのバンクのパッドの入れ替え・削除など）。</summary>
    private void EndLoopInBank(int bank)
    {
        if (_loopVisualKey >= 0 && PlaybackController.BankOfKey(_loopVisualKey) == bank) _loopVisualKey = -1;
        if (_loopAudioKey  >= 0 && PlaybackController.BankOfKey(_loopAudioKey)  == bank) _loopAudioKey  = -1;
    }

    private bool IsLoopKey(int key) => key >= 0 && (key == _loopVisualKey || key == _loopAudioKey);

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

    /// <summary>そのパッドが今出ているか（タップすると止める・一時停止する状態か）。</summary>
    private bool IsPadShowing(int key)
    {
        if (IsImageFile(PadAt(key)?.FilePath)) return _imageDisplayingKey == key;
        return StateAt(key) is PadPlayState.Playing or PadPlayState.Paused || _freezeLastFrameKey == key;
    }

    /// <summary>出したパッドが「次を再生」なら、その種類の今のパッドにする。そうでなければその種類はそこで終わり。</summary>
    private void FollowLoop(LoopKind kind, int key, PadSettings pad)
    {
        if (kind == LoopKind.Visual) _loopVisualIsMov = pad.Category == AudioCategory.Movie;
        SetLoopKey(kind, IsPlayNext(pad) ? key : -1);
    }

    private void SetLoopKey(LoopKind kind, int key)
    {
        if (kind == LoopKind.Visual) _loopVisualKey = key;
        else                         _loopAudioKey  = key;
    }

    /// <summary>ALL CUT / ALL FADE など: 「次を再生」をすべて止める。再生中のパッドは止めない。</summary>
    private void EndBankLoop()
    {
        _loopVisualKey = -1;
        _loopAudioKey  = -1;
    }

    /// <summary>そのパッドが「次を再生」で進んでいるなら、その種類だけ終える（PIC と BGM は別々に動く）。</summary>
    private void EndLoopChainOf(int key)
    {
        if (key < 0) return;
        if (key == _loopVisualKey) _loopVisualKey = -1;
        if (key == _loopAudioKey)  _loopAudioKey  = -1;
    }

    /// <summary>再生中に「最後まで再生した後」を変えたとき: 「次を再生」にしたら今の再生から続ける、ほかにしたらそこで終える。</summary>
    private void OnAfterPlaybackChangedForLoop(int key, PadSettings pad)
    {
        if (IsLoopKey(key))
        {
            if (!IsPlayNext(pad)) EndLoopChainOf(key);
        }
        else if (IsPlayNext(pad) && IsPadShowing(key))
        {
            FollowLoop(KindOf(pad), key, pad);
        }
    }

    // ------------------------------------------------------------------
    // 手で操作したとき（TriggerPadWithMovie の先頭から呼ばれる）
    // ------------------------------------------------------------------
    private void OnUserTriggerForLoop(int key, PadSettings? pad, bool fadeOut, bool stopImmediate)
    {
        // 出ているパッドのタップ・フェードアウト・カットアウト: 一時停止・再開なら続け、止めるならその種類を終える
        if (fadeOut || stopImmediate || IsPadShowing(key))
        {
            if (!IsLoopKey(key)) return;
            var st = StateAt(key);
            bool pauseTap = !fadeOut && !stopImmediate && !IsImageFile(pad?.FilePath)
                            && st is PadPlayState.Playing or PadPlayState.Paused
                            && (pad?.TapBehavior == TapBehavior.PauseResume
                                || (_isPauseAllActive && st == PadPlayState.Paused)); // PAUSE 中の個別再開
            if (!pauseTap) EndLoopChainOf(key);
            return;
        }

        if (pad == null || string.IsNullOrEmpty(pad.FilePath)) return;

        // 新しく出すパッド: 排他のルール（BGM → MOV を止める、MOV → BGM を止める）に合わせて、ぶつかる種類を終える
        switch (pad.Category)
        {
            case AudioCategory.BGM:
                if (_loopVisualIsMov) _loopVisualKey = -1;
                break;
            case AudioCategory.Movie:
                _loopAudioKey = -1;
                break;
            case AudioCategory.Picture:
                break;
            default:
                return; // SE は関係なく鳴らせる
        }
        FollowLoop(KindOf(pad), key, pad);
        if (IsLoopKey(key)) Logger.Log($"[Loop] play next from key={key} cat={pad.Category}");
    }

    // ------------------------------------------------------------------
    // 進行（UI タイマーから 30fps で呼ばれる）
    // ------------------------------------------------------------------
    private void TickBankLoop()
    {
        if (!AnyLoop) return;
        TickVisualLoop();
        TickAudioLoop();
    }

    /// <summary>次のパッドを出す（そのパッドも「次を再生」なら続け、そうでなければそこで終わり）。</summary>
    private void StartLoopPad(LoopKind kind, int key)
    {
        if (key < 0) { SetLoopKey(kind, -1); return; }
        var pad = PadAt(key)!;
        FollowLoop(kind, key, pad);
        Logger.Log($"[Loop] {kind} next key={key} continue={IsLoopKey(key)}");
        TriggerPadWithMovie(key, fromLoop: true);
    }

    /// <summary>絵: 今のパッドが完全に消えたら（終了位置のフェードアウトが終わってから）次を出す。</summary>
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
    /// 音: 今の BGM が終わったら次を鳴らす。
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
