using ikePon.Audio;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon.Controller;

/// <summary>
/// UIとAudioEngineを繋ぐコントローラ。
/// パッドトリガー・排他制御・インターロックを担当する。
/// v2.1.3〜: 再生中のパッドは表示中のバンクに限らない（バンクを切り替えても再生は続く）。
/// パッドは「キー」＝ bank * PadCount + pad の通し番号で扱う。GetPadState(i) などパッド番号だけを取るものは表示中のバンク。
/// </summary>
public sealed class PlaybackController
{
    private readonly AudioEngine _engine;
    private readonly AppSettings _settings;

    // 排他スロットごとに現在再生中のパッドのキー（-1=なし）。バンクをまたいで排他する
    // MOV と BGM は同じスロット（同時に鳴らさない）。PIC は音声を持たないため BGM と共存できる
    private readonly int[] _activePad = [-1, -1, -1]; // [MOV/BGM, SE, PIC]

    public const int KeyCount = ProjectData.BankCount * BankData.PadCount;
    public static int Key(int bank, int pad) => bank * BankData.PadCount + pad;
    public static int BankOfKey(int key) => key / BankData.PadCount;
    public static int PadOfKey(int key) => key % BankData.PadCount;

    private static int SlotOf(AudioCategory cat) => cat switch
    {
        AudioCategory.SE      => 1,
        AudioCategory.Picture => 2,
        _                     => 0 // BGM / Movie
    };

    // インターロック: 前回トリガー時刻 [bank, pad]
    private readonly long[,] _lastTick = new long[ProjectData.BankCount, BankData.PadCount];

    private ProjectData? _project;
    private readonly int[] _bankLoadingCount = new int[ProjectData.BankCount]; // バンクごとの読み込み中の数
    private int _loadGeneration; // プロジェクトを差し替えたら増やす（裏で読んでいる残りのバンクを打ち切る）
    private readonly object _loadLock = new(); // 同じパッドを 2 つのスレッドで同時に読まないようにする
    private readonly bool[] _bankLoaded = new bool[ProjectData.BankCount];

    // バンクの読み込みの開始・完了の通知（UI スレッドで呼ばれる）。表示中のバンクのグレーアウトの判定に使う
    public event Action? BankLoadStateChanged;

    /// <summary>そのバンクがまだ読み終わっていない・読み込み中なら true（表示中ならパッドをグレーアウトする）。</summary>
    public bool IsBankLoading(int bankIndex) =>
        System.Threading.Volatile.Read(ref _bankLoadingCount[bankIndex]) > 0 || !_bankLoaded[bankIndex];

    /// <summary>
    /// 読み込みの進み具合（v3.0.8〜。KEYPAD の見出しの表示用）。Total は全バンクの音声・動画のパッドの数（プロジェクトを開いた時点で決まる）、
    /// Done は最後まで読み終えた数。読めなかったファイルは Total から外す。全部読み終えたら Done == Total
    /// </summary>
    public (int Done, int Total) LoadStatus()
    {
        var project = _project;
        if (project == null) return (0, 0);
        int done = 0, total = 0;
        for (int b = 0; b < ProjectData.BankCount; b++)
        {
            bool bankDone = _bankLoaded[b] && System.Threading.Volatile.Read(ref _bankLoadingCount[b]) == 0;
            for (int p = 0; p < BankData.PadCount; p++)
            {
                string? f = project.Banks[b].Pads[p].FilePath;
                if (string.IsNullOrEmpty(f) || PadSettings.IsImagePath(f) || PadSettings.IsSlideShowPath(f)) continue;
                var src = _engine.GetSource(b, p);
                bool loaded = src.FilePath == f;
                if (!loaded && bankDone) continue; // 読めなかった
                total++;
                if (loaded && src.IsFullyLoaded) done++;
            }
        }
        return (done, total);
    }

    public PlaybackController(AudioEngine engine, AppSettings settings)
    {
        _engine = engine;
        _settings = settings;
    }

    /// <summary>
    /// プロジェクトを設定する。表示中のバンクを先に読み込み（読み終えたら操作可能）、
    /// 残りのバンクは裏で順に読み込む（v2.1.3〜。本番でバンクを切り替えたときに「読み込み中」が出ないように）。
    /// </summary>
    public void SetProject(ProjectData project, Action? onComplete = null)
    {
        _project = project;
        _engine.ActiveBank = project.ActiveBankIndex;
        int gen = ++_loadGeneration;
        Array.Clear(_bankLoaded);

        // 全バンクを鳴らせるので、カテゴリは全バンク分を先に設定する（同期）
        for (int b = 0; b < ProjectData.BankCount; b++)
            UpdateBankCategories(b);

        LoadBank(project.ActiveBankIndex, () =>
        {
            onComplete?.Invoke();
            PreloadOtherBanks(gen);
        });
    }

    /// <summary>
    /// Undo / Redo の前に呼ぶ（v2.3.3〜）: 読み込み済みの音声ソースを、復元するプロジェクトで同じファイルを持つパッドの位置へ移す。
    /// パッドの並べ替え（挿入・入れ替え・バンク入れ替えなど）を戻しても、SetProject でファイルを読み直さずに済む。
    /// </summary>
    public void ReuseLoadedSources(ProjectData restored)
    {
        ++_loadGeneration; // 裏で読んでいる残りのバンクを打ち切る（このあと SetProject で読み直しを始める）
        lock (_loadLock)
        {
            string? Want(int b, int p) => restored.Banks[b].Pads[p].FilePath is { Length: > 0 } f ? f : null;
            int moved = 0;
            for (int b = 0; b < ProjectData.BankCount; b++)
            for (int p = 0; p < BankData.PadCount; p++)
            {
                string? want = Want(b, p);
                if (want == null || _engine.GetSource(b, p).FilePath == want) continue;
                // そのファイルを読み込み済みで、その場所では使わないソースを探して持ってくる
                for (int b2 = 0; b2 < ProjectData.BankCount; b2++)
                for (int q = 0; q < BankData.PadCount; q++)
                {
                    if (b2 == b && q == p) continue;
                    string? have = _engine.GetSource(b2, q).FilePath;
                    if (have != want || Want(b2, q) == have) continue;
                    _engine.SwapSourcesAt(b, p, b2, q);
                    moved++;
                    goto next;
                }
                next:;
            }
            Logger.Log($"[Load] reuse loaded sources for undo/redo: moved={moved}");
        }
    }

    private void UpdateBankCategories(int bankIndex)
    {
        var bank = _project!.Banks[bankIndex];
        for (int p = 0; p < BankData.PadCount; p++)
        {
            bank.Pads[p].NormalizeCategory();
            _engine.SetPadCategory(bankIndex, p, bank.Pads[p].Category);
        }
    }

    /// <summary>表示中以外のバンクを裏で順に読み込む。途中でプロジェクトが差し替わったら打ち切る。</summary>
    private void PreloadOtherBanks(int gen)
    {
        var project = _project;
        if (project == null || gen != _loadGeneration) return;
        Task.Run(() =>
        {
            for (int b = 0; b < ProjectData.BankCount; b++)
            {
                if (gen != _loadGeneration) return;
                if (_bankLoaded[b]) continue;
                System.Threading.Interlocked.Increment(ref _bankLoadingCount[b]);
                LoadBankCore(project, b, gen);
                if (gen == _loadGeneration) _bankLoaded[b] = true;
                System.Threading.Interlocked.Decrement(ref _bankLoadingCount[b]);
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => BankLoadStateChanged?.Invoke());
            }
            Logger.Log("[Load] all banks preloaded");
        });
    }

    // ------------------------------------------------------------------
    // バンク読み込み（バックグラウンドで非同期実行）
    // ------------------------------------------------------------------
    public void LoadBank(int bankIndex, Action? onComplete = null)
    {
        if (_project == null) return;
        var project = _project;
        int gen = _loadGeneration;

        // カテゴリ設定を先に更新（同期）
        UpdateBankCategories(bankIndex);

        System.Threading.Interlocked.Increment(ref _bankLoadingCount[bankIndex]);
        BankLoadStateChanged?.Invoke(); // UI スレッドから呼ばれる前提

        Task.Run(() =>
        {
            LoadBankCore(project, bankIndex, gen);
            if (gen == _loadGeneration) _bankLoaded[bankIndex] = true;
            System.Threading.Interlocked.Decrement(ref _bankLoadingCount[bankIndex]);
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                BankLoadStateChanged?.Invoke();
                onComplete?.Invoke();
            });
        });
    }

    private void LoadBankCore(ProjectData project, int bankIndex, int gen)
    {
        var bank = project.Banks[bankIndex];
        for (int p = 0; p < BankData.PadCount; p++)
        {
            if (gen != _loadGeneration) return;
            var pad = bank.Pads[p];
            lock (_loadLock)
            {
                var src = _engine.GetSource(bankIndex, p);
                if (string.IsNullOrEmpty(pad.FilePath))
                {
                    if (src.FilePath != null) src.Unload();
                    continue;
                }

                if (src.FilePath != pad.FilePath)
                {
                    Logger.Log($"[Load] bank={bankIndex} pad={p} load {System.IO.Path.GetFileName(pad.FilePath)}");
                    src.Load(pad.FilePath, _settings.PreloadThresholdSeconds, pad.PadGain);
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // パッドトリガー（UIスレッドから）
    // ------------------------------------------------------------------
    /// <param name="loopFromStartPos">ループで戻る位置が空欄のとき、始めた位置ではなく再生開始位置へ戻す（詳細設定の試聴、v3.2.24〜）</param>
    public void TriggerPad(int key, bool fadeOut = false, bool stopImmediate = false, float startSecOverride = -1f, bool loopFromStartPos = false)
    {
        if (_project == null) return;

        int bank = BankOfKey(key), padIndex = PadOfKey(key);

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
        // フェードアウト ON の BGM の再生中にフェードイン ON の BGM を出したときは、旧 BGM をフェードアウトさせながら重ねる
        // （クロスフェード、v2.1.2〜。v2.2.1〜 旧 BGM のフェードアウト OFF・新 BGM のフェードイン OFF ならカットアウト）
        int prev = _activePad[catIdx];
        bool crossfade = false;
        if (prev >= 0 && prev != key)
        {
            var prevSrc = SourceOf(prev);
            crossfade = CanCrossfade(prev, pad);
            if (crossfade) prevSrc.Stop(_settings.FadeInDuration);
            else if (IsCrossfadeIn(pad) && prevSrc.State == PadPlayState.FadingOut && SettingsOf(prev)?.Category == AudioCategory.BGM)
            { /* フェードアウト中の BGM（ループプレイの終了位置のフェードなど）: そのままフェードアウトさせて重ねる */ }
            else prevSrc.StopImmediate();
        }

        // _activePad 管理外でフェードアウト中の同スロットパッドも即座に停止（クロスフェード時は BGM のフェードアウトを続ける）
        StopFadingInSlot(key, catIdx, keepBgm: crossfade || IsCrossfadeIn(pad));

        _activePad[catIdx] = key;

        // MOVIE/BGM: 同パッドを再押しした場合はTapBehaviorによる処理
        bool isSamePad = prev == key;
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
        src.Trigger(startSec, pad.EndPositionSec, 0.0f, shouldLoop, LoopStartOf(pad, loopFromStartPos),
                    FadeInSecOf(pad), EndFadeSecOf(pad));
    }

    /// <summary>
    /// ループで戻る位置。空欄（-1）は音声側で「始めた位置」になるので、試聴（途中から始める）では再生開始位置を渡す（v3.2.24〜。
    /// それまでは終了 5 秒前から試聴すると、最後の 5 秒をくり返していた）
    /// </summary>
    public static float LoopStartOf(PadSettings pad, bool fromStartPos) =>
        pad.LoopStartSec >= 0f || !fromStartPos ? pad.LoopStartSec : pad.StartPositionSec;

    /// <summary>パッドのフェードイン時間（フェードイン OFF なら 0）。</summary>
    public float FadeInSecOf(PadSettings pad) => pad.FadeIn ? _settings.FadeInDuration : 0f;

    /// <summary>最後まで再生した後「フェードアウト」が再生開始位置・フェードインと重ならないか（fadeIn は判定に使う ON/OFF）。</summary>
    public bool FadeOutFits(PadSettings pad, bool fadeIn, float totalSec) =>
        PadSettings.FadeOutFits(pad.StartPositionSec, pad.EndPositionSec, totalSec, fadeIn,
                                _settings.FadeInDuration, Math.Max(_settings.LongFadeDuration, 0.01f));

    /// <summary>「そのまま終了」「次の同じカテゴリを再生」でフェードアウト ON のときのフェード時間（それ以外なら 0）。</summary>
    public float EndFadeSecOf(PadSettings pad) =>
        pad.FadeOut && pad.StopsAtEnd ? Math.Max(_settings.LongFadeDuration, 0.01f) : 0f;

    /// <summary>映像ウィンドウに渡す終了時の挙動（「そのまま終了」でフェードアウト ON なら FadeOut）。
    /// 「次の同じカテゴリを再生」は映像ウィンドウでは「そのまま終了」と同じ（次を出すのは MainWindow.BankLoop）。</summary>
    public static AfterPlaybackBehavior VideoAfterOf(PadSettings pad) =>
        !pad.StopsAtEnd ? pad.AfterPlayback : pad.FadeOut ? AfterPlaybackBehavior.FadeOut : AfterPlaybackBehavior.Stop;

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

    /// <summary>再生中のフェードアウト ON の BGM（prev）から、フェードイン ON の BGM（pad）へクロスフェードできるか。</summary>
    private bool CanCrossfade(int prev, PadSettings pad) =>
        IsCrossfadeIn(pad)
        && SettingsOf(prev) is { Category: AudioCategory.BGM, FadeOut: true }
        && SourceOf(prev).State == PadPlayState.Playing;


    // ------------------------------------------------------------------
    // キー（全バンク通し番号）での取得
    // ------------------------------------------------------------------
    public PadAudioSource SourceOf(int key) => _engine.GetSource(BankOfKey(key), PadOfKey(key));
    public PadSettings? SettingsOf(int key) => _project?.Banks[BankOfKey(key)].Pads[PadOfKey(key)];
    public PadPlayState StateOf(int key) => SourceOf(key).State;

    /// <summary>そのバンクに再生中・一時停止中・フェードアウト中のパッドがあるか。</summary>
    public bool IsBankActive(int bank)
    {
        for (int p = 0; p < BankData.PadCount; p++)
            if (_engine.GetSource(bank, p).State != PadPlayState.Idle) return true;
        return false;
    }

    // ------------------------------------------------------------------
    // PAUSE ボタン：MOV/BGM の一時停止・再開（全バンク）
    // ------------------------------------------------------------------
    public void PauseAllMovieBgm()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            var src = SourceOf(k);
            if (src.State == PadPlayState.Playing)
            {
                var cat = SettingsOf(k)?.Category;
                if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture)
                    src.Pause();
            }
        }
    }

    public void ResumeAllPaused()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            var src = SourceOf(k);
            if (src.State == PadPlayState.Paused)
                src.Resume();
        }
    }

    public void ForcePauseResumePad(int key)
    {
        var src = SourceOf(key);
        if (src.State == PadPlayState.Playing)       src.Pause();
        else if (src.State == PadPlayState.Paused)   src.Resume();
    }

    /// <summary>再生中・一時停止中・フェードアウト中のパッドがあるか（全バンク）。</summary>
    public bool HasAnyPlaying()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            var st = SourceOf(k).State;
            if (st == PadPlayState.Playing || st == PadPlayState.FadingOut || st == PadPlayState.Paused)
                return true;
        }
        return false;
    }

    /// <summary>SE 以外（MOV/BGM）で Paused 状態のパッドがあるか（PAUSE ボタン枠色判定）。</summary>
    public bool HasMovieBgmPaused()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            if (SourceOf(k).State != PadPlayState.Paused) continue;
            var cat = SettingsOf(k)?.Category;
            if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture) return true;
        }
        return false;
    }

    /// <summary>SE 以外（MOV/BGM）の再生中パッドがあるか（PAUSE ボタン活性判定）。</summary>
    public bool HasMovieBgmPlaying()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            var st = SourceOf(k).State;
            if (st != PadPlayState.Playing && st != PadPlayState.Paused) continue;
            var cat = SettingsOf(k)?.Category;
            if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // パニック（全バンク）
    // ------------------------------------------------------------------
    public void PanicFadeAll()
    {
        for (int k = 0; k < KeyCount; k++)
            SourceOf(k).Stop(_settings.LongFadeDuration);
        ResetActivePads();
    }

    /// <summary>一時停止中のパッドのみを即座に停止する（ALL FADE 中 PAUSE 解除用）。</summary>
    public void StopPausedPads()
    {
        for (int k = 0; k < KeyCount; k++)
        {
            var src = SourceOf(k);
            if (src.State == PadPlayState.Paused)
                src.StopImmediate();
        }
        ResetActivePads();
    }

    /// <summary>新規動画再生の前処理。同カテゴリの既存パッドを停止しactivePadを更新する。
    /// 音声の開始（Trigger）はVideoShown後に呼び出し元が行う。
    /// インターロックで弾かれた場合は false を返す。</summary>
    public bool PrepareMovieAudio(int key)
    {
        if (_project == null) return false;
        int bank = BankOfKey(key), padIndex = PadOfKey(key);

        long now = Environment.TickCount64;
        if (now - _lastTick[bank, padIndex] < (long)_settings.InterLockMs) return false;
        _lastTick[bank, padIndex] = now;

        // MOV は BGM と共通スロット → 再生中の BGM も停止。PIC（音無し動画）は BGM と共存
        int catIdx = SlotOf(_project.Banks[bank].Pads[padIndex].Category);
        int prev   = _activePad[catIdx];
        if (prev >= 0 && prev != key)
            SourceOf(prev).StopImmediate();

        StopFadingInSlot(key, catIdx);

        // 映像面は 1 つ: 別スロットの動画パッド（MOV ⇔ PIC 動画）も停止
        StopVideoPads(key);

        _activePad[catIdx] = key;
        return true;
    }

    private void StopFadingInSlot(int exceptKey, int slot, bool keepBgm = false)
    {
        for (int k = 0; k < KeyCount; k++)
        {
            if (k == exceptKey) continue;
            var ps = SourceOf(k);
            if (ps.State != PadPlayState.FadingOut) continue;
            var cat = SettingsOf(k)!.Category;
            if (SlotOf(cat) == slot && !(keepBgm && cat == AudioCategory.BGM))
                ps.StopImmediate();
        }
    }

    /// <summary>動画パッド（MOV / PIC 動画）の音声ソースをすべて即停止する（静止画表示時）。</summary>
    public void StopMovieAudioPads()
    {
        if (_project == null) return;
        StopVideoPads(-1);
    }

    private void StopVideoPads(int exceptKey)
    {
        for (int k = 0; k < KeyCount; k++)
        {
            if (k == exceptKey) continue;
            var src = SourceOf(k);
            if (src.State == PadPlayState.Idle) continue;
            var ps = SettingsOf(k)!;
            if (ps.IsVideo)
            {
                src.StopImmediate();
                int slot = SlotOf(ps.Category);
                if (_activePad[slot] == k) _activePad[slot] = -1;
            }
        }
    }

    public void PanicStopAll()
    {
        for (int k = 0; k < KeyCount; k++)
            SourceOf(k).StopImmediate();
        ResetActivePads();
    }

    private void ResetActivePads()
    {
        for (int i = 0; i < _activePad.Length; i++) _activePad[i] = -1;
    }

    // ------------------------------------------------------------------
    // バンク切り替え（v2.1.3〜 再生中でも切り替えられ、再生は止めない）
    // ------------------------------------------------------------------
    public void SwitchBank(int bankIndex)
    {
        if (_project == null) return;
        _engine.ActiveBank = bankIndex;
        _project.ActiveBankIndex = bankIndex;
        if (!_bankLoaded[bankIndex]) LoadBank(bankIndex); // 裏の読み込みがまだなら先に読む
    }

    // ------------------------------------------------------------------
    // 状態取得（UI更新用 – UIスレッドから。表示中のバンク）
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
        => _engine.GetSource(_engine.ActiveBank, padIndex).UpdateGain(padGain);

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

    // WASAPIバッファを強制フラッシュ（ハードウェアループ解除）
    public void FlushOutput() => _engine.FlushOutput();
}
