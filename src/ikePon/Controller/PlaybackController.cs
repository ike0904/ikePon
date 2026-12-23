using ikePon.Audio;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon.Controller;

/// <summary>
/// UIとAudioEngineを繋ぐコントローラ。
/// パッドトリガー・排他制御・インターロックを担当する。
/// </summary>
public sealed class PlaybackController
{
    private readonly AudioEngine _engine;
    private readonly AppSettings _settings;
    private readonly FileGainDatabase _gainDb;

    // 排他スロットごとに現在再生中のパッドインデックス（-1=なし）
    // MOV と BGM は同じスロット（同時に鳴らさない）。PIC は音声を持たないため BGM と共存できる
    private readonly int[] _activePad = [-1, -1, -1]; // [MOV/BGM, SE, PIC]

    private static int SlotOf(AudioCategory cat) => cat switch
    {
        AudioCategory.SE      => 1,
        AudioCategory.Picture => 2,
        _                     => 0 // BGM / Movie
    };

    // インターロック: 前回トリガー時刻 [bank, pad]
    private readonly long[,] _lastTick = new long[ProjectData.BankCount, BankData.PadCount];

    private ProjectData? _project;
    private int _loadingCount; // アクティブバンクのロード中カウンタ

    // アクティブバンクのロード開始/完了通知（UIスレッドから呼び出し）
    public event Action? BankLoadStarted;
    public event Action? BankLoadCompleted;

    public PlaybackController(AudioEngine engine, AppSettings settings, FileGainDatabase gainDb)
    {
        _engine = engine;
        _settings = settings;
        _gainDb = gainDb;
    }

    public void SetProject(ProjectData project, Action? onComplete = null)
    {
        _project = project;
        _engine.ActiveBank = project.ActiveBankIndex;
        LoadBank(project.ActiveBankIndex, onComplete);
    }

    // ------------------------------------------------------------------
    // バンク読み込み（バックグラウンドで非同期実行）
    // ------------------------------------------------------------------
    public void LoadBank(int bankIndex, Action? onComplete = null)
    {
        if (_project == null) return;
        var bank = _project.Banks[bankIndex];

        // カテゴリ設定を先に更新（同期）
        for (int p = 0; p < BankData.PadCount; p++)
        {
            bank.Pads[p].NormalizeCategory();
            _engine.SetPadCategory(bankIndex, p, bank.Pads[p].Category);
        }

        bool isActive = bankIndex == _engine.ActiveBank;
        if (isActive)
        {
            if (System.Threading.Interlocked.Increment(ref _loadingCount) == 1)
                BankLoadStarted?.Invoke(); // ローディング開始（UIスレッドから呼ばれる前提）
        }

        Task.Run(() =>
        {
            for (int p = 0; p < BankData.PadCount; p++)
            {
                var pad = bank.Pads[p];
                var src = _engine.GetSource(bankIndex, p);

                if (string.IsNullOrEmpty(pad.FilePath))
                {
                    src.Unload();
                    continue;
                }

                if (src.FilePath != pad.FilePath)
                    src.Load(pad.FilePath, _settings.PreloadThresholdSeconds,
                        _gainDb.GetGain(pad.FilePath), pad.PadGain);
            }
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                if (isActive && System.Threading.Interlocked.Decrement(ref _loadingCount) == 0)
                    BankLoadCompleted?.Invoke();
                onComplete?.Invoke();
            });
        });
    }

    // ------------------------------------------------------------------
    // パッドトリガー（UIスレッドから）
    // ------------------------------------------------------------------
    public void TriggerPad(int padIndex, bool fadeOut = false, bool stopImmediate = false, float startSecOverride = -1f)
    {
        if (_project == null) return;

        int bank = _engine.ActiveBank;

        var pad = _project.Banks[bank].Pads[padIndex];
        if (string.IsNullOrEmpty(pad.FilePath)) return;

        var src = _engine.GetSource(bank, padIndex);
        if (src.FilePath == null) return;

        // Ctrl: 即座に停止（インターロック対象外：停止操作は常に受け付ける）
        if (stopImmediate)
        {
            src.StopImmediate();
            return;
        }

        // インターロック確認（再生・フェードアウト操作のみ対象）
        long now = Environment.TickCount64;
        if (now - _lastTick[bank, padIndex] < (long)_settings.InterLockMs)
            return;
        _lastTick[bank, padIndex] = now;

        // Shift: フェードアウト
        if (fadeOut)
        {
            src.Stop(_settings.LongFadeDuration);
            return;
        }

        int catIdx = SlotOf(pad.Category);

        // 同スロット（MOV/BGM は共通）の別パッドが再生中/フェードアウト中なら即座に停止。
        // BGM 再生中にフェードイン ON の BGM を出したときは、旧 BGM をフェードアウトさせながら重ねる（クロスフェード、v2.1.2〜）
        int prev = _activePad[catIdx];
        bool crossfade = false;
        if (prev >= 0 && prev != padIndex)
        {
            var prevSrc = _engine.GetSource(bank, prev);
            crossfade = CanCrossfade(bank, prev, pad);
            if (crossfade) prevSrc.Stop(_settings.FadeInDuration);
            else           prevSrc.StopImmediate();
        }

        // _activePad 管理外でフェードアウト中の同スロットパッドも即座に停止（クロスフェード時は BGM のフェードアウトを続ける）
        StopFadingInSlot(bank, padIndex, catIdx, keepBgm: crossfade || IsCrossfadeIn(pad));

        _activePad[catIdx] = padIndex;

        // MOVIE/BGM: 同パッドを再押しした場合はTapBehaviorによる処理
        bool isSamePad = prev == padIndex;
        bool isMovieBgm = pad.Category != AudioCategory.SE; // MOV / BGM / PIC（音無し動画）
        if (isSamePad && isMovieBgm && src.State != PadPlayState.Idle)
        {
            if (pad.TapBehavior == TapBehavior.PauseResume)
            {
                if (src.State == PadPlayState.Playing) src.Pause();
                else if (src.State == PadPlayState.Paused) src.Resume();
                return; // _activePad[catIdx] はそのまま（一時停止中も「アクティブ」）
            }
            StopByTap(src, pad);
            _activePad[catIdx] = -1;
            return;
        }

        bool shouldLoop = pad.AfterPlayback == AfterPlaybackBehavior.Loop
                       && pad.Category != AudioCategory.SE;
        float startSec = startSecOverride >= 0f ? startSecOverride : pad.StartPositionSec;
        src.Trigger(startSec, pad.EndPositionSec, 0.0f, shouldLoop, pad.LoopStartSec,
                    FadeInSecOf(pad), EndFadeSecOf(pad));
    }

    /// <summary>パッドのフェードイン時間（フェードイン OFF なら 0）。</summary>
    public float FadeInSecOf(PadSettings pad) => pad.FadeIn ? _settings.FadeInDuration : 0f;

    /// <summary>最後まで再生した後「フェードアウト」が再生開始位置・フェードインと重ならないか（fadeIn は判定に使う ON/OFF）。</summary>
    public bool FadeOutFits(PadSettings pad, bool fadeIn, float totalSec) =>
        PadSettings.FadeOutFits(pad.StartPositionSec, pad.EndPositionSec, totalSec, fadeIn,
                                _settings.FadeInDuration, Math.Max(_settings.LongFadeDuration, 0.01f));

    /// <summary>「そのまま終了」でフェードアウト ON のときのフェード時間（それ以外なら 0）。</summary>
    public float EndFadeSecOf(PadSettings pad) =>
        pad.FadeOut && pad.AfterPlayback == AfterPlaybackBehavior.Stop ? Math.Max(_settings.LongFadeDuration, 0.01f) : 0f;

    /// <summary>映像ウィンドウに渡す終了時の挙動（「そのまま終了」でフェードアウト ON なら FadeOut）。</summary>
    public static AfterPlaybackBehavior VideoAfterOf(PadSettings pad) =>
        pad.AfterPlayback == AfterPlaybackBehavior.Stop && pad.FadeOut ? AfterPlaybackBehavior.FadeOut : pad.AfterPlayback;

    /// <summary>再生中タップ「停止」のフェード時間（フェードアウト OFF ならカットアウト＝0）。</summary>
    public float TapStopSecOf(PadSettings pad) => pad.FadeOut ? Math.Max(_settings.LongFadeDuration, 0.01f) : 0f;

    private void StopByTap(PadAudioSource src, PadSettings pad)
    {
        float sec = TapStopSecOf(pad);
        if (sec > 0f) src.Stop(sec);
        else          src.StopImmediate();
    }

    /// <summary>新しいパッドがクロスフェードで入る BGM（フェードイン ON）か。</summary>
    private static bool IsCrossfadeIn(PadSettings pad) => pad.Category == AudioCategory.BGM && pad.FadeIn;

    /// <summary>再生中の BGM（prev）から、フェードイン ON の BGM（pad）へクロスフェードできるか。</summary>
    private bool CanCrossfade(int bank, int prev, PadSettings pad) =>
        IsCrossfadeIn(pad)
        && _project!.Banks[bank].Pads[prev].Category == AudioCategory.BGM
        && _engine.GetSource(bank, prev).State == PadPlayState.Playing;

    /// <summary>指定パッドをフェードアウトする（インターロック対象外。黒を通した切り替え用）。</summary>
    public void FadeOutPad(int padIndex, float sec)
    {
        if (_project == null) return;
        int bank = _engine.ActiveBank;
        _engine.GetSource(bank, padIndex).Stop(sec);
        int slot = SlotOf(_project.Banks[bank].Pads[padIndex].Category);
        if (_activePad[slot] == padIndex) _activePad[slot] = -1;
    }

    // ------------------------------------------------------------------
    // PAUSE ボタン：MOV/BGM の一時停止・再開
    // ------------------------------------------------------------------
    public void PauseAllMovieBgm()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            var src = _engine.GetSource(bank, p);
            if (src.State == PadPlayState.Playing)
            {
                var cat = _project?.Banks[bank].Pads[p].Category;
                if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture)
                    src.Pause();
            }
        }
    }

    public void ResumeAllPaused()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            var src = _engine.GetSource(bank, p);
            if (src.State == PadPlayState.Paused)
                src.Resume();
        }
    }

    public void ForcePauseResumePad(int padIndex)
    {
        var src = _engine.GetSource(_engine.ActiveBank, padIndex);
        if (src.State == PadPlayState.Playing)       src.Pause();
        else if (src.State == PadPlayState.Paused)   src.Resume();
    }

    /// <summary>現在アクティブな MOV/BGM/SE パッドの再生数を返す（UI グレーアウト判定用）。</summary>
    public bool HasAnyPlaying()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            var st = _engine.GetSource(bank, p).State;
            if (st == PadPlayState.Playing || st == PadPlayState.FadingOut || st == PadPlayState.Paused)
                return true;
        }
        return false;
    }

    /// <summary>SE 以外（MOV/BGM）で Paused 状態のパッドがあるか（PAUSE ボタン枠色判定）。</summary>
    public bool HasMovieBgmPaused()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            if (_engine.GetSource(bank, p).State != PadPlayState.Paused) continue;
            var cat = _project?.Banks[bank].Pads[p].Category;
            if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture) return true;
        }
        return false;
    }

    /// <summary>SE 以外（MOV/BGM）の再生中パッドがあるか（PAUSE ボタン活性判定）。</summary>
    public bool HasMovieBgmPlaying()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            var st = _engine.GetSource(bank, p).State;
            if (st != PadPlayState.Playing && st != PadPlayState.Paused) continue;
            var cat = _project?.Banks[bank].Pads[p].Category;
            if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // パニック
    // ------------------------------------------------------------------
    public void PanicFadeAll()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
            _engine.GetSource(bank, p).Stop(_settings.LongFadeDuration);
        ResetActivePads();
    }

    /// <summary>一時停止中のパッドのみを即座に停止する（ALL FADE 中 PAUSE 解除用）。</summary>
    public void StopPausedPads()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            var src = _engine.GetSource(bank, p);
            if (src.State == PadPlayState.Paused)
                src.StopImmediate();
        }
        ResetActivePads();
    }

    /// <summary>新規動画再生の前処理。同カテゴリの既存パッドを停止しactivePadを更新する。
    /// 音声の開始（Trigger）はVideoShown後に呼び出し元が行う。
    /// インターロックで弾かれた場合は false を返す。</summary>
    public bool PrepareMovieAudio(int padIndex)
    {
        if (_project == null) return false;
        int bank = _engine.ActiveBank;

        long now = Environment.TickCount64;
        if (now - _lastTick[bank, padIndex] < (long)_settings.InterLockMs) return false;
        _lastTick[bank, padIndex] = now;

        // MOV は BGM と共通スロット → 再生中の BGM も停止。PIC（音無し動画）は BGM と共存
        int catIdx = SlotOf(_project.Banks[bank].Pads[padIndex].Category);
        int prev   = _activePad[catIdx];
        if (prev >= 0 && prev != padIndex)
            _engine.GetSource(bank, prev).StopImmediate();

        StopFadingInSlot(bank, padIndex, catIdx);

        // 映像面は 1 つ: 別スロットの動画パッド（MOV ⇔ PIC 動画）も停止
        StopVideoPads(bank, padIndex);

        _activePad[catIdx] = padIndex;
        return true;
    }

    private void StopFadingInSlot(int bank, int exceptPad, int slot, bool keepBgm = false)
    {
        for (int p = 0; p < BankData.PadCount; p++)
        {
            if (p == exceptPad) continue;
            var ps  = _engine.GetSource(bank, p);
            var cat = _project!.Banks[bank].Pads[p].Category;
            if (ps.State == PadPlayState.FadingOut && SlotOf(cat) == slot
                && !(keepBgm && cat == AudioCategory.BGM))
                ps.StopImmediate();
        }
    }

    /// <summary>動画パッド（MOV / PIC 動画）の音声ソースをすべて即停止する（静止画表示時）。</summary>
    public void StopMovieAudioPads()
    {
        if (_project == null) return;
        StopVideoPads(_engine.ActiveBank, -1);
    }

    private void StopVideoPads(int bank, int exceptPad)
    {
        for (int p = 0; p < BankData.PadCount; p++)
        {
            if (p == exceptPad) continue;
            var src = _engine.GetSource(bank, p);
            var ps  = _project!.Banks[bank].Pads[p];
            if (src.State != PadPlayState.Idle && ps.IsVideo)
            {
                src.StopImmediate();
                int slot = SlotOf(ps.Category);
                if (_activePad[slot] == p) _activePad[slot] = -1;
            }
        }
    }

    public void PanicStopAll()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
            _engine.GetSource(bank, p).StopImmediate();
        ResetActivePads();
    }

    private void ResetActivePads()
    {
        for (int i = 0; i < _activePad.Length; i++) _activePad[i] = -1;
    }

    // ------------------------------------------------------------------
    // バンク切り替え
    // ------------------------------------------------------------------
    public void SwitchBank(int bankIndex)
    {
        if (_project == null) return;
        StopAllCurrentBank();
        _engine.ActiveBank = bankIndex;
        _project.ActiveBankIndex = bankIndex;
        LoadBank(bankIndex);
        ResetActivePads();
    }

    private void StopAllCurrentBank()
    {
        int bank = _engine.ActiveBank;
        for (int p = 0; p < BankData.PadCount; p++)
            _engine.GetSource(bank, p).StopImmediate();
    }

    // ------------------------------------------------------------------
    // 状態取得（UI更新用 – UIスレッドから）
    // ------------------------------------------------------------------
    public PadPlayState GetPadState(int padIndex)
        => _engine.GetSource(_engine.ActiveBank, padIndex).State;

    public float GetPadPosition(int padIndex)
        => _engine.GetSource(_engine.ActiveBank, padIndex).PlaybackPosition;

    public float GetPadFadeGain(int padIndex)
        => _engine.GetSource(_engine.ActiveBank, padIndex).FadeGain;

    public PadSettings? GetPadSettings(int padIndex)
        => _project?.Banks[_engine.ActiveBank].Pads[padIndex];

    public float GetPadTotalTime(int padIndex)
        => _engine.GetSource(_engine.ActiveBank, padIndex).FileTotalSec;

    public void UpdatePadGain(int padIndex, float padGain)
        => _engine.GetSource(_engine.ActiveBank, padIndex).UpdateGain(1.0f, padGain);

    public int ActiveBank => _engine.ActiveBank;

    // ボリューム
    public float MasterVolume { get => _engine.MasterVolume; set => _engine.MasterVolume = value; }
    public float BgmVolume    { get => _engine.BgmVolume;    set => _engine.BgmVolume = value; }
    public float SeVolume     { get => _engine.SeVolume;     set => _engine.SeVolume = value; }
    public float MovieVolume  { get => _engine.MovieVolume;  set => _engine.MovieVolume = value; }

    // ミュート
    public bool MuteMaster { get => _engine.MuteMaster; set => _engine.MuteMaster = value; }
    public bool MuteBgm    { get => _engine.MuteBgm;    set => _engine.MuteBgm    = value; }
    public bool MuteSe     { get => _engine.MuteSe;     set => _engine.MuteSe     = value; }
    public bool MuteMovie  { get => _engine.MuteMovie;  set => _engine.MuteMovie  = value; }

    // TALK（BGM/MOVIE の声帯域カット）
    public bool  TalkActive { get => _engine.TalkActive; set => _engine.TalkActive = value; }
    public float TalkDepth  { get => _engine.TalkDepth;  set => _engine.TalkDepth  = value; }

    /// <summary>映像表示タイミングに合わせて Movie パッドの音声位置を補正する（映像→音声同期用）。</summary>
    public void SeekMoviePadToSec(int padIndex, double targetSec)
    {
        var src = _engine.GetSource(_engine.ActiveBank, padIndex);
        if (src.State != PadPlayState.Idle)
            src.SeekToSec((float)targetSec);
    }

    // WASAPIバッファを強制フラッシュ（ハードウェアループ解除）
    public void FlushOutput() => _engine.FlushOutput();
}
