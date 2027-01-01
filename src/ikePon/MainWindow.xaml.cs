using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ikePon.Audio;
using ikePon.Controller;
using ikePon.Model;
using ikePon.UI.Controls;
using ikePon.UI.Dialogs;
using ikePon.UI.Windows;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon;

public partial class MainWindow : Window
{
    private readonly AudioEngine _engine;
    private readonly AppSettings _settings;
    private readonly PlaybackController _playback;
    private readonly KeyboardMapper _keyMapper;
    private readonly MovieController _movieCtrl;
    private readonly MidiController _midi;
    private ProjectData _project;
    private string? _projectFilePath;
    private bool _projectDirty;
    private bool _initComplete;
    private bool _authorTitleActive;      // 起動直後のみ "by Ike-san" 表示
    private string? _assocFilePath;      // 関連付けで渡された .ikp パス
    private int _blackScreenFrames;        // 黒画面継続フレーム数（0=正常）
    private string BlackScreenMsg => L.S("Str_Info_BlackScreen");

    private readonly PadButton[] _padButtons = new PadButton[BankData.PadCount];
    private readonly Button[] _bankButtons = new Button[ProjectData.BankCount];
    private readonly VFaderControl[] _faders = new VFaderControl[4];

    private PadSettings? _clipboardPad;
    private PadSettings? _clipboardSourcePad; // コピー元のパッド（入れ替えで使う。並べ替えで動いても参照で探す）
    private bool _clipboardPadCut;            // カット（ペーストすると移動。v2.3.9〜）
    private BankData? _bankClipboardSource;   // コピー元のバンク（参照で探す）
    private bool _bankClipboardCut;
    private BankData? _bankClipboard;
    private bool[,] _missingPads = new bool[ProjectData.BankCount, BankData.PadCount];

    private static readonly HashSet<string> AudioVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".ogg", ".aac", ".m4a", ".mp4", ".mov", ".mkv", ".avi", ".wmv",
          ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };
    private static readonly HashSet<string> VideoImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".avi", ".wmv",
          ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

    // 静止画ファイル、またはスライドショーのフォルダ（v2.9.2〜。静止画パッドと同じく音声なし・映像のみ）
    private static bool IsImageFile(string? path) =>
        !string.IsNullOrEmpty(path) && (ImageExtensions.Contains(System.IO.Path.GetExtension(path)) || PadSettings.IsSlideShowPath(path));

    // 動画パッド（MOV、または PIC＝音無し動画）。静止画は含まない
    private static bool IsVideoPad(PadSettings? pad) => pad?.IsVideo == true;

    // DISPLAY に出しているスライドショー（フォルダ・番目・枚数。出していなければ null, 0, 0）。v2.9.2〜
    private string? _slideShowFolder;
    private int _slideShowPos, _slideShowCount;

    // スライドショーのパッドの枚数（時間の欄に出す、v2.9.4〜）。出していないフォルダは裏で数えておく
    private readonly Dictionary<string, int> _slideShowCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _slideShowCounting = new(StringComparer.OrdinalIgnoreCase);

    private int SlideShowCountOf(string folder)
    {
        if (_slideShowCounts.TryGetValue(folder, out int n)) return n;
        if (_slideShowCounting.Add(folder))
        {
            bool sub = _settings.SlideShow.IncludeSubfolders;
            System.Threading.Tasks.Task.Run(() =>
            {
                int c;
                try { c = IkeSlideShow.MediaScanner.Scan(folder, sub).Count; }
                catch (Exception ex) { Logger.Log($"[SlideShow] count failed: {folder} {ex.Message}"); c = 0; }
                Dispatcher.BeginInvoke(() =>
                {
                    if (_slideShowCounting.Remove(folder)) _slideShowCounts[folder] = c;
                });
            });
        }
        return 0;
    }

    // 現在映像面に出ている（または最後に出した）動画が PIC（音無し動画）なら true。
    // PIC 動画は BGM と共存するため、BGM 再生時の MOV 停止判定から除外する
    private bool _currentVideoIsPic;

    // 以下の「〜Key」は、パッドの全バンク通し番号（bank * 16 + pad、-1 = なし）。
    // v2.1.3〜 バンクを切り替えても再生が続くため、表示中のバンクのパッド番号ではなく通し番号で持つ
    private int ViewKey(int padIndex) => PlaybackController.Key(_playback.ActiveBank, padIndex);
    private bool IsViewKey(int key) => key >= 0 && PlaybackController.BankOfKey(key) == _playback.ActiveBank;
    private PadSettings? PadAt(int key) => key >= 0 ? _playback.SettingsOf(key) : null;
    private PadAudioSource SrcAt(int key) => _playback.SourceOf(key);
    private PadPlayState StateAt(int key) => _playback.StateOf(key);

    private int _imageDisplayingKey = -1;
    private int _imageFadingKey = -1;
    private int _videoBufferingKey = -1;
    private long _imageFadeStartTick;
    private float _imageFadeDuration;

    // 動画ループ制御：現在再生中の Movie パッドと、ループ再起動キャンセル用セッション番号
    private int _currentMovieKey = -1;
    private int _movieLoopSession;
    private int _videoLoopingKey = -1;    // ループ間の300ms黒画面中、黄色枠を維持するため
    private int  _freezeLastFrameKey = -1;    // FreezeLastFrame 完了後のフリーズ状態パッドindex
    private int  _freezeLastFrameDisplayedSec = 0; // freeze 時の壁時計値（時間表示に使用）
    private bool _pendingPauseAfterVideoShown = false; // DISPLAY ON 復元時: VideoShown 後に PauseVideo() を呼ぶ

    // 映像↔音声同期補正
    private int  _videoSyncMismatchFrames;
    private long _vlcLastKnownTimeMs = -1;  // 前回 VLC から取得した Time 値

    // 映像初回フレーム後に音声を開始するための保留パラメータ（-1=保留なし）
    private int   _pendingAudioKey = -1;
    private float _pendingAudioEndSec;
    private float _pendingAudioLoopStartSec;
    private bool  _pendingAudioShouldLoop;
    private float _pendingAudioFadeInSec;   // 新規再生のフェードイン（ループ再開では 0）
    private float _pendingAudioEndFadeSec;  // 最後まで再生した後「フェードアウト」のフェード時間

    // 動画表示時間の壁掛け時計（整数秒カウンタ・VLC補正対応）
    private int  _movieDisplayedSec = 0;    // 表示用再生秒数（整数）
    private long _movieSecTick      = -1;   // 直近1秒起算点のTickCount64
    private bool _movieSecPaused    = false; // ポーズ中フラグ

    private readonly DispatcherTimer _uiTimer;

    // LOCK/FULL/DISP/FADE-CUT/PAUSEボタンのテンプレートパーツ（遅延キャッシュ）
    private System.Windows.Controls.Border? _lockBd;
    private System.Windows.Controls.Border? _fullBd;
    private System.Windows.Controls.TextBlock? _fullText;
    private System.Windows.Controls.Border? _dispBd;
    private System.Windows.Controls.TextBlock? _dispText;
    private System.Windows.Controls.Border? _panicBd;
    private System.Windows.Controls.Border? _fadeCutBd;
    private System.Windows.Controls.Border? _pauseBd;

    // ロック状態
    private bool _isLocked;

    // パッド D&D 状態
    private System.Windows.Point _padDragStartPoint;
    private int _padDragSourceIdx = -1;
    private bool _padDragActive;
    private bool _padShiftOnDown;
    private bool _padCtrlOnDown;

    // バンク D&D 状態
    private System.Windows.Point _bankDragStartPoint;
    private int _bankDragSourceIdx = -1;
    private bool _bankDragActive;

    // ALL CUT 黄色フラッシュ用タイマー
    private DispatcherTimer? _panicFlashTimer;
    // ALL FADE 黄→青アニメーション用タイマー
    private DispatcherTimer? _fadeAnimTimer;
    private long _fadeAnimStartTick;
    // PAUSEボタンの一時停止状態（PAUSE ボタン自身でまとめて一時停止したときのみ true）
    private bool _isPauseAllActive;

    // インフォメーション次アクション消去フラグ（確認メッセージ以外の通常メッセージのみ true）
    private bool _infoClearPending;

    // バンク読み込み中フラグ（true 中はパッドをグレーアウト・操作ブロック）
    private bool _bankLoading;
    // 読み込み完了後に表示するバンク切り替えメッセージ
    private string? _pendingBankSwitchMsg;

    // Undo/Redo スタック（ProjectData の JSON スナップショット）
    // Undo / Redo の 1 件。Gen は新規・読み込みのたびに変わるプロジェクトの番号（前のプロジェクトへ戻るときに確認する。v2.4.2〜）
    private readonly record struct UndoEntry(string Json, int Gen, string? Path);
    private readonly Stack<UndoEntry> _undoStack = new();
    private readonly Stack<UndoEntry> _redoStack = new();
    private int _projectGen;
    private bool _pendingUndoCrossConfirm;
    private const int MaxUndoHistory = 20;

    // 確認待ちフラグ（バンク切り替え）
    // 確認待ち（バンク削除）
    private int _pendingBankClearIndex = -1;
    // 確認待ち（フェーダーメモリ上書き）
    private (VFaderControl fader, int slot, double gain)? _pendingMemOverwrite;
    // 確認待ち（ikpファイルD&D読み込み）
    private string? _pendingIkpPath;
    // 確認待ち（ファイルメニュー「開く」）
    private bool _pendingOpenConfirm;
    // 確認待ち（新規プロジェクト）
    private bool _pendingNewConfirm;
    // 確認待ち（設定変更後の再起動）
    private bool _pendingRestartConfirm;
    private bool _isRestarting;
    // 確認待ち（未保存の終了）
    private bool _pendingCloseConfirm;
    private bool _closeConfirmed;

    // アスペクト比固定（WM_SIZING フック用）
    private double _mainAspectRatio;
    private int _mainNcW, _mainNcH;

    private static readonly SolidColorBrush BrushBankNormal   = new(Color.FromRgb(0x30, 0x30, 0x30));
    private static readonly SolidColorBrush BrushBankBorderN  = new(Color.FromRgb(0x55, 0x55, 0x55));
    private static readonly SolidColorBrush BrushBankBorderS  = new(Color.FromRgb(0xFF, 0xD7, 0x00)); // 黄色ボーダー（選択中）
    private static readonly SolidColorBrush BrushInfoWarnBg   = new(Color.FromRgb(0x44, 0x22, 0x00));
    private static readonly SolidColorBrush BrushInfoWarnText = new(Color.FromRgb(0xFF, 0xDD, 0x00));
    private static readonly SolidColorBrush BrushInfoNormal   = new(Colors.White);
    private static readonly SolidColorBrush BrushPauseGreen   = Frozen(Color.FromRgb(0x44, 0xCC, 0x44));
    private static readonly SolidColorBrush BrushPauseYellow  = Frozen(Color.FromRgb(0xFF, 0xD7, 0x00));
    private static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static readonly SolidColorBrush BrushBadgeHover      = Frozen(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)); // キーバッジのマウスオーバー枠（パッドと同じ）
    private static readonly SolidColorBrush BrushBadgeBorder     = Frozen(Color.FromRgb(0x6A, 0x6A, 0x6A));       // キーバッジの普段の枠（App.xaml の KeyBadge と同じ）
    private static readonly SolidColorBrush BrushRenameBg        = Frozen(Color.FromArgb(0x66, 0x00, 0x00, 0x00)); // 名前の入力欄（v2.5.1〜）
    private static readonly SolidColorBrush BrushRenameBorder    = Frozen(Color.FromRgb(0xAA, 0xAA, 0xAA));
    private static readonly SolidColorBrush BrushRenameSelection = Frozen(Color.FromRgb(0x3A, 0x7F, 0xC1));


    public MainWindow()
    {
        _settings = AppSettings.Load();
        _engine = new AudioEngine(_settings.AudioOutputDriver)
        {
            ExclusiveMode = _settings.AudioOutputExclusive,
            BufferMs      = _settings.AudioBufferMs,
            EventSync     = _settings.AudioEventSync,
        };
        _playback = new PlaybackController(_engine, _settings);
        _keyMapper = new KeyboardMapper();
        _movieCtrl = new MovieController(_settings);
        _midi = new MidiController(Dispatcher);
        _project   = new ProjectData();

        InitializeComponent();
        if (_settings.WindowWidth.HasValue && _settings.WindowHeight.HasValue)
        {
            Width  = Math.Max(_settings.WindowWidth.Value,  MinWidth);
            Height = Math.Max(_settings.WindowHeight.Value, MinHeight);
        }
        App.SetLightTitleBar(this);
        BuildPadGrid();
        BuildBankGrid();
        BuildMixerGrid();
        WireEvents();
        WireWave();
        WireMeter();
        WireConfirmButtons();
        TrackContextMenus();

        _playback.SetProject(_project);
        _engine.Start();
        _engine.PaSeparate = _settings.PaSeparateMode;

        _uiTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _uiTimer.Tick += UiTimer_Tick;
        _uiTimer.Start();

        _movieCtrl.DisplayActiveChanged += on =>
        {
            void updateDisp()
            {
                UpdateDispButton(on);
                if (!on) { ++_movieLoopSession; _currentMovieKey = -1; _freezeLastFrameKey = -1; }
            }
            if (Dispatcher.CheckAccess()) updateDisp();
            else Dispatcher.Invoke(updateDisp);
        };
        _movieCtrl.FullScreenChanged += on =>
        {
            // Dispatcher.Invoke を UI スレッドから呼ぶと Normal 優先度での再入が起き得るため、
            // UI スレッド上では直接呼び出す
            if (Dispatcher.CheckAccess()) UpdateFullButton(on);
            else Dispatcher.Invoke(() => UpdateFullButton(on));
        };
        _movieCtrl.StandbyEnabledChanged += UpdateStandbyButton;
        _movieCtrl.StatusMessage        += msg => Dispatcher.Invoke(() => SetInfo2(msg));
        _movieCtrl.VideoLoopEndReached   += OnVideoLoopEndReached;
        _movieCtrl.VideoShown            += OnMovieVideoShown;
        _movieCtrl.VideoFreezeAtEnd      += OnVideoFreezeAtEnd;
        _movieCtrl.VideoEndedWhileFading += OnVideoEndedWhileFading;
        _movieCtrl.SlideShowPositionChanged += (folder, pos, count) =>
        {
            _slideShowFolder = folder;
            _slideShowPos    = pos;
            _slideShowCount  = count;
            if (folder != null && count > 0) _slideShowCounts[folder] = count; // 読み直しで増減した枚数も反映
        };
        _movieCtrl.SlideShowLapEnded += OnSlideShowLapEnded;

        WireMidi();
        ApplyMidiSettings();
        _midi.SetDevice(_settings.SelectedMidiDeviceName);

        // 関連付け起動の検出（.ikp ファイルがコマンドライン引数で渡された場合）
        string[] cmdArgs = Environment.GetCommandLineArgs();
        if (cmdArgs.Length >= 2 && System.IO.File.Exists(cmdArgs[1]) &&
            System.IO.Path.GetExtension(cmdArgs[1]).Equals(".ikp", StringComparison.OrdinalIgnoreCase))
            _assocFilePath = cmdArgs[1];

        _authorTitleActive = _assocFilePath == null; // 関連付け起動では著者名を表示しない

        UpdateBankHighlight();
        UpdateTitle();
        UpdateLockButton();
        SetInfo2(L.S("Str_Info_Ready"));
        // ASIO を開けず WASAPI で出力しているときは警告で知らせる（v3.2.9〜）
        if (_engine.AsioFailedMessage != null)
            SetInfo2Warning(L.F("Str_Info_AsioFailed", _settings.AudioOutputDriver));
        Loaded += async (_, _) =>
        {
            // テンプレートパーツはLoaded後に確実に取得できる
            UpdateFullButton(_movieCtrl.IsFullScreen);
            UpdateDispButton(_movieCtrl.DisplayActive);
            UpdateStandbyButton(_movieCtrl.StandbyEnabled);
            _initComplete = true;
            if (_assocFilePath != null) await LoadProjectAsync(_assocFilePath);
        };
    }

    // ------------------------------------------------------------------
    // UI 構築
    // ------------------------------------------------------------------
    private void BuildPadGrid()
    {
        for (int i = 0; i < BankData.PadCount; i++)
        {
            var pad = new PadButton();
            pad.SetKey(KeyboardMapper.PadLabels[i]);
            pad.Cursor = Cursors.Hand;

            int captured = i;
            pad.CategoryTapped += (_, _) => CyclePadCategory(captured);
            // 小ボタンの説明がないところでは「パッド1」など（v2.5.12〜。MIDI モニターと同じ書き方。MIDI で押したのがどれか確かめやすく）
            // 小ボタンとパッドの MouseEnter はどちらが先に来るか決まらないので、小ボタンの説明を覚えておいてそちらを優先
            string? padSubHint = null;
            pad.HintChanged    += (_, hint) => { padSubHint = hint; ShowPadHint(hint ?? (pad.IsMouseOver ? PadHoverName(captured) : null)); };
            pad.MouseEnter     += (_, _) => ShowPadHint(padSubHint ?? PadHoverName(captured));
            pad.MouseLeave     += (_, _) => ShowPadHint(null);
            WireHoverPreview(pad, captured); // マウスを乗せたら中身の小窓（v3.2.16〜）
            pad.AfterPlaybackChanged += (_, behavior) =>
            {
                PushUndo();
                var padSettings = _playback.GetPadSettings(captured);
                if (padSettings == null) return;
                padSettings.AfterPlayback = behavior;
                ApplyAfterPlaybackToSource(captured, padSettings);
                OnAfterPlaybackChangedForLoop(ViewKey(captured), padSettings); // 再生中に「次を再生」にした・やめた
                MarkDirty();
            };
            // 「そのまま終了」でのフェードアウトが開始位置・フェードインと重なる場合は ON にしない
            pad.CanEnableFadeOut = () =>
            {
                var ps = _playback.GetPadSettings(captured);
                if (ps == null || !ps.StopsAtEnd
                    || _playback.FadeOutFits(ps, ps.FadeIn, _playback.GetPadTotalTime(captured))) return true;
                SetInfo2Warning(L.S("Str_Info_FadeOutOverlap"));
                return false;
            };
            pad.CanEnableFadeIn = () =>
            {
                var ps = _playback.GetPadSettings(captured);
                if (ps == null || !ps.FadeOut || !ps.StopsAtEnd
                    || _playback.FadeOutFits(ps, true, _playback.GetPadTotalTime(captured))) return true;
                SetInfo2Warning(L.S("Str_Info_FadeOutOverlap"));
                return false;
            };
            pad.FadeOutChanged += (_, on) =>
            {
                PushUndo();
                var padSettings = _playback.GetPadSettings(captured);
                if (padSettings == null) return;
                padSettings.FadeOut = on;
                ApplyAfterPlaybackToSource(captured, padSettings);
                MarkDirty();
            };
            pad.FadeInChanged += (_, on) =>
            {
                PushUndo();
                var padSettings = _playback.GetPadSettings(captured);
                if (padSettings == null) return;
                padSettings.FadeIn = on;
                MarkDirty();
            };
            pad.TapBehaviorChanged += (_, behavior) =>
            {
                PushUndo();
                var padSettings = _playback.GetPadSettings(captured);
                if (padSettings == null) return;
                padSettings.TapBehavior = behavior;
                MarkDirty();
            };
            pad.SeekRequested += (_, fraction) => SeekPad(captured, fraction);
            // スライドショー表示中に音量の欄の番目を変えた → その番目から再生（v2.9.2〜）
            pad.SlideShowJumpRequested += (_, index) => _movieCtrl.SlideShowJumpTo(index);
            // PIC の回転ボタン（音量の場所。クリックで右に 90°、Shift+クリックで左に 90°、v3.0.2〜）
            pad.RotateRequested += (_, step) =>
            {
                var ps = _playback.GetPadSettings(captured);
                if (ps == null || string.IsNullOrEmpty(ps.FilePath)) return;
                PushUndo();
                ps.RotationDeg = PadSettings.NormalizeRotation(ps.RotationDeg + step);
                Logger.Log($"[Main] Pad rotation: key={ViewKey(captured)} {ps.RotationDeg}");
                ApplyRotationNow(ViewKey(captured), ps);
                MarkDirty();
            };
            pad.PadVolumeChanged += (_, gainInt) =>
            {
                var padSettings = _playback.GetPadSettings(captured);
                if (padSettings == null) return;
                padSettings.PadGain = gainInt / 100.0f;
                _playback.UpdatePadGain(captured, padSettings.PadGain);
                MarkDirty();
            };
            pad.PadVolumeDragStarted += (_, _) => { PushUndo(); Keyboard.ClearFocus(); };
            pad.PreviewMouseDown += (_, e) => { if (!pad.IsInRenameBox(e.OriginalSource)) Keyboard.ClearFocus(); };
            pad.BgColorTapped   += (_, dir)  => CyclePadBgColor(captured, dir);
            pad.RenameCommitted += (_, text) => CommitPadRename(captured, text);
            // 設定を変えた BGM / MOV / SE を波形に出す（v2.5.3〜。PIC・空のパッドでは変えない。SE は v2.6.3〜）
            pad.CategoryTapped       += (_, _) => NoteWavePadIndex(captured);
            pad.AfterPlaybackChanged += (_, _) => NoteWavePadIndex(captured);
            pad.TapBehaviorChanged   += (_, _) => NoteWavePadIndex(captured);
            pad.FadeInChanged        += (_, _) => NoteWavePadIndex(captured);
            pad.FadeOutChanged       += (_, _) => NoteWavePadIndex(captured);
            pad.PadVolumeChanged     += (_, _) => NoteWavePadIndex(captured);
            pad.BgColorTapped        += (_, _) => NoteWavePadIndex(captured);
            pad.RenameCommitted      += (_, _) => NoteWavePadIndex(captured);

            // タップ vs ドラッグ判定のため MouseDown でのみ状態を記録（DeadZone/TopArea クリックは除外）
            pad.MouseLeftButtonDown += (_, e) =>
            {
                _padDragStartPoint = e.GetPosition(null);
                _padDragSourceIdx  = captured;
                _padDragActive     = false;
                _padShiftOnDown    = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
                _padCtrlOnDown     = Keyboard.IsKeyDown(Key.LeftCtrl)  || Keyboard.IsKeyDown(Key.RightCtrl);
                // Handled を設定しない → MouseLeftButtonUp まで待つ
            };

            // ドラッグ閾値を超えたら D&D 開始（LOCK中は無効）
            pad.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed) return;
                if (_padDragSourceIdx != captured || _padDragActive) return;
                if (_isLocked) return;
                var diff = e.GetPosition(null) - _padDragStartPoint;
                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    _padDragActive = true;
                    DragDrop.DoDragDrop(pad, new DataObject("PadDrop", captured), DragDropEffects.Move);
                    _padDragActive    = false;
                    _padDragSourceIdx = -1;
                }
            };

            // ドラッグなしの場合のみタップとしてパッドをトリガー
            pad.MouseLeftButtonUp += (_, e) =>
            {
                if (_padDragActive || _padDragSourceIdx != captured) return;
                _padDragSourceIdx = -1;
                if (_bankLoading) { e.Handled = true; return; } // ローディング中は操作ブロック
                TriggerPadWithMovie(ViewKey(captured), _padShiftOnDown, _padCtrlOnDown);
                e.Handled = true;
            };

            pad.MouseRightButtonUp += (_, e) => { if (!_bankLoading) PadRightClick(captured, e); };
            pad.AllowDrop = true;
            pad.DragOver  += (_, e) =>
            {
                if (e.Data.GetDataPresent("PadDrop"))
                    e.Effects = DragDropEffects.Move;
                else if (e.Data.GetDataPresent(DataFormats.FileDrop) && pad.CanEdit)
                    e.Effects = DragDropEffects.Copy; // ファイル・フォルダ（v2.3.4〜）
                else
                    e.Effects = DragDropEffects.None;
                e.Handled = true;
            };
            pad.Drop += (_, e) =>
            {
                if (e.Data.GetData("PadDrop") is int srcIdx)
                {
                    // v2.3.1〜 ドロップしたら 挿入 / 入れ替え / 上書き / キャンセル を選ぶ（D&D が終わってから開く）
                    if (srcIdx != captured)
                        Dispatcher.BeginInvoke(() => ShowPadDropMenu(srcIdx, captured));
                    e.Handled = true;
                }
                else if (pad.CanEdit)
                {
                    HandlePadDrop(captured, e);
                }
            };

            _padButtons[i] = pad;
            PadGrid.Children.Add(pad);
        }
    }

    private static readonly string[] BankNames = ["A", "B", "C", "D", "E", "F", "G", "H"];

    // マウスを乗せたパッド・バンクの名前（v2.5.12〜。MIDI モニターの「KEYPAD 1」「BANK B」と同じ書き方）
    private static string PadHoverName(int padIdx)   => L.F("Str_Midi_Pad", padIdx + 1);
    private static string BankHoverName(int bankIdx) => $"BANK {BankNames[bankIdx]}";

    // 表示順：A/E, B/F, C/G, D/H（ショートカットは元の位置を維持）
    private static readonly int[] BankVisualOrder = [0, 1, 2, 3, 4, 5, 6, 7]; // v2.5.2〜 横 4 × 縦 2（上段 A〜D、下段 E〜H）

    private void BuildBankGrid()
    {
        BankGrid.Children.Clear();
        for (int i = 0; i < ProjectData.BankCount; i++)
        {
            int captured = i;

            string label = _project.Banks[i].BankLabel ?? $"Bank {BankNames[i]}";
            // v2.5.2〜 横 4 × 縦 2 の横長ボタン（高さ 34）。名前は 1 行で、長いと「…」
            var content = new Grid { Margin = new Thickness(4, 3, 3, 3) };
            content.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 24, 0), // キーバッジに重ねない
                Foreground = new SolidColorBrush(Colors.White)
            });
            // キーバッジ（v2.5.1〜 パッドと同じ正方形。クリックで背景色を次へ、Shift+クリックで前へ）
            var badge = new Border
            {
                Style = (Style)FindResource("KeyBadge"),
                Cursor = Cursors.Arrow,
                Child = new TextBlock
                {
                    Text = KeyboardMapper.BankLabels[i],
                    Style = (Style)FindResource("KeyBadgeText")
                }
            };
            badge.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true; // バンクの切り替えにしない
                if (_isLocked) return;
                CycleBankBgColor(captured, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
            };
            badge.MouseEnter += (_, _) =>
            {
                badge.BorderBrush = _isLocked ? BrushBadgeBorder : BrushBadgeHover;
                ShowPadHint(BgColors.Describe(BgColors.BankPalette, _project.Banks[captured].BankBackgroundColor));
            };
            Button? bankBtn = null; // 下で作るボタン（キーバッジから離れたときにまだボタンの上か見る）
            badge.MouseLeave += (_, _) => { badge.BorderBrush = BrushBadgeBorder; ShowPadHint(bankBtn?.IsMouseOver == true ? BankHoverName(captured) : null); };
            content.Children.Add(badge);

            // 名前の入力欄（Ctrl+R・右クリックの「名前を変更」、v2.5.1〜）。Enter で確定・Esc で取り消し
            var renameBox = new TextBox
            {
                Style = (Style)FindResource("NoBorderTextBox"),
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Background = BrushRenameBg,
                BorderBrush = BrushRenameBorder,
                CaretBrush = Brushes.White,
                SelectionBrush = BrushRenameSelection,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(2, 1, 2, 1),
                Margin = new Thickness(0, 0, 24, 0), // キーバッジに重ねない
                Cursor = Cursors.IBeam,
                Visibility = Visibility.Collapsed
            };
            renameBox.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Return or Key.Enter) { EndBankRename(captured, commit: true);  e.Handled = true; }
                else if (e.Key == Key.Escape)         { EndBankRename(captured, commit: false); e.Handled = true; }
            };
            renameBox.LostKeyboardFocus += (_, _) => EndBankRename(captured, commit: true);
            renameBox.MouseRightButtonUp += (_, e) => e.Handled = true; // 入力欄の右クリックは文字のメニュー
            content.Children.Add(renameBox);

            var btn = new Button
            {
                Content = content,
                Margin = new Thickness(2),
                Height = 34,
                Cursor = Cursors.Hand,
                Background = BrushBankNormal,
                BorderBrush = BrushBankBorderN,
                Tag = new object?[] { content.Children[0] as TextBlock, badge },
                Focusable = false
            };
            btn.Style = CreateBankButtonStyle();
            bankBtn = btn;
            btn.Click += (_, _) => RequestBankSwitch(captured);
            // マウスを乗せている間は「BANK B」など（v2.5.12〜。MIDI モニターと同じ書き方）
            btn.MouseEnter += (_, _) => { if (!badge.IsMouseOver) ShowPadHint(BankHoverName(captured)); };
            btn.MouseLeave += (_, _) => ShowPadHint(null);
            btn.MouseRightButtonUp += (_, e) => BankRightClick(captured, e);

            // バンク D&D
            btn.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _bankDragStartPoint = e.GetPosition(null);
                _bankDragSourceIdx  = captured;
                _bankDragActive     = false;
            };
            btn.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed) return;
                if (_bankDragSourceIdx != captured || _bankDragActive) return;
                if (_isLocked || _renameBank == captured) return; // 名前の入力中は文字の選択に使う
                var diff = e.GetPosition(null) - _bankDragStartPoint;
                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    _bankDragActive = true;
                    DragDrop.DoDragDrop(btn, new DataObject("BankDrop", captured), DragDropEffects.Move);
                    _bankDragActive    = false;
                    _bankDragSourceIdx = -1;
                }
            };
            btn.AllowDrop = true;
            btn.DragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent("BankDrop") ? DragDropEffects.Move
                          : !_isLocked && DroppedFolder(e) != null ? DragDropEffects.Copy // フォルダ（v2.3.4〜）
                          : DragDropEffects.None;
                e.Handled = true;
            };
            btn.Drop += (_, e) =>
            {
                if (e.Data.GetData("BankDrop") is int srcIdx && srcIdx != captured)
                {
                    // v2.3.9〜 パッドと同じく 挿入 / 入れ替え / 上書き / キャンセル を選ぶ（D&D が終わってから開く）
                    Dispatcher.BeginInvoke(() => ShowBankDropMenu(srcIdx, captured));
                    e.Handled = true;
                }
                else if (!_isLocked && DroppedFolder(e) is { } folder)
                {
                    FillBankFromFolder(captured, folder, renameBank: true, startPad: 0);
                    e.Handled = true;
                }
            };

            _bankButtons[i] = btn;
        }

        // A〜D / E〜H の表示順でグリッドに追加
        foreach (int idx in BankVisualOrder)
            BankGrid.Children.Add(_bankButtons[idx]);
    }

    private static readonly SolidColorBrush BrushHoverOverlay = Frozen(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush BrushPressOverlay = Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

    private Style CreateBankButtonStyle()
    {
        var style = new Style(typeof(Button));
        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.Name = "Bd";
        bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness")
            { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        // マウスオーバーでうっすら明るく（v2.3.6〜。背景は状態でコードが変えるので重ね板で）
        var hover = new FrameworkElementFactory(typeof(Border));
        hover.Name = "Hover";
        hover.SetValue(Border.BackgroundProperty, BrushHoverOverlay);
        hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        hover.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        hover.SetValue(UIElement.IsHitTestVisibleProperty, false);
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.AppendChild(hover);
        grid.AppendChild(cp);
        bd.AppendChild(grid);
        tpl.VisualTree = bd;
        var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Hover"));
        tpl.Triggers.Add(over);
        var press = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
        press.Setters.Add(new Setter(Border.BackgroundProperty, BrushPressOverlay, "Hover"));
        tpl.Triggers.Add(press);
        style.Setters.Add(new Setter(Control.BackgroundProperty, BrushBankNormal));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, BrushBankBorderN));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.5)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Colors.White)));
        style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return style;
    }

    private static readonly SolidColorBrush[] MixerLabelColors =
    [
        new(Color.FromRgb(0x4A, 0xA8, 0xD8)),  // TALK
        new(Color.FromRgb(0x3A, 0x7F, 0xC1)),  // MOV/BGM
        new(Color.FromRgb(0x3A, 0xA0, 0x4A)),  // SE
        new(Color.FromRgb(0xAA, 0xAA, 0xAA)),  // MASTER（現状維持）
    ];

    private const int TalkFaderIndex = 0;
    private static readonly SolidColorBrush MovLabelBrush = new(Color.FromRgb(0x9A, 0x4A, 0xCC)); // パッドの MOV バッジと同色

    // TALK フェーダー値（ゲイン換算 0〜1.27）→ カット深さ 0〜1（スライダー 127 で最大）
    private static float TalkDepthFromFader(double value) => (float)(value / VFaderControl.FaderMax);

    private void BuildMixerGrid()
    {
        string[] labels = ["TALK", "MOV/BGM", "SE", "MASTER"];
        for (int i = 0; i < 4; i++)
        {
            var fader = new VFaderControl { Label = labels[i], LabelBrush = MixerLabelColors[i] };
            fader.Value = i == TalkFaderIndex ? 0.0 : 1.0;
            if (i == TalkFaderIndex)
            {
                fader.IsTalkMode = true;
                fader.IsTalkMomentary = _settings.TalkButtonMode == TalkButtonMode.Momentary;
                fader.JoinBorder(left: false, right: true);  // TALK は MOV/BGM 専用のため仕切りなしでつなげる
                fader.TalkHoldChanged += (_, down) =>
                {
                    if (down) PressTalk(TalkHold.Mouse);
                    else ReleaseTalk(TalkHold.Mouse);
                };
                fader.TalkMomentaryRequested += (_, momentary) => SetTalkButtonMode(momentary);
                fader.TalkChanged += (_, on) =>
                {
                    _playback.TalkActive = on;
                    if (_talkHolds == TalkHold.None) _talkLatched = on;  // ホールド中の一時 ON は保持状態に含めない
                };
            }
            int captured = i;
            fader.VolumeChanged += (_, v) =>
            {
                OnFaderChanged(captured, v);
                if (!_applyingFaderCC) _ccPickedUp[captured] = false;  // 画面操作で動いたらピックアップし直し
            };
            fader.FaderDragStarted += (_, _) => PushUndo();
            fader.HintChanged += (_, hint) => ShowPadHint(hint); // v2.5.6〜
            fader.MemoryRecall += (_, args) => OnMemoryRecall(captured, args.slot, args.quick);
            fader.MuteChanged += (_, muted) => OnFaderMute(captured, muted);
            fader.MemoryRegisterRequested += (s, args) =>
            {
                if (_pendingMemOverwrite.HasValue || _pendingBankClearIndex >= 0) return;
                var f = (VFaderControl)s!;
                _pendingMemOverwrite = (f, args.slot, args.gain);
                SetInfo2WarnConfirm(L.F("Str_Info_MemOverwrite", f.Label, args.slot + 1));
            };

            if (i == 1)
            {
                fader.SetLabelRuns(("MOV", MovLabelBrush), ("/BGM", MixerLabelColors[1]));
                fader.JoinBorder(left: true, right: false);
            }
            _faders[i] = fader;
            Grid.SetColumn(fader, i);
            MixerGrid.Children.Add(fader);
        }
    }

    // ------------------------------------------------------------------
    // アスペクト比固定（WM_SIZING / WM_GETMINMAXINFO フック）
    // ------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Point { public int X, Y; public Win32Point(int x, int y) { X = x; Y = y; } }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Win32Point ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Win32Rect rcMonitor, rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Win32Rect r);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Win32Rect r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr hMon, ref MonitorInfoEx mi);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        GetWindowRect(hwnd, out var wr);
        GetClientRect(hwnd, out var cr);
        _mainNcW = (wr.Right - wr.Left) - cr.Right;
        _mainNcH = (wr.Bottom - wr.Top) - cr.Bottom;
        _mainAspectRatio = 16.0 / 9.0; // v2.5.2〜 16:9（v2.5.1 までは MinWidth / MinHeight = 1200 / 720 = 5:3）
        // 前の版で保存した大きさ（5:3）は、横幅に合わせて 16:9 の高さに直す
        if (WindowState == WindowState.Normal)
        {
            double sc = GetDpiForWindow(hwnd) / 96.0;
            double wantH = (Width - _mainNcW / sc) / _mainAspectRatio + _mainNcH / sc;
            if (Math.Abs(Height - wantH) > 2) Height = Math.Max(MinHeight, Math.Round(wantH));
        }
        FitToWorkArea(hwnd, firstRun: !_settings.WindowWidth.HasValue);
        HwndSource.FromHwnd(hwnd)?.AddHook(AspectRatioWndProc);
        StateChanged += (_, _) => { if (WindowState == WindowState.Maximized && !_mainFullScreen) SetMainFullScreen(true); };
        SizeChanged  += (_, _) => UpdateRootLayout();
        UpdateRootLayout();
    }

    /// <summary>
    /// 起動時の大きさをモニターの作業領域に合わせる（v3.3.1〜）。初めての起動で 1280×720 が作業領域に入る最大の 9 割を超えるときは 9 割に、
    /// 覚えている大きさが作業領域に入らないときは入る最大に。変えたときは作業領域の真ん中に置く
    /// </summary>
    private void FitToWorkArea(IntPtr hwnd, bool firstRun)
    {
        if (WindowState != WindowState.Normal) return;
        var mi = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2 /*DEFAULTTONEAREST*/), ref mi)) return;
        double sc = GetDpiForWindow(hwnd) / 96.0;
        double ncW = _mainNcW / sc, ncH = _mainNcH / sc;
        var m  = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var tl = m.Transform(new Point(mi.rcWork.Left,  mi.rcWork.Top));
        var br = m.Transform(new Point(mi.rcWork.Right, mi.rcWork.Bottom));
        double workW = br.X - tl.X, workH = br.Y - tl.Y;
        double maxCW = Math.Min(workW - ncW, (workH - ncH) * _mainAspectRatio); // 作業領域に入る最大の映る部分の幅
        double limit = firstRun ? maxCW * 0.9 : maxCW;
        if (Width - ncW <= limit + 0.5) return;
        double cw = Math.Max(Math.Floor(limit), MinWidth);
        Width  = cw + ncW;
        Height = Math.Round(cw / _mainAspectRatio) + ncH;
        Left = tl.X + Math.Max(0, (workW - Width)  / 2);
        Top  = tl.Y + Math.Max(0, (workH - Height) / 2);
        Logger.Log($"[MW] Fit to work area ({(firstRun ? "first run" : "saved size")}): {Width:F0}x{Height:F0} (work {workW:F0}x{workH:F0})");
    }

    // ------------------------------------------------------------------
    // メイン画面の全画面（最大化・F11。v2.4.3〜）
    // モニター全体（タスクバーも覆う）に広げ、表示は 16:9 のまま真ん中に置いて余りを黒にする（v2.5.1 までは 5:3）
    // ------------------------------------------------------------------
    private bool _mainFullScreen;
    private Rect _mainRestoreBounds;

    private void SetMainFullScreen(bool full)
    {
        if (full == _mainFullScreen) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (full)
        {
            _mainRestoreBounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            var mi = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2 /*DEFAULTTONEAREST*/), ref mi)) return;
            _mainFullScreen = true; // 先に立てて、アスペクト比のフックを止める
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode  = ResizeMode.NoResize;
            var m  = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var tl = m.Transform(new Point(mi.rcMonitor.Left,  mi.rcMonitor.Top));
            var br = m.Transform(new Point(mi.rcMonitor.Right, mi.rcMonitor.Bottom));
            Left = tl.X; Top = tl.Y; Width = br.X - tl.X; Height = br.Y - tl.Y;
            Background = Brushes.Black;
            ExitFullScreenMenu.Visibility = Visibility.Visible;
            UpdateRootLayout();
            Logger.Log($"[MW] Main full screen: {Width:F0}x{Height:F0} at ({Left:F0},{Top:F0})");
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode  = ResizeMode.CanResize;
            Left = _mainRestoreBounds.Left; Top = _mainRestoreBounds.Top;
            Width = _mainRestoreBounds.Width; Height = _mainRestoreBounds.Height;
            _mainFullScreen = false;
            Background = (Brush)new BrushConverter().ConvertFrom("#272727")!;
            ExitFullScreenMenu.Visibility = Visibility.Collapsed;
            UpdateRootLayout();
            Logger.Log("[MW] Main full screen off");
        }
    }

    private const double DesignWidth = 1280; // 画面の作りの大きさ（1280×720）。これより狭いときは全体を縮めて表示（v3.3.1〜）
    private readonly ScaleTransform _rootScale = new();

    /// <summary>
    /// 中身（RootGrid）の大きさ・置き方・縮め方を決める。全画面のときは 16:9 にして真ん中に置く。
    /// 幅が 1280 より狭いときは 1280 幅で並べてから全体を縮める（並べ直すとパッド・右の列が入らないため。v3.3.1〜）
    /// </summary>
    private void UpdateRootLayout()
    {
        double w, h;
        if (_mainFullScreen)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0 || _mainAspectRatio <= 0) return;
            w = ActualWidth; h = ActualHeight;
            if (w / h > _mainAspectRatio) w = Math.Round(h * _mainAspectRatio); else h = Math.Round(w / _mainAspectRatio);
        }
        else
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var cr) || cr.Right <= 0 || cr.Bottom <= 0) return;
            double sc = GetDpiForWindow(hwnd) / 96.0;
            w = cr.Right / sc; h = cr.Bottom / sc;
        }
        double s = Math.Min(1.0, w / DesignWidth);
        if (s < 1.0)
        {
            _rootScale.ScaleX = _rootScale.ScaleY = s;
            if (RootGrid.LayoutTransform != _rootScale) RootGrid.LayoutTransform = _rootScale;
            RootGrid.Width  = DesignWidth;
            RootGrid.Height = h / s;
        }
        else
        {
            _rootScale.ScaleX = _rootScale.ScaleY = 1.0; // 中身の小窓も同じ ScaleTransform を使う
            if (RootGrid.LayoutTransform != null) RootGrid.LayoutTransform = null;
            // 全画面でないときは大きさを外す（Center のまま大きさを外すと中身の大きさに縮んで真ん中に小さく出るので、寄せ方も Stretch に戻す）
            RootGrid.Width  = _mainFullScreen ? w : double.NaN;
            RootGrid.Height = _mainFullScreen ? h : double.NaN;
        }
        bool fixedSize = _mainFullScreen || s < 1.0;
        RootGrid.HorizontalAlignment = fixedSize ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        RootGrid.VerticalAlignment   = fixedSize ? VerticalAlignment.Center   : VerticalAlignment.Stretch;
    }

    private void Menu_ExitFullScreen(object sender, RoutedEventArgs e) => SetMainFullScreen(false);

    private const int  WM_SIZING             = 0x0214;
    private const int  WM_GETMINMAXINFO      = 0x0024;
    private const int  WM_WINDOWPOSCHANGING  = 0x0046;

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS
    {
        public IntPtr hwnd, hwndInsertAfter;
        public int    x, y, cx, cy;
        public uint   flags;
    }

    private IntPtr AspectRatioWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_mainFullScreen) return IntPtr.Zero; // 全画面中はモニター全体に広げるのでアスペクト比を強制しない
        if (msg == WM_GETMINMAXINFO && _mainAspectRatio > 0)
        {
            var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            var mi  = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
            GetMonitorInfo(MonitorFromWindow(hwnd, 2 /*DEFAULTTONEAREST*/), ref mi);

            int workW = mi.rcWork.Right  - mi.rcWork.Left;
            int workH = mi.rcWork.Bottom - mi.rcWork.Top;

            // 作業領域に収まる最大ウィンドウサイズを計算（アスペクト比維持）
            int totalW, totalH;
            if ((workW - _mainNcW) / _mainAspectRatio + _mainNcH <= workH)
            {
                totalW = workW;
                totalH = (int)Math.Round((workW - _mainNcW) / _mainAspectRatio) + _mainNcH;
            }
            else
            {
                totalH = workH;
                totalW = (int)Math.Round((workH - _mainNcH) * _mainAspectRatio) + _mainNcW;
            }

            mmi.ptMaxSize     = new Win32Point(totalW, totalH);
            mmi.ptMaxPosition = new Win32Point(
                mi.rcWork.Left + (workW - totalW) / 2,
                mi.rcWork.Top  + (workH - totalH) / 2);
            mmi.ptMaxTrackSize = mmi.ptMaxSize;

            // MinWidth / MinHeight（WPF 論理px）を物理pxに変換して最小サイズを維持
            double scale = GetDpiForWindow(hwnd) / 96.0;
            mmi.ptMinTrackSize = new Win32Point(
                (int)Math.Ceiling(MinWidth  * scale),
                (int)Math.Ceiling(MinHeight * scale));

            Marshal.StructureToPtr(mmi, lParam, false);
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_SIZING)
        {
            var rc   = Marshal.PtrToStructure<Win32Rect>(lParam);
            int edge = wParam.ToInt32();
            int cw   = rc.Right  - rc.Left - _mainNcW;
            int ch   = rc.Bottom - rc.Top  - _mainNcH;

            double scale = GetDpiForWindow(hwnd) / 96.0;
            int minCW = (int)Math.Ceiling(MinWidth  * scale);
            int minCH = (int)Math.Ceiling(MinHeight * scale);

            switch (edge)
            {
                case 1: // WMSZ_LEFT
                    cw = Math.Max(cw, minCW);
                    rc.Left   = rc.Right  - cw - _mainNcW;
                    rc.Bottom = rc.Top    + (int)Math.Round(cw / _mainAspectRatio) + _mainNcH;
                    break;
                case 2: // WMSZ_RIGHT
                    cw = Math.Max(cw, minCW);
                    rc.Right  = rc.Left   + cw + _mainNcW;
                    rc.Bottom = rc.Top    + (int)Math.Round(cw / _mainAspectRatio) + _mainNcH;
                    break;
                case 3: // WMSZ_TOP
                    ch = Math.Max(ch, minCH);
                    rc.Top    = rc.Bottom - ch - _mainNcH;
                    rc.Right  = rc.Left   + (int)Math.Round(ch * _mainAspectRatio) + _mainNcW;
                    break;
                case 6: // WMSZ_BOTTOM
                    ch = Math.Max(ch, minCH);
                    rc.Bottom = rc.Top    + ch + _mainNcH;
                    rc.Right  = rc.Left   + (int)Math.Round(ch * _mainAspectRatio) + _mainNcW;
                    break;
                case 4: // WMSZ_TOPLEFT
                    cw = Math.Max(cw, minCW);
                    rc.Left   = rc.Right  - cw - _mainNcW;
                    rc.Top    = rc.Bottom - (int)Math.Round(cw / _mainAspectRatio) - _mainNcH;
                    break;
                case 5: // WMSZ_TOPRIGHT
                    cw = Math.Max(cw, minCW);
                    rc.Right  = rc.Left   + cw + _mainNcW;
                    rc.Top    = rc.Bottom - (int)Math.Round(cw / _mainAspectRatio) - _mainNcH;
                    break;
                case 7: // WMSZ_BOTTOMLEFT
                    cw = Math.Max(cw, minCW);
                    rc.Left   = rc.Right  - cw - _mainNcW;
                    rc.Bottom = rc.Top    + (int)Math.Round(cw / _mainAspectRatio) + _mainNcH;
                    break;
                case 8: // WMSZ_BOTTOMRIGHT
                    cw = Math.Max(cw, minCW);
                    rc.Right  = rc.Left   + cw + _mainNcW;
                    rc.Bottom = rc.Top    + (int)Math.Round(cw / _mainAspectRatio) + _mainNcH;
                    break;
            }

            Marshal.StructureToPtr(rc, lParam, false);
            handled = true;
            return new IntPtr(1);
        }

        // WM_WINDOWPOSCHANGING: スナップ等による非 WM_SIZING なサイズ変更もアスペクト比を強制
        if (msg == WM_WINDOWPOSCHANGING && _mainAspectRatio > 0)
        {
            var wp = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((wp.flags & 0x0001u /*SWP_NOSIZE*/) == 0 && wp.cx > 0 && wp.cy > 0)
            {
                double scale  = GetDpiForWindow(hwnd) / 96.0;
                int minCW     = (int)Math.Ceiling(MinWidth * scale);
                int cw        = Math.Max(wp.cx - _mainNcW, minCW);
                int targetCy  = (int)Math.Round(cw / _mainAspectRatio) + _mainNcH;
                // WM_SIZING の丸め誤差（±2px）は許容。それ以上ならスナップ等と判断してアスペクト比を強制
                if (Math.Abs(wp.cy - targetCy) > 2)
                {
                    wp.cx = cw + _mainNcW;
                    wp.cy = targetCy;
                    Marshal.StructureToPtr(wp, lParam, false);
                }
            }
            return IntPtr.Zero; // DefWindowProc に通す（handled = false のまま）
        }

        return IntPtr.Zero;
    }

    private void WireEvents()
    {
        // MovieWindow フォーカス時でもショートカットを有効化（スレッドレベルでキー割り込み）
        ComponentDispatcher.ThreadPreprocessMessage += OnGlobalKey;


        // 表示中のバンクが読み終わっていないときだけグレーアウト（v2.1.6〜。別のバンクの読み込み中は関係ない）
        _playback.BankLoadStateChanged += UpdateBankLoading;
    }

    // ------------------------------------------------------------------
    // UI タイマー（30fps でパッド状態を更新）
    // ------------------------------------------------------------------
    /// <summary>KEYPAD の見出しの右に、読み終えたファイル数 / 全体の数を出す（v3.0.7〜。v3.0.8〜 全体の数を最初から出す。読み終えたら消す）</summary>
    private void UpdateBgLoadText()
    {
        var (done, total) = _playback.LoadStatus();
        if (done >= total)
        {
            if (BgLoadText.Visibility != Visibility.Collapsed) BgLoadText.Visibility = Visibility.Collapsed;
            return;
        }
        string text = string.Format(L.S("Str_Keypad_BgLoad"), done, total);
        if (BgLoadText.Text != text) BgLoadText.Text = text;
        if (BgLoadText.Visibility != Visibility.Visible) BgLoadText.Visibility = Visibility.Visible;
    }

    private long _stillSyncTick;

    /// <summary>
    /// 動画を静止画にしたパッドの止める位置のコマを、裏で画像にしておく（v3.2.14〜）。いらなくなったものは消す。
    /// 1 秒ごとに全バンクを見る（位置・回転・ファイルの変更、パッドの削除、プロジェクトの切り替えをまとめて拾う）
    /// </summary>
    private void SyncStillFrames()
    {
        var list = new List<(string, double, int)>();
        if (_project != null)
            foreach (var bank in _project.Banks)
                foreach (var pad in bank.Pads)
                    if (pad.IsStillFrame && System.IO.File.Exists(pad.FilePath))
                        list.Add((pad.FilePath!, pad.StartPositionSec, PadSettings.NormalizeRotation(pad.RotationDeg)));
        ikePon.UI.Windows.StillFrameCache.Sync(list);
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        UpdateWave();   // 波形の再生位置・残り時間（v2.5.3〜）
        UpdateMeters(); // 出力メーター（v2.5.5〜）
        UpdateConfirmButtons(); // インフォメーションの Y・N（v2.5.6〜）
        UpdateBgLoadText();     // 裏で読み込み中の表示（v3.0.7〜）
        UpdatePreviewPopup();   // 中身の小窓（v3.2.16〜）
        if (Environment.TickCount64 - _stillSyncTick >= 1000) { _stillSyncTick = Environment.TickCount64; SyncStillFrames(); }

        // 読み込み中アニメーション（ドット数を 1→2→3→1 でサイクル）
        string loadingPrefix = L.S("Str_Info_Loading");
        if (_bankLoading && InfoLine2.Text.StartsWith(loadingPrefix))
        {
            int dots = (int)(Environment.TickCount64 / 400) % 3 + 1;
            InfoLine2.Text = loadingPrefix + new string('.', dots);
        }

        // 静止画フェード進行を計算（フェード完了したらリセット）
        int fadingIdx = _imageFadingKey;
        float imageFadeGainForPad = -1f;
        if (fadingIdx >= 0)
        {
            float elapsed = (Environment.TickCount64 - _imageFadeStartTick) / 1000f;
            float gain = 1f - Math.Clamp(elapsed / Math.Max(_imageFadeDuration, 0.01f), 0f, 1f);
            if (gain <= 0f)
            {
                _imageFadingKey = -1;
                fadingIdx = -1;
            }
            else
            {
                imageFadeGainForPad = gain;
            }
        }

        if (!_movieCtrl.IsBuffering && _videoBufferingKey >= 0)
            _videoBufferingKey = -1;

        // 動画パッド（表示中のバンクに限らない）の終了検出と壁掛け時計
        int movieKey = _currentMovieKey;
        if (movieKey >= 0 && _movieSecTick >= 0)
        {
            var mpad = PadAt(movieKey);
            // FreezeLastFrame 遷移検出: 動画パッドが再生中→Idle に変化したとき。
            // 音声が最初の映像を待っている間（_pendingAudioKey）も Idle なので、終わったと見なさない（v3.0.6〜。
            // 2 回目以降の再生で前の時計が残っていると、ここで再生中の動画の記録が消え、映像のシーク・回転が効かなくなっていた）
            if (StateAt(movieKey) == PadPlayState.Idle && IsVideoPad(mpad) && movieKey != _pendingAudioKey)
            {
                if (mpad!.AfterPlayback == AfterPlaybackBehavior.FreezeLastFrame)
                {
                    _freezeLastFrameKey = movieKey;
                    _stillShownSec = mpad.StartPositionSec; // 静止画はこの位置で止めている（波形の欄で変えたら合わせる、v3.0.12〜）
                    _freezeLastFrameDisplayedSec = _movieDisplayedSec;
                    Logger.Log($"[MW] FreezeLastFrame activated: key={movieKey} at {_movieDisplayedSec}s");
                }
                _movieSecTick = -1;
                _currentMovieKey = -1;
            }
            else if (IsVideoPad(mpad) && !_movieSecPaused)
            {
                long elapsed = (Environment.TickCount64 - _movieSecTick) / 1000;
                if (elapsed > 0) { _movieDisplayedSec += (int)elapsed; _movieSecTick += elapsed * 1000; }
            }
        }

        TickBankLoop(); // 「次の同じカテゴリを再生」: 今のパッドが終わったら次へ

        for (int i = 0; i < BankData.PadCount; i++)
        {
            int key      = ViewKey(i);
            var state    = _playback.GetPadState(i);
            var pos      = _playback.GetPadPosition(i);
            var pad      = _playback.GetPadSettings(i);
            var fadeGain = _playback.GetPadFadeGain(i);
            var totalSec = _playback.GetPadTotalTime(i);

            // 動画パッドは整数秒カウンタで位置表示（VLC更新ラグ回避・長尺動画対応）
            if (key == _currentMovieKey && _movieSecTick >= 0
                && IsVideoPad(pad) && totalSec > 0)
                pos = (float)Math.Clamp((double)_movieDisplayedSec / totalSec, 0.0, 1.0);
            bool imageDisplaying = _imageDisplayingKey == key;
            float iGain = (fadingIdx == key) ? imageFadeGainForPad : -1f;
            bool isMissing = _missingPads[_playback.ActiveBank, i];
            bool isPreparingVideo = _videoBufferingKey == key;
            // 動画ループの300ms黒画面中はオーディオ状態がIdleになるが、黄色枠を維持する
            if (state == PadPlayState.Idle && _videoLoopingKey == key)
                state = PadPlayState.Playing;
            // FreezeLastFrame 中: 一時停止扱い（黄色点滅）・プログレスバーは freeze 時点の位置
            if (_freezeLastFrameKey == key)
            {
                state = PadPlayState.Paused;
                pos = (totalSec > 0 && _freezeLastFrameDisplayedSec > 0)
                    ? Math.Clamp((float)_freezeLastFrameDisplayedSec / totalSec, 0f, 1f)
                    : 1.0f;
            }
            _padButtons[i].UpdateState(state, pos, pad, fadeGain, totalSec, imageDisplaying, iGain, isMissing, isPreparingVideo);
            // スライドショーのパッドは、時間の欄に「番目/枚数」を出す（v2.9.4〜。出していないときは枚数だけ）
            if (_padButtons[i].IsSlideShowPad && pad?.FilePath is string folder)
            {
                bool slideHere = imageDisplaying && _slideShowCount > 0
                                 && string.Equals(folder, _slideShowFolder, StringComparison.OrdinalIgnoreCase);
                _padButtons[i].SetSlideShowCounter(slideHere ? _slideShowPos : 0,
                                                   slideHere ? _slideShowCount : SlideShowCountOf(folder));
            }
        }
        UpdateActionButtons();
        UpdateBankBlink();
        SyncMovieAudio();
        CheckBlackScreen();
#if DEBUG
        LogAudioGaps();
#endif
    }

#if DEBUG
    // 音切れ調査用: 出力コールバックの間隔が空いたら、そのときの GC 回数と合わせて記録する（約 1 秒ごと）
    private long _gapLogTick;
    private int  _gapLogGc0, _gapLogGc1, _gapLogGc2;
    private bool _gapLogModeLogged;
    private TimeSpan _gapLogGcPause;
    // 見張りスレッド: 5ms ごとに起きて、自分が止められた最大時間を記録する（音切れがアプリ全体の停止か、出力経路だけの停止かを切り分ける）
    private static long _watchMaxGapTicks;
    private static System.Threading.Thread? _watchThread;
    private static void StartWatchdog()
    {
        if (_watchThread != null) return;
        _watchThread = new System.Threading.Thread(() =>
        {
            long last = System.Diagnostics.Stopwatch.GetTimestamp();
            while (true)
            {
                System.Threading.Thread.Sleep(5);
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                long gap = now - last;
                last = now;
                if (gap > System.Threading.Interlocked.Read(ref _watchMaxGapTicks))
                    System.Threading.Interlocked.Exchange(ref _watchMaxGapTicks, gap);
            }
        }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Highest, Name = "StallWatchdog" };
        _watchThread.Start();
    }
    private void LogAudioGaps()
    {
        long now = Environment.TickCount64;
        if (now - _gapLogTick < 1000) return;
        _gapLogTick = now;
        if (!_gapLogModeLogged)
        {
            _gapLogModeLogged = true;
            StartWatchdog();
            Logger.Log($"[Audio] output={_engine.OutputModeDescription} engineRate={_engine.WaveFormat.SampleRate}" +
                       (_engine.AsioFailedMessage != null ? $" asioFailed={_engine.AsioFailedMessage}" : ""));
        }
        var (maxGapMs, gapCount, maxReadMs, lastGapAt, samplesPerCall) = _engine.TakeCallbackGapStats();
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        TimeSpan gcPause = GC.GetTotalPauseDuration();
        double gcPauseMs = (gcPause - _gapLogGcPause).TotalMilliseconds;
        _gapLogGcPause = gcPause;
        double watchMs = System.Threading.Interlocked.Exchange(ref _watchMaxGapTicks, 0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (gapCount > 0)
        {
            double agoMs = (System.Diagnostics.Stopwatch.GetTimestamp() - lastGapAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var playing = new System.Text.StringBuilder();
            for (int k = 0; k < PlaybackController.KeyCount; k++)
                if (StateAt(k) != PadPlayState.Idle)
                    playing.Append($" {k}:{PadAt(k)?.Category}");
            Logger.Log($"[AudioGap] count={gapCount} maxGap={maxGapMs:F1}ms maxRead={maxReadMs:F2}ms lastGap={agoMs:F0}ms ago samplesPerCall={samplesPerCall} " +
                       $"watchdogMaxGap={watchMs:F1}ms gcPause={gcPauseMs:F1}ms gc0+{gc0 - _gapLogGc0} gc1+{gc1 - _gapLogGc1} gc2+{gc2 - _gapLogGc2} mem={GC.GetTotalMemory(false) / 1048576}MB " +
                       $"ws={Environment.WorkingSet / 1048576}MB loading={_bankLoading} playing=[{playing.ToString().Trim()}]");
        }
        _gapLogGc0 = gc0; _gapLogGc1 = gc1; _gapLogGc2 = gc2;
    }
#endif

    // VLC（映像）と NAudio（音声）の再生位置を比較し、ズレが続くときだけ音声をシークして補正する。
    // VLC の Time は ~500ms ごとにしか更新されないため、値が変わったときだけ比較する。
    private void SyncMovieAudio()
    {
        int padIdx = _currentMovieKey;
        if (padIdx < 0 || _movieCtrl.IsBuffering) return;

        var pad = PadAt(padIdx);
        if (pad == null || IsImageFile(pad.FilePath)) return;

        if (StateAt(padIdx) != PadPlayState.Playing) return;

        long rawVlcMs = _movieCtrl.GetCurrentVideoTimeMs();
        if (rawVlcMs < 0) { _vlcLastKnownTimeMs = -1; _videoSyncMismatchFrames = 0; return; }

        // VLC の Time が更新されていなければスキップ（~500ms ごとに1回だけ比較）
        if (rawVlcMs == _vlcLastKnownTimeMs) return;
        _vlcLastKnownTimeMs = rawVlcMs;

        // 壁掛け時計を VLC で補正（2秒以上ずれた場合のみ）
        if (_movieSecTick >= 0 && !_movieSecPaused)
        {
            int vlcSec = (int)(rawVlcMs / 1000);
            if (Math.Abs(vlcSec - _movieDisplayedSec) >= 2)
            {
                Logger.Log($"[WallClock] corrected: {_movieDisplayedSec}s→{vlcSec}s");
                _movieDisplayedSec = vlcSec;
                _movieSecTick      = Environment.TickCount64;
            }
        }

        var   src      = SrcAt(padIdx);
        float totalSec = src.FileTotalSec;
        if (totalSec <= 0f) return;

        long naudioMs = (long)(src.PlaybackPosition * totalSec * 1000f);
        long diffMs   = rawVlcMs - naudioMs;

        if (Math.Abs(diffMs) > 300 && Math.Abs(diffMs) <= 3000)
        {
            if (++_videoSyncMismatchFrames >= 2)
            {
                float fraction = Math.Clamp((float)(rawVlcMs / 1000.0) / totalSec, 0f, 1f);
                src.SeekToFraction(fraction);
                _videoSyncMismatchFrames = 0;
                Logger.Log($"[Sync] audio corrected: vlc={rawVlcMs}ms audio={naudioMs}ms diff={diffMs:+#;-#;0}ms");
            }
        }
        else
        {
            _videoSyncMismatchFrames = 0;
        }
    }

    // 黒画面状態を監視し、3秒継続した場合に DISPLAY を自動的に OFF→ON で復旧する
    private void CheckBlackScreen()
    {
        // 映像/画像パッドが再生中でない場合は黒画面チェックをスキップ（意図的な黒画面）
        bool isBlack = _movieCtrl.IsBlackScreen
            && (_currentMovieKey >= 0 || _imageDisplayingKey >= 0);

        if (isBlack)
        {
            _blackScreenFrames++;

            if (_blackScreenFrames == 1)
            {
                Logger.Log("[Display] Black screen detected");
                if (!_infoClearPending && !AnyConfirmPending)
                {
                    InfoLine2.Text             = BlackScreenMsg;
                    InfoLine2.Foreground       = BrushInfoWarnText;
                    InfoLine2Border.Background = BrushInfoWarnBg;
                }
            }

            // 3秒後に自動復旧（スタンバイ画像が設定されている場合のみ。黒画面が意図的な場合は対象外）
            if (_blackScreenFrames == 60 && !string.IsNullOrEmpty(_settings.MovieStandbyImagePath))
            {
                Logger.Log("[Display] Black screen: auto-recover (DISPLAY OFF→ON)");
                _movieCtrl.CloseDisplay();
                _movieCtrl.OpenDisplay();
                ResumeMovieIfPlaying(); // 映像を再起動（スタンバイ画面のままにしない）
            }
        }
        else
        {
            if (_blackScreenFrames > 0)
            {
                _blackScreenFrames = 0;
                Logger.Log("[Display] Black screen cleared");
                if (InfoLine2.Text == BlackScreenMsg)
                {
                    InfoLine2.Text             = "";
                    InfoLine2.Foreground       = BrushInfoNormal;
                    InfoLine2Border.Background = System.Windows.Media.Brushes.Transparent;
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // 動画壁掛け時計（整数秒カウンタ・1秒ごとにインクリメント・VLC補正対応）
    // ------------------------------------------------------------------
    private void StartMovieWallClock(double startSec)
    {
        _movieDisplayedSec = (int)startSec;
        _movieSecTick      = Environment.TickCount64;
        _movieSecPaused    = false;
    }

    private void PauseMovieWallClock()
    {
        if (_movieSecPaused) return;
        _movieSecPaused = true;
    }

    private void ResumeMovieWallClock()
    {
        if (!_movieSecPaused) return;
        _movieSecPaused = false;
        _movieSecTick   = Environment.TickCount64; // 再開時点から1秒計測を再スタート
    }

    private void UpdateActionButtons()
    {
        bool movieBgmPlay = _playback.HasMovieBgmPlaying();

        _pauseBd ??= PauseAllButton.Template.FindName("PauseBd", PauseAllButton) as System.Windows.Controls.Border;
        if (_pauseBd != null)
        {
            if (movieBgmPlay)
            {
                // 黄色になるのは PAUSE ボタン自身でまとめて一時停止したときのみ
                // 毎フレーム新しいブラシを入れると再描画とゴミが毎回出るため、変わったときだけ入れる
                var brush = _isPauseAllActive ? BrushPauseYellow : BrushPauseGreen;
                if (_pauseBd.BorderBrush != brush) _pauseBd.BorderBrush = brush;
            }
            else if (_isPauseAllActive)
            {
                // MOV/BGM が全部止まったらフラグをリセット（バンク切り替え等）
                _isPauseAllActive = false;
                _pauseBd.BorderBrush = BrushPauseGreen;
            }
        }
    }

    // ------------------------------------------------------------------
    // キーボードイベント
    // ------------------------------------------------------------------
    private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_authorTitleActive) { _authorTitleActive = false; UpdateTitle(); }
        // 通常インフォメーションを次のアクション（クリック）で消去
        if (_infoClearPending) { _infoClearPending = false; SetInfo2(""); }
        // メインウィンドウ内の任意のクリックでミキサースライダーのキーボードフォーカスをリセット
        Keyboard.ClearFocus();
    }

    // 音量・時間などの入力欄に入ったまま、ほかの場所（メニューバーなど）を押したら入力を確定して抜ける（v2.4.5〜）
    // メニューはクリックを自分で受けてしまい MouseDown が届かないので、Preview で受ける
    private void MainWindow_PreviewMouseDownRelease(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.FocusedElement is not System.Windows.Controls.TextBox tb) return;
        if (e.OriginalSource is DependencyObject src && IsInside(src, tb)) return; // 入力欄の中のクリックはそのまま
        // 論理フォーカスも外して LostFocus（＝確定）を起こす
        FocusManager.SetFocusedElement(FocusManager.GetFocusScope(tb), null);
        Keyboard.ClearFocus();
    }

    private static bool IsInside(DependencyObject? d, DependencyObject ancestor)
    {
        while (d != null)
        {
            if (d == ancestor) return true;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        // OnGlobalKey が handled=true にした場合、WPF は e.Handled=true で届ける
        if (e.IsRepeat || e.Handled) return;
        if (HandleKeyDown(e.Key)) e.Handled = true;
    }

    private void Window_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.M) ReleaseTalk(TalkHold.Key);
    }

    // M キー（TALK）を押したままウィンドウを離れると KeyUp が届かないため、解放扱いにする
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        ReleaseTalk(TalkHold.Key);
    }

    // Win32 メッセージレベルのグローバルキーフック
    // WPF の KeyDown（フォーカス依存）よりも先に処理されるため、ClearFocus 後でも確実に動作する
    private void OnGlobalKey(ref MSG msg, ref bool handled)
    {
        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP   = 0x0101;
        if (msg.message == WM_KEYUP)
        {
            // M キー（TALK）の解放はアクティブ状態に関係なく処理（押しっぱなし扱いで残らないように）
            if (KeyInterop.KeyFromVirtualKey((int)msg.wParam) == Key.M) ReleaseTalk(TalkHold.Key);
            return;
        }
        if (msg.message != WM_KEYDOWN || handled) return;
        if (_authorTitleActive) { _authorTitleActive = false; UpdateTitle(); }

        // このアプリのどのウィンドウもアクティブでない場合は他アプリの入力を妨げない
        if (!IsActive && !_movieCtrl.DisplayActive) return;

        // ダイアログが開いている場合はショートカット無効（ダイアログの操作を妨げない）
        if (OwnedWindows.OfType<Window>().Any(w => w.IsVisible)) return;

        var key = KeyInterop.KeyFromVirtualKey((int)msg.wParam);

        // メニュー（右クリック・メニューバー）の表示中の ESC はメニューを閉じるだけ（v2.5.11〜。もう一度押せば ALL CUT）
        if (key == Key.Escape && CloseOpenMenus()) { handled = true; return; }

        // リピートキーは無視（押し続けて音量・再生位置を動かせるよう、カーソルキーだけは通す）
        int lParam = msg.lParam.ToInt32();
        if ((lParam & 0x40000000) != 0 && key is not (Key.Up or Key.Down or Key.Left or Key.Right)) return;

        // MovieWindow がアクティブで自ウィンドウが非アクティブの場合のみ対象キーを絞る
        // （他アプリでの自由なタイピングを妨げないため）
        if (!IsActive)
        {
            bool isOurKey = key == Key.Escape || key == Key.D7 || key == Key.D8 || key == Key.D9 || key == Key.D0 ||
                            key == Key.Space || key == Key.Return || key == Key.M ||
                            key == Key.Y || key == Key.N || key == Key.Z ||
                            _keyMapper.GetPadIndex(key).HasValue ||
                            _keyMapper.GetBankIndex(key).HasValue;
            if (!isOurKey) return;
        }

        if (HandleKeyDown(key)) handled = true;
    }

    // 開いている右クリックメニュー（v2.5.11〜。ESC で閉じるため）
    private readonly HashSet<ContextMenu> _openContextMenus = [];

    private void TrackContextMenus()
    {
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent,
            new RoutedEventHandler((s, _) => _openContextMenus.Add((ContextMenu)s)));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent,
            new RoutedEventHandler((s, _) => _openContextMenus.Remove((ContextMenu)s)));
    }

    /// <summary>右クリックメニュー・メニューバーが開いていれば閉じて true。</summary>
    private bool CloseOpenMenus()
    {
        bool closed = false;
        foreach (var cm in _openContextMenus.ToList())
        {
            if (cm.IsOpen) { cm.IsOpen = false; closed = true; }
        }
        _openContextMenus.Clear();
        foreach (var mi in MainMenu.Items.OfType<MenuItem>().Where(mi => mi.IsSubmenuOpen))
        {
            mi.IsSubmenuOpen = false;
            closed = true;
        }
        return closed;
    }

    // true を返した場合は e.Handled = true にする
    private bool HandleKeyDown(Key key)
    {
        // TextBox フォーカス中（文字入力モード）はすべてのショートカットを無効化
        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;

        // TALK（M キー。v2.5.1 までは L）: 本番中に確認待ちがあっても操作できるよう最優先で処理
        if (key == Key.M)
        {
            PressTalk(TalkHold.Key);
            return true;
        }

        // 確認待ちでなければ、通常インフォメーションをキー操作で消去
        if (_infoClearPending && !AnyConfirmPending) { _infoClearPending = false; SetInfo2(""); }

        // Y/N 確認中（インフォメーションの Y・N ボタンと同じ。v2.5.6〜 AnswerConfirm にまとめた）
        if (key is Key.Y or Key.N && AnswerConfirm(key == Key.Y)) return true;
        // 確認中の ESC は N と同じ（キャンセルして元に戻る。v2.9.8〜）。この 1 回は ALL CUT にならない（もう一度押せば ALL CUT）。
        // MIDI・画面のボタンの ALL CUT はいつでも効く
        if (key == Key.Escape && AnyConfirmPending && AnswerConfirm(false)) return true;

        // カット・コピー・ペースト（Ctrl+X / C / V）・削除（Del）: マウスが乗っているパッド・バンク（v2.3.9〜）
        // パッドキー（X・C・V）より先に受ける。音量などの入力中は文字の編集に使う
        if (Keyboard.Modifiers == ModifierKeys.Control && key is Key.X or Key.C or Key.V)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;
            HandleClipboardKey(key);
            return true;
        }
        if (Keyboard.Modifiers == ModifierKeys.None && key == Key.Delete)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;
            DeleteHovered();
            return true;
        }

        // マウスが乗っているパッドの音量（↑↓: 1% / Shift: 10%）・再生位置（←→: 1 秒 / Shift: 10 秒）（v2.4.1〜）
        if (key is Key.Up or Key.Down or Key.Left or Key.Right
            && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            // メニューを開いているときはメニューの移動に使う
            if (Keyboard.FocusedElement is MenuItem or System.Windows.Controls.ContextMenu) return false;
            // 波形にマウスが乗っていれば拡大・縮小・スクロール（v2.5.3〜）
            if (HandleWaveArrow(key, Keyboard.Modifiers == ModifierKeys.Shift)) return true;
            var pad = _padButtons.FirstOrDefault(b => b.IsMouseOver);
            if (pad == null) { SetInfo2Warning(L.S("Str_Info_NoHoverPad")); return true; }
            bool shift = Keyboard.Modifiers == ModifierKeys.Shift;
            if (key is Key.Up or Key.Down) pad.StepVolume((key == Key.Up ? 1 : -1) * (shift ? 10 : 1));
            else                           pad.StepPlayPosition((key == Key.Right ? 1f : -1f) * (shift ? 10f : 1f));
            return true;
        }

        // ファイルメニューショートカット（Ctrl+N/O/S/Z/Y）
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (key == Key.N) { Menu_New(null!, null!);      return true; }
            if (key == Key.O) { Menu_Open(null!, null!);     return true; }
            if (key == Key.S) { Menu_Save(null!, null!);     return true; }
            if (key == Key.E) { Menu_Settings(null!, null!); return true; }
            if (key == Key.R) { RenameHovered(); return true; } // マウスが乗っているパッド・バンクの名前を変更（v2.5.1〜）
            if (key == Key.D) { DetailHovered(); return true; } // マウスが乗っているパッド・バンクの詳細設定（v3.0.10〜）
            if (key == Key.Z) { ExecuteUndo(); return true; }
            if (key == Key.Y) { ExecuteRedo(); return true; }
            if (key == Key.Q) { Menu_Exit(null!, null!); return true; } // 終了（v2.5.10〜。× と同じく確認してから）
        }

        // メイン画面の全画面トグル（F11。最大化でも全画面になる。v2.4.3〜）
        if (key == Key.F11 && Keyboard.Modifiers == ModifierKeys.None)
        {
            SetMainFullScreen(!_mainFullScreen);
            return true;
        }

        // パニック
        if (key == Key.Escape)
        {
            ExecutePanic();
            return true;
        }

        // LOCK ボタン（[7]キー。v2.9.3〜。v2.5.2〜v2.9.2 は 8、v2.5.1 までは 9）
        if (key == Key.D7)
        {
            SetLocked(!_isLocked);
            return true;
        }

        // FULL ボタン（[8]キー。v2.9.3〜。v2.5.2〜v2.9.2 は 9、v2.5.1 までは 0）
        if (key == Key.D8)
        {
            if (_isLocked) return true;
            _fullBd ??= FullButton.Template.FindName("FullBd", FullButton) as System.Windows.Controls.Border;
            if (_fullBd != null) { _fullBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)); _fullBd.BorderThickness = new Thickness(2.5); }
            _movieCtrl.ToggleFullScreen();
            UpdateFullButton(_movieCtrl.IsFullScreen);
            return true;
        }

        // STANDBY PIC ボタン（[0]キー、v2.9.3〜）。本番中に使う操作なので LOCK 中も受け付ける
        if (key == Key.D0)
        {
            ToggleStandbyPic();
            return true;
        }

        // DISPLAY ボタン（[9]キー。v2.9.3〜。v2.5.2〜v2.9.2 は 0、v2.5.1 までは -）
        if (key == Key.D9)
        {
            if (_isLocked) return true;
            _dispBd ??= DispButton.Template.FindName("DispBd", DispButton) as System.Windows.Controls.Border;
            if (_dispBd != null) { _dispBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)); _dispBd.BorderThickness = new Thickness(2.5); }
            bool dispWasActive = _movieCtrl.DisplayActive;
            _movieCtrl.ToggleDisplay();
            if (_movieCtrl.DisplayActive && !dispWasActive)
                ResumeMovieIfPlaying();
            return true;
        }

        // ALL FADE（Spaceキー）
        if (key == Key.Space)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;
            ExecuteAllFade();
            return true;
        }

        // PAUSE（ENTERキー）
        if (key == Key.Return)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;
            ExecutePauseAll();
            return true;
        }

        // パッドキー
        var padIdx = _keyMapper.GetPadIndex(key);
        if (padIdx.HasValue)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return false;
            // 動画バッファリング中はMOVIEカテゴリパッドの操作を無視（静止画は除外）
            var padSets0 = _playback.GetPadSettings(padIdx.Value);
            var padCat = padSets0?.Category;
            if (IsVideoPad(padSets0) && _movieCtrl.IsBuffering)
            {
                Logger.Log($"[MW] Pad{padIdx.Value + 1} blocked: buffering");
                SetInfo2(L.S("Str_Info_Buffering"));
                return true;
            }

            TriggerPadWithMovie(ViewKey(padIdx.Value));
            return true;
        }

        // バンクキー
        var bankIdx = _keyMapper.GetBankIndex(key);
        if (bankIdx.HasValue)
        {
            RequestBankSwitch(bankIdx.Value);
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // パッド右クリック
    // ------------------------------------------------------------------
    private void PadRightClick(int padIndex, MouseButtonEventArgs e)
    {
        NoteWavePadIndex(padIndex); // 右クリックした BGM / MOV / SE を波形に出す（v2.5.3〜）
        Keyboard.ClearFocus();
        int key = ViewKey(padIndex);
        var state = _playback.GetPadState(padIndex);
        bool imageActive = _imageDisplayingKey == key;
        bool isFrozen = _freezeLastFrameKey == key; // FreezeLastFrame フリーズ中

        // LOCK中はアイドル時のメニューなし（編集はできない。再生中・フリーズ中は許可）
        bool idle = state == PadPlayState.Idle && !imageActive && !isFrozen;
        var pad0 = _playback.GetPadSettings(padIndex);
        if (_isLocked && idle)
        {
            e.Handled = true;
            return;
        }
        bool isImagePad = pad0 != null && IsImageFile(pad0.FilePath);
        bool isMovPad   = IsVideoPad(pad0);
        var cm = new ContextMenu();

        if (state != PadPlayState.Idle || imageActive || isFrozen)
        {
            bool duringPauseAll = _isPauseAllActive;
            // MOV 一時停止中（PAUSE または FreezeLastFrame）はフェードアウト有効
            bool pausedMov = isMovPad && (isFrozen || state == PadPlayState.Paused);
            // PAUSE ALL中の一時停止 BGM もフェードアウト可能（音なし即停止）
            bool pausedBgm = duringPauseAll && pad0?.Category == AudioCategory.BGM && state == PadPlayState.Paused;
            var fadeOut = new MenuItem { Header = L.S("Str_CM_FadeOut"), IsEnabled = !duringPauseAll || pausedMov || pausedBgm };
            fadeOut.Click += (_, _) =>
            {
                if (pausedMov)
                {
                    EndLoopChainOf(key);
                    // 一時停止中パッドは音声もフェードアウト。フリーズ中は音声 Idle 済みのため不要。
                    if (state == PadPlayState.Paused)
                        SrcAt(key).Stop(_settings.LongFadeDuration);
                    _freezeLastFrameKey = -1;
                    _currentMovieKey = -1; // フェード開始時にクリア: FreezeLastFrame が再起動しないよう防止
                    _movieSecPaused = false;    // 一時停止状態を強制解除（フェード後に黄色点滅が残らないようにする）
                    _movieSecTick = -1;
                    CancelVideoLoop();
                    _movieCtrl.FadeVideo(_settings.LongFadeDuration);
                    if (duringPauseAll)
                        Dispatcher.InvokeAsync(CheckReleasePauseAll, System.Windows.Threading.DispatcherPriority.Background);
                }
                else if (pausedBgm)
                {
                    // PAUSE中BGM: 音は既に無音なので即停止
                    EndLoopChainOf(key);
                    SrcAt(key).StopImmediate();
                    Dispatcher.InvokeAsync(CheckReleasePauseAll, System.Windows.Threading.DispatcherPriority.Background);
                }
                else
                {
                    TriggerPadWithMovie(key, fadeOut: true);
                }
            };
            var cutOut = new MenuItem { Header = L.S("Str_CM_CutOut") };
            cutOut.Click += (_, _) =>
            {
                if (isFrozen)
                {
                    // FreezeLastFrame フリーズ状態: 音声と映像を停止
                    EndLoopChainOf(key);
                    SrcAt(key).StopImmediate();
                    _freezeLastFrameKey = -1;
                    _movieSecPaused = false;
                    _movieSecTick = -1;
                    CancelVideoLoop();
                    _movieCtrl.StopVideo();
                }
                else
                {
                    TriggerPadWithMovie(key, stopImmediate: true);
                    // PAUSE中カットアウト後、一時停止対象パッドがなくなった場合はPAUSE解除
                    if (duringPauseAll)
                        Dispatcher.InvokeAsync(CheckReleasePauseAll, System.Windows.Threading.DispatcherPriority.Background);
                }
            };
            // PAUSE ALL中でも一時停止/再開を選択可（個別再開 + PAUSE ALL解除）
            // FreezeLastFrame中は「再生」として有効化（クリックで最初から再トリガー）
            bool pauseEnabled = !isImagePad && pad0?.Category != AudioCategory.SE;
            var pauseResume = new MenuItem { Header = L.S("Str_CM_PauseResume"), IsEnabled = pauseEnabled };
            pauseResume.Click += (_, _) =>
            {
                if (duringPauseAll && state == PadPlayState.Paused)
                {
                    // PAUSE ALL中の個別再開: このパッドのみ再開しPAUSE ALL解除
                    _isPauseAllActive = false;
                    _playback.ForcePauseResumePad(key);
                    if (isMovPad && !isImagePad) { _movieCtrl.ResumeVideo(); ResumeMovieWallClock(); }
                    UpdateActionButtons();
                }
                else if (isFrozen)
                {
                    // FreezeLastFrame フリーズ中: フリーズを解除して停止（Idle へ戻す）
                    _freezeLastFrameKey = -1;
                    _movieSecPaused = false;
                    _movieSecTick = -1;
                    CancelVideoLoop();
                    _currentMovieKey = -1;
                    _pendingAudioKey = -1;
                    _movieCtrl.StopVideo();
                }
                else
                    PausePadWithMovie(key);
            };
            cm.Items.Add(fadeOut);
            cm.Items.Add(cutOut);
            cm.Items.Add(pauseResume);
        }
        else
        {
            var pad = _playback.GetPadSettings(padIndex);

            var detail = new MenuItem { Header = L.S("Str_CM_Detail"), InputGestureText = "Ctrl+D" };
            detail.Click += (_, _) => OpenPadDetail(padIndex);
            cm.Items.Add(detail);

            // 名前を変更（v2.5.1〜）
            var rename = new MenuItem { Header = L.S("Str_CM_Rename"), InputGestureText = "Ctrl+R",
                                        IsEnabled = !string.IsNullOrEmpty(pad?.FilePath) };
            rename.Click += (_, _) => AfterMenuClosed(() => BeginPadRename(padIndex));
            cm.Items.Add(rename);

            if (pad != null)
            {
                cm.Items.Add(new Separator());

                bool hasFile = !string.IsNullOrEmpty(pad.FilePath);
                var cutItem = new MenuItem { Header = L.S("Str_CM_Cut"), InputGestureText = "Ctrl+X", IsEnabled = hasFile };
                cutItem.Click += (_, _) => CopyPad(padIndex, cut: true);
                cm.Items.Add(cutItem);

                var copyItem = new MenuItem { Header = L.S("Str_CM_Copy"), InputGestureText = "Ctrl+C", IsEnabled = hasFile };
                copyItem.Click += (_, _) => CopyPad(padIndex, cut: false);
                cm.Items.Add(copyItem);

                // ペースト（v2.3.8〜）: マウスを乗せると右に 挿入 / 入れ替え / 上書き（D&D のメニューと同じ。キャンセルはなし）
                var pasteItem = new MenuItem { Header = L.S("Str_CM_Paste"), InputGestureText = "Ctrl+V", IsEnabled = _clipboardPad != null };
                if (_clipboardPad != null)
                    foreach (var it in PadPasteItems(padIndex)) pasteItem.Items.Add(it);
                cm.Items.Add(pasteItem);

                var clear = new MenuItem { Header = L.S("Str_CM_Delete"), InputGestureText = "Del", IsEnabled = hasFile };
                clear.Click += (_, _) => DeletePad(padIndex);
                cm.Items.Add(clear);
            }
        }

        ikePon.UI.MenuCancel.Add(cm); // 一番下に「キャンセル」（v2.5.11〜）
        cm.Closed += (_, _) => Dispatcher.BeginInvoke(Keyboard.ClearFocus);
        cm.IsOpen = true;
        e.Handled = true;
    }

    // 映像初回フレーム表示時に呼ばれる。保留中の音声があれば VLC 位置から起動する。
    private void OnMovieVideoShown(long vlcMs)
    {
        if (_pendingAudioKey >= 0)
        {
            int   pad    = _pendingAudioKey;
            _pendingAudioKey = -1;
            _videoLoopingKey = -1; // 黄色枠の維持はここで解除（音声が Playing になるので自然に維持される）
            float vlcSec = (float)(vlcMs / 1000.0);
            SrcAt(pad)
                .Trigger(vlcSec, _pendingAudioEndSec, 0f, _pendingAudioShouldLoop, _pendingAudioLoopStartSec,
                         _pendingAudioFadeInSec, _pendingAudioEndFadeSec);
            StartMovieWallClock(vlcSec);
            Logger.Log($"[Main] VideoShown: audio triggered at vlc={vlcSec:F3}s loop={_pendingAudioShouldLoop}");
            return;
        }
        if (_pendingPauseAfterVideoShown)
        {
            _pendingPauseAfterVideoShown = false;
            _movieCtrl.PauseVideo();
            Logger.Log($"[Main] VideoShown: paused after display restore (vlc={vlcMs}ms)");
            return;
        }
        Logger.Log($"[Main] VideoShown: no pending audio (vlc={vlcMs}ms)");
    }

    // 動画最終フレーム静止ハンドラ（FreezeLastFrame）: 音声を即カットアウト。
    // 映像が最終フレームで止まると同時に音声も停止させる（Bug2仕様）。
    // フェード中（_currentMovieKey=-1）の場合はFadingOut中のMovieパッドを検索して停止。
    private void OnVideoFreezeAtEnd()
    {
        int padIdx = _currentMovieKey;
        if (padIdx < 0) padIdx = FindFadingMoviePad();
        if (padIdx < 0) return;
        Logger.Log($"[Main] VideoFreezeAtEnd: StopImmediate key={padIdx}");
        SrcAt(padIdx).StopImmediate();
    }

    // フェード中に動画が終端に達したハンドラ（Stop/Loop AfterPlayback）: 音声を即カットアウト。
    private void OnVideoEndedWhileFading()
    {
        int padIdx = FindFadingMoviePad();
        if (padIdx < 0) return;
        Logger.Log($"[Main] VideoEndedWhileFading: StopImmediate key={padIdx}");
        SrcAt(padIdx).StopImmediate();
    }

    // FadingOut 状態の Movie カテゴリパッドを検索してキーを返す（見つからなければ -1）。
    private int FindFadingMoviePad()
    {
        for (int k = 0; k < PlaybackController.KeyCount; k++)
        {
            if (StateAt(k) != PadPlayState.FadingOut) continue;
            if (IsVideoPad(PadAt(k))) return k;
        }
        return -1;
    }

    // ------------------------------------------------------------------
    // 動画ループ終端ハンドラ（MovieController.VideoLoopEndReachedから呼ばれる）
    // 音声を即座に停止 → 300ms 黒画面・無音 → 音声+映像を同時再起動
    // ------------------------------------------------------------------
    private void OnVideoLoopEndReached()
    {
        int padIdx = _currentMovieKey;
        if (padIdx < 0) return;

        var pad = PadAt(padIdx);
        if (pad == null || string.IsNullOrEmpty(pad.FilePath)) return;

        // 音声を即座に停止（NAudioループを中断して黒画面期間中は無音にする）
        SrcAt(padIdx).StopImmediate();
        _videoLoopingKey = padIdx; // 300ms間、黄色枠を維持する

        string capturedPath  = pad.FilePath;
        float  capturedEnd   = pad.EndPositionSec;
        int    capturedRot   = pad.RotationDeg;
        float  capturedLoop  = pad.LoopStartSec;
        float  capturedStart = pad.StartPositionSec;
        // LoopStartSec が設定されていればそこから、なければ StartPositionSec から再生
        float  restartSec    = capturedLoop >= 0f ? capturedLoop : capturedStart;
        int    capturedPad   = padIdx;
        int    capturedSess  = ++_movieLoopSession;

        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            // 停止・別パッド再生などでループがキャンセルされた（CancelVideoLoop）→ 再起動しない
            if (_videoLoopingKey != capturedPad) return;
            // _videoLoopingKey は通常ループ時は VideoShown まで保持（黄色枠維持）

            bool displayOn      = VideoOutFor(capturedPad); // 試聴で映像を出さないときは音だけでループ（v3.2.19〜）
            bool sessionChanged = _movieLoopSession != capturedSess;

            if (!displayOn || sessionChanged)
            {
                // DISP OFF またはセッション変更：音声を即時起動（VideoShown は来ない or 不定）
                _videoLoopingKey = -1; // 即時解除（音声が再開されるので枠は再度 Playing になる）
                SrcAt(capturedPad)
                    .Trigger(restartSec, capturedEnd, 0f, shouldLoop: true, capturedLoop);
                StartMovieWallClock(restartSec);

                if (sessionChanged && displayOn)
                {
                    ++_movieLoopSession;
                    _currentMovieKey = capturedPad;
                    _movieCtrl.PlayVideo(capturedPath, restartSec, capturedEnd, AfterPlaybackBehavior.Loop, rotationDeg: capturedRot);
                    Logger.Log($"[MW] Video loop: session changed, audio+video restart (pad={capturedPad})");
                }
                else
                {
                    Logger.Log($"[MW] Video loop: {(displayOn ? "session changed" : "display off")}, audio-only (pad={capturedPad})");
                }
                return;
            }

            // 通常ループ：映像の初回フレームまで音声を保留
            // _currentMovieKey を再セット（UiTimer が Idle 検知で -1 にする前に確保）
            _currentMovieKey     = capturedPad;
            _pendingAudioKey     = capturedPad;
            _pendingAudioEndSec       = capturedEnd;
            _pendingAudioLoopStartSec = capturedLoop;
            _pendingAudioShouldLoop   = true;
            _pendingAudioFadeInSec    = 0f; // ループ再開はフェードインしない
            _pendingAudioEndFadeSec   = 0f;
            // _videoLoopingKey は VideoShown 後に OnMovieVideoShown でクリアする

            _movieCtrl.PlayVideo(capturedPath, restartSec, capturedEnd, AfterPlaybackBehavior.Loop, rotationDeg: capturedRot);
            Logger.Log($"[MW] Video loop restart: video first, audio deferred (pad={capturedPad} restartSec={restartSec:F2})");
        };
        t.Start();
        Logger.Log($"[MW] Video loop end: 300ms black+silence timer started (pad={padIdx})");
    }

    // ------------------------------------------------------------------
    // パッドトリガー（音声 + 動画連動）
    // ------------------------------------------------------------------
    /// <param name="key">パッドの通し番号（bank * 16 + pad）。表示中以外のバンクのパッドも指定できる</param>
    /// <param name="fromLoop">「次の同じカテゴリを再生」が次のパッドを出すとき true（その状態は呼び出し元が管理する）</param>
    // 試聴で映像を DISPLAY に出さないパッド（v3.2.19〜。パッドのプレビューが ON のとき。-1 = なし）
    private int _auditionNoVideoKey = -1;

    /// <summary>このパッドの映像を DISPLAY に出すか（DISPLAY ON で、試聴の映像なしでない）</summary>
    private bool VideoOutFor(int key) => _movieCtrl.DisplayActive && key != _auditionNoVideoKey;

    private void TriggerPadWithMovie(int key, bool fadeOut = false, bool stopImmediate = false, bool fromLoop = false,
                                     float? startAt = null)
    {
        Logger.Log($"[MW] TriggerPad key={key} fadeOut={fadeOut} stopImmediate={stopImmediate} fromLoop={fromLoop}");
        var pad = PadAt(key);
        if (!fadeOut && !stopImmediate) NoteWavePad(key); // 再生した BGM / MOV / SE を波形に出す（v2.5.3〜）
        bool isImagePad = IsImageFile(pad?.FilePath);
        bool isMoviePad = IsVideoPad(pad);

        // 手で操作したとき: 「次を再生」のパッドの停止・新しく出したパッドからの続き・ほかのパッドとの排他を反映する
        if (!fromLoop) OnUserTriggerForLoop(key, pad, fadeOut, stopImmediate);

        // v2.2.1〜 旧パッドのフェードアウトは待たない（黒を通した切り替えを廃止）。次のパッドを出すことを優先し、旧パッドはカットアウト
        // （BGM → BGM のクロスフェードは PlaybackController.TriggerPad）

        if (isImagePad)
        {
            // 試聴で映像を出さない静止画は何もしない（音がない。中身は小窓で見える、v3.2.19〜）
            if (key == _auditionNoVideoKey && !fadeOut && !stopImmediate) return;
            // 静止画パッド: 音声なし、映像のみ制御
            if (stopImmediate)
            {
                StopImage();
            }
            else if (fadeOut)
            {
                FadeOutImage();
            }
            else if (_imageDisplayingKey == key)
            {
                // 同じ画像が表示中 → 停止（フェードアウト ON ならフェードアウト、OFF ならカットアウト）
                if (pad!.FadeOut) FadeOutImage();
                else              StopImage();
            }
            else
            {
                // 新規表示の前に同カテゴリの音声再生を停止（音声→静止画の順で操作したとき）
                _playback.StopMovieAudioPads();
                CancelVideoLoop(); _currentMovieKey = -1; // 動画ループ再起動をキャンセル
                _freezeLastFrameKey = -1; // MOV の最終フレーム静止も PIC で置き換える
                _pendingAudioKey    = -1;
                _currentVideoIsPic       = false;
                _movieCtrl.PlayVideo(pad!.FilePath!, pad.StartPositionSec, pad.EndPositionSec, PlaybackController.VideoAfterOf(pad),
                                     _playback.FadeInSecOf(pad), pad.RotationDeg);
                _imageDisplayingKey = key;
                StartImageEndTimer(key, pad);
            }
            return;
        }

        // 音声パッド（動画含む）: 再生前の状態を記録（同パッド再押し判定）
        // FadingOut は「再生中」扱いにしない → フェードアウト中タップは新規再生として処理
        var stateBefore = StateAt(key);
        bool wasActive  = stateBefore == PadPlayState.Playing || stateBefore == PadPlayState.Paused;

        // ALL FADEやPAUSEボタン有効中のパッド操作：グローバル状態を解除し、個別FADE/PAUSE状態へ切り替える
        if ((_fadeAnimTimer != null || _isPauseAllActive) && !fadeOut && !stopImmediate)
        {
            // ALL FADEアニメを終了（フェードアウト中のパッドはそのまま継続）
            if (_fadeAnimTimer != null)
            {
                _fadeAnimTimer.Stop();
                _fadeAnimTimer = null;
                _fadeCutBd ??= FadeCutButton.Template.FindName("FadeCutBd", FadeCutButton) as System.Windows.Controls.Border;
                if (_fadeCutBd != null)
                    _fadeCutBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x88, 0xFF));
            }

            // PAUSEを解除（一時停止中の同パッドが再度押された場合は再開して終了）
            if (_isPauseAllActive)
            {
                _isPauseAllActive = false;
                if (stateBefore == PadPlayState.Paused)
                {
                    _playback.ForcePauseResumePad(key);
                    if (isMoviePad && !isImagePad) _movieCtrl.ResumeVideo();
                    UpdateActionButtons();
                    return;
                }
            }

            UpdateActionButtons();
            // 以降は通常のパッドトリガー処理（同カテゴリの一時停止/フェード中パッドは TriggerPad 内で停止）
        }

        // パッドの現在時間表示値を再生開始位置として使用（詳細設定の StartPositionSec とは独立）。
        // 「次を再生」で出すパッド・表示中以外のバンクのパッドは詳細設定の再生開始位置
        float startSecOverride = startAt ?? (!fromLoop && IsViewKey(key)
            ? _padButtons[PlaybackController.PadOfKey(key)].CurrentStartSec
            : pad?.StartPositionSec ?? 0f); // startAt: 詳細設定の試聴で始める秒（v3.0.13〜）

        // FreezeLastFrame フリーズ中の同パッドタップ → 再トリガーせず TapBehavior に従って停止
        if (_freezeLastFrameKey == key && !fadeOut && !stopImmediate)
        {
            _freezeLastFrameKey = -1;
            CancelVideoLoop();
            _currentMovieKey = -1;
            _pendingAudioKey = -1;
            if (pad?.FadeOut == true)
                _movieCtrl.FadeVideo(_settings.LongFadeDuration);
            else
                _movieCtrl.StopVideo();
            Logger.Log($"[MW] FreezeLastFrame tap: FadeOut={pad?.FadeOut}");
            return;
        }

        // 新規動画再生（初回・wasActive=false）: 映像の初回フレームまで音声を保留する
        bool isNewMoviePlay = isMoviePad && !isImagePad && !fadeOut && !stopImmediate
                              && !wasActive && !string.IsNullOrEmpty(pad?.FilePath);
        if (isNewMoviePlay)
        {
            if (!_playback.PrepareMovieAudio(key)) return; // インターロック
            bool noVideo = key == _auditionNoVideoKey; // 試聴で映像を出さない: DISPLAY の状態（いま出している動画のループなど）には触れない（v3.2.23〜）
            _pendingAudioKey     = key;
            _pendingAudioEndSec       = pad!.EndPositionSec;
            _pendingAudioLoopStartSec = PlaybackController.LoopStartOf(pad, fromStartPos: startAt != null); // 試聴は再生開始位置へ戻る（v3.2.24〜）
            _pendingAudioShouldLoop   = pad.AfterPlayback == AfterPlaybackBehavior.Loop;
            _pendingAudioFadeInSec    = _playback.FadeInSecOf(pad);
            _pendingAudioEndFadeSec   = _playback.EndFadeSecOf(pad);
            if (!noVideo)
            {
                _freezeLastFrameKey  = -1;
                CancelVideoLoop(); _currentMovieKey = key;
                _movieSecTick = -1; // 前の再生の時計を止める（最初の映像が出たら StartMovieWallClock で始める、v3.0.6〜）
                _currentVideoIsPic = pad.Category == AudioCategory.Picture;
            }
            if (VideoOutFor(key))
            {
                // DISPLAY ON: VideoShown 発火まで音声を保留
                _movieCtrl.PlayVideo(pad.FilePath!, startSecOverride, pad.EndPositionSec, PlaybackController.VideoAfterOf(pad),
                                     _pendingAudioFadeInSec, pad.RotationDeg);
                _videoBufferingKey = VideoImageExtensions.Contains(System.IO.Path.GetExtension(pad.FilePath!))
                                          && !IsImageFile(pad.FilePath) ? key : -1;
            }
            else
            {
                // DISPLAY OFF: 映像なしで即時音声開始。DISPLAY ON 時に ResumeMovieIfPlaying で映像を再開する
                _pendingAudioKey = -1;
                SrcAt(key)
                    .Trigger(startSecOverride, _pendingAudioEndSec, 0f, _pendingAudioShouldLoop, _pendingAudioLoopStartSec,
                             _pendingAudioFadeInSec, _pendingAudioEndFadeSec);
                if (noVideo) return; // 試聴: 映像の時計・状態はそのまま
                StartMovieWallClock(startSecOverride);
                _videoBufferingKey = -1;
            }
            _imageDisplayingKey = -1;
            return;
        }

        // MOV と BGM は同時に鳴らさない: BGM の新規再生前に MOV（再生中・映像待ち・最終フレーム静止）があるか記録
        bool isBgmPad = pad?.Category == AudioCategory.BGM;
        bool movieWasActive = isBgmPad && !fadeOut && !stopImmediate && !wasActive && IsMovieSlotBusy();

        _playback.TriggerPad(key, fadeOut, stopImmediate, startSecOverride, loopFromStartPos: startAt != null);

        if (movieWasActive && StateAt(key) == PadPlayState.Playing)
        {
            // MOV の音声は TriggerPad 内で停止済み（フェードアウト中の音声も即停止）。映像も停止してスタンバイへ
            bool movieFading = IsMovieVideoFading();
            Logger.Log($"[MW] BGM key={key} started: stopping movie video (fading={movieFading})");
            CancelVideoLoop();
            _currentMovieKey    = -1;
            _pendingAudioKey    = -1;
            _freezeLastFrameKey = -1;
            _videoBufferingKey  = -1;
            _movieSecPaused = false;
            _movieSecTick   = -1;
            if (movieFading) _movieCtrl.CompleteFade(); // フェードアウトを即座に終える
            else             _movieCtrl.StopVideo();
        }

        if (!isMoviePad) return;

        // 試聴で映像を出していないパッドを止める・再押し: 音だけ（TriggerPad で処理済み）。DISPLAY には触れない
        // （v3.2.23〜。それまでは映像の停止を通って、本番の画面が一瞬黒くなっていた）
        if (key == _auditionNoVideoKey)
        {
            if (_pendingAudioKey == key) _pendingAudioKey = -1;
            return;
        }

        if (stopImmediate)
        {
            CancelVideoLoop(); _currentMovieKey = -1;
            _pendingAudioKey = -1;
            _movieCtrl.StopVideo();
            _imageDisplayingKey = -1;
        }
        else if (fadeOut)
        {
            CancelVideoLoop();
            _currentMovieKey = -1; // フェード開始時にクリア: FreezeLastFrame が再起動しないよう防止
            _pendingAudioKey = -1;
            _movieSecPaused = false;    // 一時停止状態を強制解除
            _movieSecTick = -1;
            _movieCtrl.FadeVideo(_settings.LongFadeDuration);
            _imageDisplayingKey = -1;
        }
        else if (wasActive && pad?.TapBehavior == TapBehavior.PauseResume)
        {
            // 一時停止／再開: 音声は TriggerPad 内で処理済み。映像をそれに同期
            var stateAfter = StateAt(key);
            if (stateAfter == PadPlayState.Paused) { _movieCtrl.PauseVideo(); PauseMovieWallClock(); }
            else if (stateAfter == PadPlayState.Playing) { _movieCtrl.ResumeVideo(); ResumeMovieWallClock(); }
        }
        else if (wasActive)
        {
            // 同パッド再押し → 音声停止済み → 映像も同様に停止（フェードアウト ON ならフェード、OFF ならカット）
            bool cutOut = pad?.FadeOut != true;
            CancelVideoLoop(); _currentMovieKey = -1;
            _pendingAudioKey = -1;
            if (cutOut)
                _movieCtrl.StopVideo();
            else
                _movieCtrl.FadeVideo(_settings.LongFadeDuration);
            _imageDisplayingKey = -1;
        }
    }

    /// <summary>表示中の静止画をカットアウトする。</summary>
    private void StopImage()
    {
        _movieCtrl.StopVideo();
        _imageDisplayingKey = -1;
    }

    /// <summary>表示中の静止画をフェードアウトする（既定は全体設定のフェードアウト時間）。</summary>
    private void FadeOutImage(float sec = -1f)
    {
        if (sec <= 0f) sec = _settings.LongFadeDuration;
        _movieCtrl.FadeVideo(sec);
        _imageFadingKey = _imageDisplayingKey;
        _imageFadeStartTick  = Environment.TickCount64;
        _imageFadeDuration   = sec;
        _imageDisplayingKey = -1;
    }

    /// <summary>
    /// ループしないスライドショーのパッドが 1 周した（v2.9.5〜）。静止画の表示時間が来たときと同じく、
    /// フェードアウト ON ならフェードアウト、OFF なら消す。「次のPICを再生」なら消えたあと次へ進む
    /// </summary>
    private void OnSlideShowLapEnded(string folder)
    {
        if (_imageDisplayingKey < 0) return;
        var pad = PadAt(_imageDisplayingKey);
        if (pad == null || !string.Equals(pad.FilePath, folder, StringComparison.OrdinalIgnoreCase)) return;
        Logger.Log($"[MW] Slideshow lap ended: key={_imageDisplayingKey} fade={pad.FadeOut}");
        if (pad.FadeOut) FadeOutImage();
        else             StopImage();
    }

    // 静止画の再生終了位置（表示時間、v2.1.2〜）。空欄・0 なら出しっぱなし
    private DispatcherTimer? _imageEndTimer;

    /// <summary>静止画の表示時間を数え始める。終了位置に来たら停止（フェードアウト ON なら終了位置でちょうど消えるようにフェードアウト）。</summary>
    private void StartImageEndTimer(int key, PadSettings pad)
    {
        _imageEndTimer?.Stop();
        _imageEndTimer = null;
        if (pad.EndPositionSec <= 0f) return;

        long startTick = Environment.TickCount64;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        t.Tick += (_, _) =>
        {
            // 別の操作で消えた・差し替わった → 何もしない
            if (_imageDisplayingKey != key || _imageEndTimer != t) { t.Stop(); return; }
            // 表示中に ＞ を切り替えても効くよう、毎回その時点のフェードアウト設定を見る（v2.1.5〜）
            double endSec  = pad.EndPositionSec;
            if (endSec <= 0f) return; // 表示中に空欄にした → 出しっぱなし
            double fadeSec = pad.FadeOut ? Math.Max(_settings.LongFadeDuration, 0.01) : 0.0;
            double elapsed = (Environment.TickCount64 - startTick) / 1000.0;
            if (elapsed < Math.Max(0.0, endSec - fadeSec)) return;
            t.Stop();
            _imageEndTimer = null;
            // フェード開始位置を過ぎてから ON にした場合は、残り時間でフェードして表示時間ちょうどで消す
            double remain = Math.Clamp(endSec - elapsed, 0.01, Math.Max(fadeSec, 0.01));
            Logger.Log($"[MW] Image end position reached: key={key} end={endSec:F2}s fade={(fadeSec > 0 ? remain : 0):F2}s");
            if (fadeSec > 0) FadeOutImage((float)remain);
            else             StopImage();
        };
        _imageEndTimer = t;
        t.Start();
    }

    /// <summary>動画の音声がまだ始まっていない区間（新規再生の初回フレーム待ち・ループ間の黒画面）なら true。
    /// この間は音声が Idle のため、ALL CUT / ALL FADE の「再生中なし」判定から漏れないようにする。</summary>
    private bool IsVideoStarting() => _pendingAudioKey >= 0 || _videoLoopingKey >= 0;

    /// <summary>動画ループ再起動（300ms 黒画面後の再開）をキャンセルし、ループ中の黄色枠維持も解除する。</summary>
    private void CancelVideoLoop()
    {
        ++_movieLoopSession;
        _videoLoopingKey = -1;
    }

    /// <summary>MOV パッドが再生中・一時停止中・フェードアウト中・映像待ち・最終フレーム静止中なら true。</summary>
    private bool IsMovieSlotBusy()
    {
        if (_currentVideoIsPic) return false; // 映像面は PIC 動画（BGM と共存）
        if (_freezeLastFrameKey >= 0 || _pendingAudioKey >= 0 || IsMovieVideoFading()) return true;
        for (int k = 0; k < PlaybackController.KeyCount; k++)
        {
            if (StateAt(k) == PadPlayState.Idle) continue;
            if (PadAt(k)?.Category == AudioCategory.Movie) return true;
        }
        return false;
    }

    /// <summary>映像ウィンドウが MOV（静止画ではない）のフェードアウト中なら true。</summary>
    private bool IsMovieVideoFading() => _movieCtrl.IsFading && _imageFadingKey < 0 && !_currentVideoIsPic;

    // ------------------------------------------------------------------
    // カット・コピー・ペースト・削除（v2.3.9〜。右クリック・Ctrl+X / C / V・Del 共通）
    // カットはペーストしたときに移動する（それまで元のパッド・バンクはそのまま）。移動したらカットは終わり
    // ------------------------------------------------------------------
    private enum PasteKind { Insert, Swap, Overwrite }

    private void CopyPad(int padIndex, bool cut)
    {
        var pad = _project.Banks[_playback.ActiveBank].Pads[padIndex];
        if (string.IsNullOrEmpty(pad.FilePath)) return;
        _clipboardPad = pad.Clone();
        _clipboardSourcePad = pad;
        _clipboardPadCut = cut;
        SetInfo2(L.F(cut ? "Str_Info_PadCut" : "Str_Info_PadCopied", padIndex + 1));
    }

    private void DeletePad(int padIndex)
    {
        if (string.IsNullOrEmpty(_project.Banks[_playback.ActiveBank].Pads[padIndex].FilePath)) return;
        if (IsPadBusy(padIndex)) { SetInfo2Warning(L.S("Str_Info_PadDeleteBusy")); return; }
        EndLoopInBank(_playback.ActiveBank);
        ClearPad(padIndex);
        SetInfo2(L.F("Str_Info_PadDeleted", padIndex + 1));
    }

    /// <summary>ペーストの 挿入 / 入れ替え / 上書き（右クリックのサブメニューと Ctrl+V のメニューで共通）。</summary>
    private List<Control> PadPasteItems(int dst)
    {
        var src = FindClipboardSource();
        bool self = src == (_playback.ActiveBank, dst);
        bool moving = _clipboardPadCut && src != null;
        var list = new List<Control>();
        void Add(string key, PasteKind kind, bool enabled)
        {
            var mi = new MenuItem { Header = L.S(key), IsEnabled = enabled };
            mi.Click += (_, _) => PastePad(kind, dst);
            list.Add(mi);
        }
        Add("Str_CM_Insert",    PasteKind.Insert,    !(moving && self));
        Add("Str_CM_Swap",      PasteKind.Swap,      src != null && !self);
        Add("Str_CM_Overwrite", PasteKind.Overwrite, !(moving && self));
        return list;
    }

    private void PastePad(PasteKind kind, int dst)
    {
        if (_clipboardPad == null || _project == null) return;
        int ab = _playback.ActiveBank;
        if (kind == PasteKind.Overwrite && IsPadBusy(dst)) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return; }
        if (_clipboardPadCut && FindClipboardSource() is var (sb, sp))
        {
            if (sb == ab && sp == dst) return;
            _clipboardPad = _clipboardSourcePad!.Clone(); // カットしたあとに変えた設定も含めて移す
            bool done;
            if (sb == ab)
                done = kind switch
                {
                    PasteKind.Insert => InsertPad(sp, dst),
                    PasteKind.Swap   => SwapPads(sp, dst),
                    _                => OverwritePad(sp, dst)
                };
            else if (kind == PasteKind.Swap)
                done = PasteSwapPad(dst);
            else
            {
                // 別のバンクから: ペーストしてから元のパッドを空にする（Undo は 1 段）
                if (StateAt(PlaybackController.Key(sb, sp)) != PadPlayState.Idle) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return; }
                done = kind == PasteKind.Insert ? PasteInsertPad(dst) : PastePadSettings(dst);
                if (done) { EndLoopInBank(sb); ClearPadAt(sb, sp); }
            }
            if (done) { _clipboardPad = null; _clipboardSourcePad = null; _clipboardPadCut = false; }
            return;
        }
        _ = kind switch
        {
            PasteKind.Insert => PasteInsertPad(dst),
            PasteKind.Swap   => PasteSwapPad(dst),
            _                => PastePadSettings(dst)
        };
    }

    /// <summary>Ctrl+V のメニュー（マウスの位置。右クリックのサブメニューと同じ項目＋キャンセル）。</summary>
    private void ShowPasteMenu(List<Control> items)
    {
        var cm = new ContextMenu();
        foreach (var it in items) cm.Items.Add(it);
        cm.Items.Add(new Separator());
        cm.Items.Add(new MenuItem { Header = L.S("Str_Btn_Cancel") });
        cm.Closed += (_, _) => Dispatcher.BeginInvoke(Keyboard.ClearFocus);
        cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        cm.IsOpen = true;
    }

    /// <summary>Ctrl+X / C / V: マウスが乗っているパッドまたはバンクボタンが対象。</summary>
    private void HandleClipboardKey(Key key)
    {
        if (_isLocked || _bankLoading || _project == null) return;
        int pad  = Array.FindIndex(_padButtons,  b => b.IsMouseOver);
        int bank = Array.FindIndex(_bankButtons, b => b.IsMouseOver);
        if (pad < 0 && bank < 0) { SetInfo2(L.S("Str_Info_ClipboardNoTarget")); return; }
        if (key == Key.V)
        {
            if (pad >= 0 ? _clipboardPad == null : _bankClipboard == null) { SetInfo2(L.S("Str_Info_ClipboardEmpty")); return; }
            ShowPasteMenu(pad >= 0 ? PadPasteItems(pad) : BankPasteItems(bank));
        }
        else if (pad >= 0) CopyPad(pad, cut: key == Key.X);
        else               CopyBank(bank, cut: key == Key.X);
    }

    /// <summary>Del: マウスが乗っているパッドを削除、バンクボタンなら削除の確認。</summary>
    private void DeleteHovered()
    {
        if (_isLocked || _bankLoading || _project == null) return;
        int pad  = Array.FindIndex(_padButtons,  b => b.IsMouseOver);
        int bank = Array.FindIndex(_bankButtons, b => b.IsMouseOver);
        if (pad >= 0) DeletePad(pad);
        else if (bank >= 0) RequestBankClear(bank);
    }

    // パッドの背景色を順に切り替える（キーバッジのクリック。v2.5.1〜。v2.4.1〜v2.5.1 の O キーは v2.5.2 で廃止）
    private void CyclePadBgColor(int padIdx, int dir)
    {
        if (_isLocked || _bankLoading || _project == null) return;
        var pad = _playback.GetPadSettings(padIdx);
        if (pad == null) return;
        PushUndo();
        pad.PadBackgroundColor = BgColors.Step(BgColors.PadPalette, pad.PadBackgroundColor, dir); // 先頭（既定の色）は null
        MarkDirty();
        Logger.Log($"[MW] Pad{padIdx + 1} background color -> {pad.PadBackgroundColor ?? "default"}");
    }

    // バンクの背景色を順に切り替える（キーバッジのクリック、v2.5.1〜）
    private void CycleBankBgColor(int bankIdx, int dir)
    {
        if (_isLocked || _project == null) return;
        var bank = _project.Banks[bankIdx];
        PushUndo();
        bank.BankBackgroundColor = BgColors.Step(BgColors.BankPalette, bank.BankBackgroundColor, dir);
        UpdateBankHighlight();
        MarkDirty();
        ShowPadHint(BgColors.Describe(BgColors.BankPalette, bank.BankBackgroundColor));
        Logger.Log($"[MW] Bank{BankNames[bankIdx]} background color -> {bank.BankBackgroundColor ?? "default"}");
    }

    // ------------------------------------------------------------------
    // 表示名の変更（Ctrl+R・右クリックの「名前を変更」、v2.5.1〜）。パッド・バンクの上で直接入力する
    // ------------------------------------------------------------------
    private PadSettings? _renamePad; // 入力中のパッド（始めたときの設定を覚えておき、確定はそこへ入れる）
    private int _renameBank = -1;    // 入力中のバンク

    /// <summary>右クリックメニューが閉じて、ウィンドウにフォーカスが戻ってから実行する。
    /// すぐに入力欄を出すと、あとから戻ってくるフォーカスで入力欄が閉じてしまうため。</summary>
    private void AfterMenuClosed(Action act)
    {
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        t.Tick += (_, _) => { t.Stop(); act(); };
        t.Start();
    }

    /// <summary>Ctrl+R: マウスが乗っているパッドまたはバンクボタンの名前を変更する。</summary>
    private void RenameHovered()
    {
        if (_isLocked || _bankLoading || _project == null) return;
        int pad  = Array.FindIndex(_padButtons,  b => b.IsMouseOver);
        int bank = Array.FindIndex(_bankButtons, b => b.IsMouseOver);
        if (pad >= 0)       BeginPadRename(pad);
        else if (bank >= 0) BeginBankRename(bank);
        else SetInfo2Warning(L.S("Str_Info_ClipboardNoTarget"));
    }

    /// <summary>マウスが乗っているパッド・バンクの詳細設定を開く（Ctrl+D、v3.0.10〜）。右クリックメニューと同じく、
    /// LOCK 中・読み込み中は開かない。パッドは止まっているときだけ（再生中・表示中は右クリックメニューにも詳細設定がない）</summary>
    private void DetailHovered()
    {
        if (_isLocked || _bankLoading || _project == null) return;
        int pad  = Array.FindIndex(_padButtons,  b => b.IsMouseOver);
        int bank = Array.FindIndex(_bankButtons, b => b.IsMouseOver);
        if (pad >= 0)
        {
            int key = ViewKey(pad);
            bool idle = _playback.GetPadState(pad) == PadPlayState.Idle && _imageDisplayingKey != key && _freezeLastFrameKey != key;
            if (!idle) { SetInfo2Warning(L.S("Str_Info_DetailWhilePlaying")); return; }
            Keyboard.ClearFocus();
            OpenPadDetail(pad);
        }
        else if (bank >= 0) { Keyboard.ClearFocus(); OpenBankDetail(bank); }
        else SetInfo2Warning(L.S("Str_Info_ClipboardNoTarget"));
    }

    private void BeginPadRename(int padIdx)
    {
        if (_isLocked || _bankLoading || _project == null) return;
        var ps = _playback.GetPadSettings(padIdx);
        if (ps == null) return;
        if (string.IsNullOrEmpty(ps.FilePath)) { SetInfo2Warning(L.S("Str_Info_RenameEmptyPad")); return; }
        Keyboard.ClearFocus(); // ほかの入力中の欄を先に確定させる
        _renamePad = ps;
        _padButtons[padIdx].BeginRename(ps.CustomLabel ?? System.IO.Path.GetFileNameWithoutExtension(ps.FilePath));
    }

    private void CommitPadRename(int padIdx, string text)
    {
        var ps = _renamePad;
        _renamePad = null;
        if (ps == null) return;
        // 空、またはファイル名と同じなら表示名を外す（ファイル名で表示）
        string fileName = System.IO.Path.GetFileNameWithoutExtension(ps.FilePath ?? "");
        string? label = text.Length == 0 || text == fileName ? null : text;
        if (label == ps.CustomLabel) return;
        PushUndo();
        ps.CustomLabel = label;
        MarkDirty();
        Logger.Log($"[MW] Pad{padIdx + 1} renamed");
    }

    private void BeginBankRename(int bankIdx)
    {
        if (_isLocked || _project == null) return;
        if (_bankButtons[bankIdx].Content is not Grid g || g.Children[0] is not TextBlock label
            || g.Children[2] is not TextBox box) return;
        Keyboard.ClearFocus();
        _renameBank = bankIdx;
        box.Text = label.Text;
        label.Visibility = Visibility.Hidden;
        box.Visibility = Visibility.Visible;
        box.UpdateLayout();
        box.Focus();
        box.SelectAll();
    }

    private void EndBankRename(int bankIdx, bool commit)
    {
        if (_renameBank != bankIdx) return;
        _renameBank = -1; // 先に外す（フォーカスが外れて 2 回目が来ても何もしない）
        if (_bankButtons[bankIdx].Content is not Grid g || g.Children[0] is not TextBlock label
            || g.Children[2] is not TextBox box) return;
        box.Visibility = Visibility.Collapsed;
        label.Visibility = Visibility.Visible;
        if (box.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        if (!commit) return;
        // 空、または既定の名前（Bank A など）と同じなら名前を外す
        string text = box.Text.Trim();
        string? newLabel = text.Length == 0 || text == $"Bank {BankNames[bankIdx]}" ? null : text;
        var bank = _project.Banks[bankIdx];
        if (newLabel == bank.BankLabel) return;
        PushUndo();
        bank.BankLabel = newLabel;
        RefreshBankLabel(bankIdx);
        MarkDirty();
        Logger.Log($"[MW] Bank{BankNames[bankIdx]} renamed");
    }

    /// <summary>コピー元のパッドが今どこにあるか（全バンクを参照で探す。消えた・Undo で作り直されたなら null）。</summary>
    private (int bank, int pad)? FindClipboardSource()
    {
        if (_clipboardSourcePad == null || _project == null) return null;
        for (int b = 0; b < ProjectData.BankCount; b++)
        for (int p = 0; p < BankData.PadCount; p++)
            if (ReferenceEquals(_project.Banks[b].Pads[p], _clipboardSourcePad)
                && !string.IsNullOrEmpty(_clipboardSourcePad.FilePath)) return (b, p);
        return null;
    }

    /// <summary>
    /// ペーストの挿入（v2.3.8〜）: padIndex から右のパッドを 1 つずつ右へずらし（段を越え、16 番の次は 1 番、空きパッドで止まる）、
    /// 空いた padIndex にコピーした内容を入れる。空きパッドがなければ入れない。
    /// </summary>
    private bool PasteInsertPad(int padIndex)
    {
        if (_clipboardPad == null || _project == null) return false;
        var pads = _project.Banks[_playback.ActiveBank].Pads;
        var chain = new List<int>();
        int i = 0;
        for (; i < BankData.PadCount; i++)
        {
            int idx = (padIndex + i) % BankData.PadCount;
            chain.Add(idx);
            if (string.IsNullOrEmpty(pads[idx].FilePath)) break;
        }
        if (i == BankData.PadCount) { SetInfo2Warning(L.S("Str_Info_PasteInsertFull")); return false; }
        if (chain.Take(chain.Count - 1).Any(IsPadBusy)) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return false; }

        PushUndo();
        EndLoopInBank(_playback.ActiveBank);
        // 最後の空きパッドを padIndex まで順に入れ替えて運ぶ（ほかは 1 つずつ右へ）
        for (int k = chain.Count - 1; k > 0; k--) SwapPadsCore(chain[k - 1], chain[k]);
        var moves = new List<(int from, int to)>();
        for (int k = 0; k + 1 < chain.Count; k++) moves.Add((chain[k], chain[k + 1]));
        Logger.Log($"[MW] Paste insert at pad {padIndex + 1} (shift {string.Join(",", chain.Select(x => x + 1))})");
        PastePadSettings(padIndex, pushUndo: false);
        AnimatePadMoves(moves);
        return true;
    }

    /// <summary>
    /// ペーストの入れ替え（v2.3.8〜）: コピー元のパッドと padIndex を入れ替える（コピー元が別のバンクでもよい）。
    /// コピー元が消えている（削除・上書き・Undo）ときは選べない。
    /// </summary>
    private bool PasteSwapPad(int padIndex)
    {
        if (FindClipboardSource() is not var (sb, sp) || _project == null) return false;
        int db = _playback.ActiveBank;
        if (sb == db && sp == padIndex) return false;
        bool Busy(int b, int p) => b == db ? IsPadBusy(p) : StateAt(PlaybackController.Key(b, p)) != PadPlayState.Idle;
        if (Busy(sb, sp) || Busy(db, padIndex)) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return false; }

        PushUndo();
        EndLoopInBank(db);
        if (sb == db)
        {
            SwapPadsCore(sp, padIndex);
            AnimatePadMoves([(sp, padIndex), (padIndex, sp)]);
        }
        else
        {
            EndLoopInBank(sb);
            var bs = _project.Banks[sb]; var bd = _project.Banks[db];
            (bs.Pads[sp], bd.Pads[padIndex]) = (bd.Pads[padIndex], bs.Pads[sp]);
            (_missingPads[sb, sp], _missingPads[db, padIndex]) = (_missingPads[db, padIndex], _missingPads[sb, sp]);
            _engine.SwapSourcesAt(sb, sp, db, padIndex);
            _engine.SetPadCategory(sb, sp, bs.Pads[sp].Category);
            _engine.SetPadCategory(db, padIndex, bd.Pads[padIndex].Category);
            UiTimer_Tick(null, EventArgs.Empty);
        }
        Logger.Log($"[MW] Paste swap bank={sb} pad {sp + 1} <-> bank={db} pad {padIndex + 1}");
        SetInfo2(L.F("Str_Info_PasteSwap", $"{BankNames[sb]}-{sp + 1}", $"{BankNames[db]}-{padIndex + 1}"));
        MarkDirty();
        return true;
    }

    private bool PastePadSettings(int padIndex, bool pushUndo = true)
    {
        if (_clipboardPad == null) return false;
        if (_project == null) return false;
        if (pushUndo) PushUndo();
        _missingPads[_playback.ActiveBank, padIndex] = false;
        var dest = _project.Banks[_playback.ActiveBank].Pads[padIndex];
        dest.FilePath           = _clipboardPad.FilePath;
        dest.Category           = _clipboardPad.Category;
        dest.PadGain            = _clipboardPad.PadGain;
        dest.CustomLabel        = _clipboardPad.CustomLabel;
        dest.PadBackgroundColor = _clipboardPad.PadBackgroundColor;
        dest.StartPositionSec   = _clipboardPad.StartPositionSec;
        dest.EndPositionSec     = _clipboardPad.EndPositionSec;
        dest.RotationDeg        = _clipboardPad.RotationDeg;
        dest.AfterPlayback      = _clipboardPad.AfterPlayback;
        dest.TapBehavior        = _clipboardPad.TapBehavior;
        dest.LoopStartSec       = _clipboardPad.LoopStartSec;
        dest.FadeIn             = _clipboardPad.FadeIn;
        dest.FadeOut            = _clipboardPad.FadeOut;
        _engine.SetPadCategory(_playback.ActiveBank, padIndex, dest.Category);
        string padMsg = L.F("Str_Info_PadPasted", padIndex + 1);
        _playback.LoadBank(_playback.ActiveBank, () => SetInfo2(padMsg));
        MarkDirty();
        return true;
    }

    private void PausePadWithMovie(int key)
    {
        var state = StateAt(key);
        if (state == PadPlayState.Idle) return;
        _playback.ForcePauseResumePad(key);
        var pad = PadAt(key);
        if (IsVideoPad(pad))
        {
            var newState = StateAt(key);
            if (newState == PadPlayState.Paused)  { _movieCtrl.PauseVideo(); PauseMovieWallClock(); }
            else if (newState == PadPlayState.Playing) { _movieCtrl.ResumeVideo(); ResumeMovieWallClock(); }
        }
    }

    private void SeekPad(int padIndex, float fraction) => SeekKey(ViewKey(padIndex), fraction);

    /// <summary>全バンク通しの key で指定したパッドをシーク（波形のクリックは表示していないバンクのパッドもある、v2.5.3〜）。</summary>
    private void SeekKey(int key, float fraction)
    {
        var src = SrcAt(key);
        src.SeekToFraction(fraction);
        Logger.Log($"[Main] Seek key={key} fraction={fraction:F3} video={(IsVideoPad(PadAt(key)) && key == _currentMovieKey)} (currentMovieKey={_currentMovieKey})");
        if (IsVideoPad(PadAt(key)) && key == _currentMovieKey)
        {
            _movieCtrl.SeekVideo(fraction);
            bool wasPaused = _movieSecPaused;
            StartMovieWallClock(fraction * (double)src.FileTotalSec);
            if (wasPaused) PauseMovieWallClock(); // シーク後も一時停止状態を維持
        }
    }

    /// <summary>「最後まで再生した後」の設定（ループ・フェードアウト）を音声ソースに反映する（再生中の変更にも効く）。</summary>
    private void ApplyAfterPlaybackToSource(int padIndex, PadSettings pad)
    {
        var src = _engine.GetSource(_playback.ActiveBank, padIndex);
        src.SetLoop(pad.AfterPlayback == AfterPlaybackBehavior.Loop && pad.Category != AudioCategory.SE);
        src.SetEndFade(_playback.EndFadeSecOf(pad));
        if (IsVideoPad(pad) && ViewKey(padIndex) == _currentMovieKey)
            _movieCtrl.UpdateAfterPlayback(PlaybackController.VideoAfterOf(pad));
        // 出しているスライドショーのパッドなら、ループする・1 周で終わるを今の再生にも効かせる（v2.9.5〜）
        if (ViewKey(padIndex) == _imageDisplayingKey && PadSettings.IsSlideShowPath(pad.FilePath))
            _movieCtrl.SetSlideShowLoop(pad.AfterPlayback == AfterPlaybackBehavior.Loop);
    }

    private void CyclePadCategory(int padIndex)
    {
        var pad = _project.Banks[_playback.ActiveBank].Pads[padIndex];
        if (IsImageFile(pad.FilePath)) return; // 静止画は PIC 固定
        PushUndo();
        // 動画ファイル・空のパッド: MOV → PIC → BGM → SE → MOV（空のパッドの PIC は v2.3.15〜）。音声ファイル: MOV → BGM → SE → MOV
        bool canPic = PadSettings.IsVideoPath(pad.FilePath) || string.IsNullOrEmpty(pad.FilePath);
        var next = pad.Category switch
        {
            AudioCategory.Movie   => canPic ? AudioCategory.Picture : AudioCategory.BGM,
            AudioCategory.Picture => AudioCategory.BGM,
            AudioCategory.BGM     => AudioCategory.SE,
            _                     => AudioCategory.Movie
        };
        // カテゴリごとに「最後まで再生した後」「再生中タップ」を記憶・復元し、使えない設定は補正する
        pad.SwitchCategory(next);

        ApplyAfterPlaybackToSource(padIndex, pad);
        _engine.SetPadCategory(_playback.ActiveBank, padIndex, pad.Category);
        MarkDirty();
    }

    private void ClearPad(int padIndex, bool pushUndo = true) => ClearPadAt(_playback.ActiveBank, padIndex, pushUndo);

    private void ClearPadAt(int bankIdx, int padIndex, bool pushUndo = false)
    {
        if (_project == null) return;
        if (pushUndo) PushUndo();
        var pad = _project.Banks[bankIdx].Pads[padIndex];
        _missingPads[bankIdx, padIndex] = false;
        _engine.GetSource(bankIdx, padIndex).Unload();
        pad.FilePath           = null;
        pad.CustomLabel        = null;
        pad.PadGain            = 1.0f;
        pad.PadBackgroundColor = null;
        pad.StartPositionSec   = 0f;
        pad.EndPositionSec     = -1f;
        pad.RotationDeg        = 0;
        pad.AfterPlayback      = AfterPlaybackBehavior.Stop;
        pad.TapBehavior        = TapBehavior.Stop;
        pad.LoopStartSec       = -1f;
        pad.FadeIn             = false;
        pad.FadeOut            = true; // 初期値は ON（v3.2.8〜）
        pad.Category           = AudioCategory.BGM; // 空きパッドは全部 BGM（v2.3.5〜）
        _engine.SetPadCategory(bankIdx, padIndex, pad.Category);
        MarkDirty();
    }

    /// <summary>
    /// 出しているパッドの回転を変えたら、今の表示にも効かせる（v3.0.2〜）。
    /// 静止画はその場で向きを変え、動画は今の位置から新しい回転で出し直す
    /// </summary>
    private void ApplyRotationNow(int key, PadSettings pad)
    {
        if (string.IsNullOrEmpty(pad.FilePath)) return;
        if (key == _imageDisplayingKey) _movieCtrl.SetImageRotation(pad.FilePath, pad.RotationDeg);
        else if (IsVideoPad(pad)) _movieCtrl.SetVideoRotation(pad.FilePath, pad.RotationDeg); // 出している動画かは DISPLAY 側でファイルを見て決める
    }

    /// <summary>パッド詳細設定の値をパッドに入れる。keepFile なら（試聴）ファイルは変えない</summary>
    private static void ApplyPadDialogResult(PadSettings pad, PadDetailDialog dlg, bool keepFile)
    {
        pad.SwitchCategory(dlg.ResultCategory); // 切り替え前カテゴリの再生設定を記憶（値は直後にダイアログの選択で上書き）
        pad.CustomLabel          = dlg.ResultLabel;
        if (!keepFile) pad.FilePath = dlg.ResultFilePath;
        pad.PadGain              = dlg.ResultPadGain;
        pad.StartPositionSec     = dlg.ResultStartSec;
        pad.EndPositionSec       = dlg.ResultEndSec;
        pad.AfterPlayback        = dlg.ResultAfterPlayback;
        pad.PadBackgroundColor   = dlg.ResultPadBackgroundColor;
        pad.TapBehavior          = dlg.ResultTapBehavior;
        pad.LoopStartSec         = dlg.ResultLoopStartSec;
        pad.FadeIn               = dlg.ResultFadeIn;
        pad.FadeOut              = dlg.ResultFadeOut;
        pad.RotationDeg          = dlg.ResultRotationDeg;
        pad.NormalizeCategory();
    }

    /// <summary>パッドの設定（カテゴリ・音量・終わり方）を音声ソースに反映する（試聴で仮に入れたとき・戻したとき）</summary>
    private void ApplyPadSettingsToEngine(int padIndex, PadSettings pad)
    {
        _engine.SetPadCategory(_playback.ActiveBank, padIndex, pad.Category);
        _playback.UpdatePadGain(padIndex, pad.PadGain);
        ApplyAfterPlaybackToSource(padIndex, pad);
    }

    /// <summary>試聴を止める（鳴っている・出している・最終フレームで止めているなら止める）</summary>
    private void StopPreview(int key)
    {
        if (_freezeLastFrameKey == key)
        {
            _freezeLastFrameKey = -1;
            _movieSecPaused = false;
            _movieSecTick = -1;
            CancelVideoLoop();
            _currentMovieKey = -1;
            _pendingAudioKey = -1;
            _movieCtrl.StopVideo();
        }
        if (StateAt(key) != PadPlayState.Idle || _pendingAudioKey == key || _imageDisplayingKey == key)
            TriggerPadWithMovie(key, stopImmediate: true);
    }

    private void OpenPadDetail(int padIndex)
    {
        var pad = _playback.GetPadSettings(padIndex);
        if (pad == null) return;

        float totalSec = _playback.GetPadTotalTime(padIndex);
        bool hasAudio = !_engine.GetSource(_playback.ActiveBank, padIndex).IsSilentVideo; // 静止画をやめたとき MOV に戻すか（v3.2.25〜）
        var dlg = new PadDetailDialog(pad, totalSec, _settings.FadeInDuration, Math.Max(_settings.LongFadeDuration, 0.01f), hasAudio) { Owner = this };
        ikePon.UI.DialogPlacement.Attach(dlg, _settings, "PadDetail");
        // 試聴（v3.0.13〜）: 入力中の値をパッドに仮に入れて鳴らす。閉じたら止めて元の値に戻す（OK ならこのあと改めて入れる）
        int key = ViewKey(padIndex);
        var original = pad.Clone();
        bool previewed = false;
        dlg.PreviewRequested += fromSec =>
        {
            StopPreview(key);
            // パッドのプレビューが ON なら、試聴の映像は DISPLAY に出さない（音だけ。中身は横の小窓で見える、v3.2.19〜）
            _auditionNoVideoKey = _settings.PadHoverPreview ? key : -1;
            pad.CopyFrom(original);
            ApplyPadDialogResult(pad, dlg, keepFile: true);
            NoteAudition(pad, fromSec); // 小窓でも試聴の位置から流す（v3.2.20〜。v3.2.21〜 終了位置での挙動も再現）
            // まだ読み込んでいない位置からの試聴は、読み込みが追いつくまで音が出ない（v3.2.23〜 知らせる）
            var auSrc = _engine.GetSource(_playback.ActiveBank, padIndex);
            bool notLoaded = fromSec > auSrc.LoadedSec + 0.5f;
            ApplyPadSettingsToEngine(padIndex, pad);
            previewed = true;
            Logger.Log($"[MW] Preview pad={padIndex + 1} from {fromSec:F2}s loaded={auSrc.LoadedSec:F1}s");
            TriggerPadWithMovie(key, startAt: fromSec);
            if (notLoaded) SetInfo2Warning(L.F("Str_Info_PreviewNotLoaded", padIndex + 1));
        };
        dlg.PreviewStopRequested += () => { StopPreview(key); NoteAudition(null, -1); };
        BeginDialogPreview(dlg); // 開いている間は中身の小窓を出したままにする（v3.2.16〜。v3.2.18〜 動かせて場所を覚える）
        bool confirmed;
        try { confirmed = dlg.ShowDialog() == true; }
        finally { EndDialogPreview(); }
        Keyboard.ClearFocus(); // ダイアログを閉じた後にパッドへのフォーカス移動を防ぐ
        if (previewed)
        {
            StopPreview(key);
            _auditionNoVideoKey = -1;
            pad.CopyFrom(original);
            ApplyPadSettingsToEngine(padIndex, pad);
        }
        if (!confirmed) return;
        PushUndo();

        bool fileChanged = dlg.ResultFilePath != pad.FilePath;

        bool rotChanged = pad.RotationDeg != dlg.ResultRotationDeg;
        ApplyPadDialogResult(pad, dlg, keepFile: false);
        if (rotChanged && !fileChanged) ApplyRotationNow(ViewKey(padIndex), pad);

        _engine.SetPadCategory(_playback.ActiveBank, padIndex, pad.Category);
        ApplyAfterPlaybackToSource(padIndex, pad);

        if (fileChanged)
        {
            _missingPads[_playback.ActiveBank, padIndex] = false;
            if (!string.IsNullOrEmpty(pad.FilePath))
            {
                string? resDir = System.IO.Path.GetDirectoryName(pad.FilePath);
                if (!string.IsNullOrEmpty(resDir)) _settings.LastSelectedResourceDirectory = resDir;
            }
            _playback.LoadBank(_playback.ActiveBank, () =>
            {
                string msg = L.F("Str_Info_PadUpdated", padIndex + 1);
                var src = _engine.GetSource(_playback.ActiveBank, padIndex);
                if (src.WasTruncated)
                    SetInfo2Warning(msg + L.S("Str_Info_PadTruncated"));
                else
                    SetInfo2(msg);
            });
        }
        else
        {
            _playback.UpdatePadGain(padIndex, pad.PadGain);
            SetInfo2(L.F("Str_Info_PadUpdated", padIndex + 1));
        }

        MarkDirty();
        NoteWavePadIndex(padIndex); // 詳細設定を変えた BGM / MOV / SE を波形に出す（v2.5.3〜）
    }

    private void OpenFileForPad(int padIndex)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title  = L.F("Str_File_SelectPad", padIndex + 1),
            Filter = L.S("Str_File_FilterMedia")
        };
        if (dlg.ShowDialog() != true) return;
        AssignFileToPad(padIndex, dlg.FileName);
    }

    private void HandlePadDrop(int padIndex, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        // パッドへのフォルダ＝スライドショーのパッド（v2.9.2〜。v2.3.4〜v2.9.1 はそのパッドから連続配置。連続配置はバンクへのドロップのみに）
        if (DroppedFolder(e) is { } folder)
        {
            AssignFileToPad(padIndex, folder);
            e.Handled = true;
            return;
        }
        string? file = files.FirstOrDefault(f => AudioVideoExtensions.Contains(System.IO.Path.GetExtension(f)));
        if (file == null) return;
        AssignFileToPad(padIndex, file);
        e.Handled = true;
    }

    /// <summary>ドロップされたもののうち最初のフォルダ（なければ null）。</summary>
    private static string? DroppedFolder(DragEventArgs e)
        => e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] items
            ? items.FirstOrDefault(System.IO.Directory.Exists) : null;

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] private static extern int StrCmpLogicalW(string a, string b);

    /// <summary>
    /// フォルダの中のファイル（サブフォルダは見ない）を、バンクの空いているパッドへ startPad から順に入れる（v2.3.4〜）。
    /// 16 番の次は 1 番へ回る（パッドへのドロップはそのパッドから、バンクボタンへのドロップは 1 番から）。
    /// 並びはエクスプローラーの名前順。空きがなくなったらそこまで。renameBank ならバンク名をフォルダ名にする。
    /// </summary>
    private void FillBankFromFolder(int bankIdx, string folder, bool renameBank, int startPad)
    {
        if (_project == null) return;
        string folderName = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(folder));
        if (string.IsNullOrEmpty(folderName)) folderName = folder; // ドライブ直下（E:\ など）
        List<string> files;
        try
        {
            files = System.IO.Directory.EnumerateFiles(folder)
                .Where(f => AudioVideoExtensions.Contains(System.IO.Path.GetExtension(f))
                         && (System.IO.File.GetAttributes(f) & (System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) == 0)
                .ToList();
        }
        catch (Exception ex)
        {
            Logger.Log($"[FolderDrop] enumerate failed: {ex.Message}");
            files = [];
        }
        files.Sort((a, b) => StrCmpLogicalW(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b)));

        var bank  = _project.Banks[bankIdx];
        var empty = Enumerable.Range(0, BankData.PadCount).Select(i => (startPad + i) % BankData.PadCount)
            .Where(p => string.IsNullOrEmpty(bank.Pads[p].FilePath)).ToList();
        int count = Math.Min(files.Count, empty.Count);
        Logger.Log($"[FolderDrop] bank={bankIdx} folder={folderName} files={files.Count} empty={empty.Count} filled={count} rename={renameBank} start={startPad}");
        if (count == 0 && !renameBank)
        {
            SetInfo2Warning(L.F(files.Count == 0 ? "Str_Info_FolderNoFiles" : "Str_Info_FolderNoEmptyPad", folderName));
            return;
        }

        PushUndo();
        EndLoopInBank(bankIdx); // 「次を再生」の並びが変わる
        if (renameBank)
        {
            bank.BankLabel = folderName;
            RefreshBankLabel(bankIdx);
            UpdateBankHighlight();
        }
        var filled = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int p = empty[i];
            var pad = bank.Pads[p];
            pad.FadeOut     = true; // 空きパッドに入れるときはフェードアウトの初期値 ON（v3.2.8〜。収まらなければ読み込み後に OFF）
            pad.FilePath    = files[i];
            pad.CustomLabel = null;
            pad.RotationDeg = 0;
            if (VideoImageExtensions.Contains(System.IO.Path.GetExtension(files[i])))
                pad.Category = pad.Category == AudioCategory.Picture ? AudioCategory.Picture : AudioCategory.Movie; // PIC にしてあった空きパッドの動画は PIC のまま
            else
                pad.Category = AudioCategory.BGM; // 音声ファイルは BGM（空きパッドに前のカテゴリが残っていても）
            pad.NormalizeCategory();
            pad.FixForCategory();
            _missingPads[bankIdx, p] = false;
            filled.Add(p);
        }
        MarkDirty();
        if (count == 0)
        {
            SetInfo2Warning(L.F(files.Count == 0 ? "Str_Info_FolderNoFiles" : "Str_Info_FolderNoEmptyPad", folderName));
            return;
        }
        _settings.LastSelectedResourceDirectory = folder;

        string msg = files.Count > count
            ? L.F("Str_Info_FolderFilledPartial", folderName, count, files.Count - count)
            : L.F("Str_Info_FolderFilled", folderName, count);
        SetInfo2(L.F("Str_Info_FolderLoading", folderName, count));
        _playback.LoadBank(bankIdx, () =>
        {
            foreach (int p in filled)
            {
                var pad = bank.Pads[p];
                var src = _engine.GetSource(bankIdx, p);
                // 音声トラックのない動画は PIC（1 つずつ入れたときと同じ）
                if (src.IsSilentVideo && pad.Category == AudioCategory.Movie)
                {
                    pad.SwitchCategory(AudioCategory.Picture);
                    src.SetLoop(pad.AfterPlayback == AfterPlaybackBehavior.Loop && pad.Category != AudioCategory.SE);
                    src.SetEndFade(_playback.EndFadeSecOf(pad));
                    _engine.SetPadCategory(bankIdx, p, pad.Category);
                }
                float total = src.FileTotalSec;
                if (total > 0)
                {
                    if (pad.StartPositionSec > total) pad.StartPositionSec = 0f;
                    if (pad.EndPositionSec   > total) pad.EndPositionSec   = -1f;
                    if (pad.LoopStartSec     > total) pad.LoopStartSec     = -1f;
                }
                TurnOffFadeOutIfNotFit(pad, total);
            }
            if (files.Count > count) SetInfo2Warning(msg); else SetInfo2(msg);
        });
    }

    private void AssignFileToPad(int padIndex, string filePath)
    {
        if (_project == null) return;
        PushUndo();
        var pad = _project.Banks[_playback.ActiveBank].Pads[padIndex];
        bool wasEmpty = string.IsNullOrEmpty(pad.FilePath);
        pad.FilePath = filePath;
        pad.CustomLabel = null; // 表示名は新しいファイル名を採用（前の名前を引き継がない）
        pad.RotationDeg = 0;    // 回転は新しいファイルでは 0 から
        // 動画ファイルは MOV、静止画ファイルは PIC カテゴリに自動設定
        // 動画は MOV（PIC にしてあったパッドなら PIC のまま。v2.3.15〜）、静止画は PIC、PIC のパッドに音声を入れたら BGM
        if (VideoImageExtensions.Contains(System.IO.Path.GetExtension(filePath)))
            pad.Category = pad.Category == AudioCategory.Picture ? AudioCategory.Picture : AudioCategory.Movie;
        else if (pad.Category == AudioCategory.Picture)
            pad.Category = AudioCategory.BGM;
        pad.NormalizeCategory();
        if (PadSettings.IsSlideShowPath(filePath))
            pad.AfterPlayback = AfterPlaybackBehavior.Loop; // スライドショーは止めるまで繰り返すのが初期値（v2.9.5〜）
        pad.FixForCategory(); // 入れたファイルで使えない設定を補正（静止画のループなど）
        _missingPads[_playback.ActiveBank, padIndex] = false;
        string? resDir = System.IO.Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(resDir)) _settings.LastSelectedResourceDirectory = resDir;
        string fname = System.IO.Path.GetFileName(filePath);
        SetInfo2(L.F("Str_Info_FileLoading", padIndex + 1, fname));
        _playback.LoadBank(_playback.ActiveBank, () =>
        {
            var src = _engine.GetSource(_playback.ActiveBank, padIndex);

            // 音声トラックのない動画は PIC（音無し動画）を初期値にする（MOV に戻すことも可能）
            if (src.IsSilentVideo && pad.Category == AudioCategory.Movie)
            {
                pad.SwitchCategory(AudioCategory.Picture);
                ApplyAfterPlaybackToSource(padIndex, pad);
                _engine.SetPadCategory(_playback.ActiveBank, padIndex, pad.Category);
            }

            // 新ファイルの総時間を超えている位置値をデフォルトにリセット
            float total = src.FileTotalSec;
            if (total > 0)
            {
                if (pad.StartPositionSec > total) pad.StartPositionSec = 0f;
                if (pad.EndPositionSec   > total) pad.EndPositionSec   = -1f;
                if (pad.LoopStartSec     > total) pad.LoopStartSec     = -1f;
            }
            if (wasEmpty) TurnOffFadeOutIfNotFit(pad, total); // 空きパッドのフェードアウト ON（初期値）が短いファイルに収まらないとき

            if (src.WasTruncated)
                SetInfo2Warning(L.F("Str_Info_FileTruncated", padIndex + 1, fname));
            else
                SetInfo2(L.F("Str_Info_FileLoaded", padIndex + 1, fname));
        });
        MarkDirty();
    }

    /// <summary>「そのまま終了」でのフェードアウトがファイルに収まらない（短い SE など）ときは OFF にする（v3.2.8〜。初期値 ON のため）</summary>
    private void TurnOffFadeOutIfNotFit(PadSettings pad, float totalSec)
    {
        if (pad.FadeOut && pad.StopsAtEnd && !_playback.FadeOutFits(pad, pad.FadeIn, totalSec))
            pad.FadeOut = false;
    }

    // ------------------------------------------------------------------
    // ミキサーイベント
    // ------------------------------------------------------------------
    private void OnFaderChanged(int faderIndex, double value)
    {
        switch (faderIndex)
        {
            case 0: _playback.TalkDepth    = TalkDepthFromFader(value); break;
            case 1: _playback.MovieVolume  = (float)value;
                    _playback.BgmVolume    = (float)value; break;
            case 2: _playback.SeVolume     = (float)value; break;
            case 3: _playback.MasterVolume = (float)value; break;
        }
        MarkDirty();
    }

    private void MarkDirty()
    {
        if (!_initComplete) return;
        if (_projectDirty) return;
        _projectDirty = true;
        UpdateTitle();
    }

    // ------------------------------------------------------------------
    // Undo / Redo
    // ------------------------------------------------------------------
    private void PushUndo()
    {
        if (!_initComplete) return;
        SyncFadersToProject();
        _undoStack.Push(CurrentUndoEntry());
        if (_undoStack.Count > MaxUndoHistory)
        {
            var arr = _undoStack.ToArray();
            _undoStack.Clear();
            for (int i = MaxUndoHistory - 1; i >= 0; i--)
                _undoStack.Push(arr[i]);
        }
        _redoStack.Clear();
    }

    private UndoEntry CurrentUndoEntry()
    {
        SyncFadersToProject();
        return new UndoEntry(System.Text.Json.JsonSerializer.Serialize(_project), _projectGen, _projectFilePath);
    }

    private void ExecuteUndo()
    {
        if (AnyConfirmPending) return;
        if (_undoStack.Count == 0) { SetInfo2(L.S("Str_Info_UndoLimit")); _infoClearPending = true; return; }
        // 新規・読み込みより前（前のプロジェクト）へ戻るときは Y/N で確認する
        if (_undoStack.Peek().Gen != _projectGen)
        {
            string? prev = _undoStack.Peek().Path;
            _pendingUndoCrossConfirm = true;
            SetInfo2WarnConfirm(L.F("Str_Info_UndoCrossProject",
                prev != null ? System.IO.Path.GetFileName(prev) : L.S("Str_Info_Unsaved")));
            return;
        }
        DoUndo();
    }

    private void DoUndo()
    {
        _redoStack.Push(CurrentUndoEntry());
        ApplyUndoEntry(_undoStack.Pop(), L.S("Str_Info_Undone"));
    }

    private void ConfirmUndoCross()
    {
        if (!_pendingUndoCrossConfirm) return;
        _pendingUndoCrossConfirm = false;
        SetInfo2("");
        Logger.Log("[MW] Undo across project boundary confirmed");
        DoUndo();
    }

    private void CancelUndoCross()
    {
        _pendingUndoCrossConfirm = false;
        SetInfo2("");
    }

    private void ExecuteRedo()
    {
        if (AnyConfirmPending) return;
        if (_redoStack.Count == 0) { SetInfo2(L.S("Str_Info_RedoLimit")); _infoClearPending = true; return; }
        _undoStack.Push(CurrentUndoEntry());
        ApplyUndoEntry(_redoStack.Pop(), L.S("Str_Info_Redone"));
    }

    // 別のプロジェクトの状態に戻るときは、ファイル名（保存先）もそのプロジェクトに戻す
    private void ApplyUndoEntry(UndoEntry entry, string message)
    {
        _projectGen      = entry.Gen;
        _projectFilePath = entry.Path;
        ApplyProjectSnapshot(entry.Json, message);
    }

    private void Menu_Undo(object sender, RoutedEventArgs e) => ExecuteUndo();
    private void Menu_Redo(object sender, RoutedEventArgs e) => ExecuteRedo();

    private void ApplyProjectSnapshot(string json, string message)
    {
        var restored = System.Text.Json.JsonSerializer.Deserialize<ProjectData>(json);
        if (restored == null) return;
        int activeBankBefore = _project.ActiveBankIndex;
        _playback.ReuseLoadedSources(restored); // 並べ替えを戻すだけならファイルを読み直さない（v2.3.3〜）
        _project = restored;
        _project.ActiveBankIndex = activeBankBefore;
        _projectDirty = true;
        _missingPads = new bool[ProjectData.BankCount, BankData.PadCount];
        _playback.SetProject(_project, () =>
        {
            int bank = _playback.ActiveBank;
            for (int p = 0; p < BankData.PadCount; p++)
            {
                var pad = _project.Banks[bank].Pads[p];
                if (!string.IsNullOrEmpty(pad.FilePath))
                    _playback.UpdatePadGain(p, pad.PadGain);
            }
            SetInfo2(message);
        });
        SyncFadersFromProject();
        RefreshAllBankLabels();
        UpdateBankHighlight();
        UpdateTitle();
    }

    private void OnMemoryRecall(int faderIndex, int slot, bool quick)
    {
        var mem = _faders[faderIndex].GetMemory(slot);
        if (!mem.HasValue) return;
        PushUndo();
        double duration = quick ? 0.0 : _settings.LongFadeDuration;
        _faders[faderIndex].SmoothMoveTo(mem.Value, duration);
    }

    private void OnFaderMute(int faderIndex, bool muted)
    {
        PushUndo();
        switch (faderIndex)
        {
            case 1: _playback.MuteMovie  = muted;
                    _playback.MuteBgm    = muted; break;
            case 2: _playback.MuteSe     = muted; break;
            case 3: _playback.MuteMaster = muted; break;
        }
        MarkDirty();
    }

    // ------------------------------------------------------------------
    // MIDIワイヤリング
    // ------------------------------------------------------------------
    private void WireMidi()
    {
        _midi.PadTriggered += idx =>
        {
            var padSets1 = _playback.GetPadSettings(idx);
            var padCat1 = padSets1?.Category;
            if (IsVideoPad(padSets1) && _movieCtrl.IsBuffering)
            { SetInfo2(L.S("Str_Info_Buffering")); return; }
            TriggerPadWithMovie(ViewKey(idx));
        };
        _midi.AllCutTriggered    += ExecutePanic;
        _midi.AllFadeTriggered   += ExecuteAllFade;
        _midi.PauseTriggered     += ExecutePauseAll;
        _midi.BankTriggered    += idx => RequestBankSwitch(idx);
        _midi.MuTriggered      += idx => _faders[idx].ToggleMute();
        _midi.MemTriggered     += (idx, slot) => _faders[idx].TriggerMemory(slot);
        _midi.FaderCCReceived  += OnFaderCC;
        _midi.TalkTriggered    += () => _faders[TalkFaderIndex].ToggleTalk();
        _midi.StandbyTriggered += ToggleStandbyPic;
        _midi.FootSwitchChanged += OnFootSwitch;
        _midi.MessageMonitored  += ShowMidiMonitor;
        _midi.BankStepTriggered += delta =>
            RequestBankSwitch((_playback.ActiveBank + delta + ProjectData.BankCount) % ProjectData.BankCount);
    }

    // ------------------------------------------------------------------
    // MIDI モニター（LOCK の左に受信内容を 5 秒表示）
    // ------------------------------------------------------------------
    private System.Windows.Threading.DispatcherTimer? _midiMonitorTimer;
    private string? _padHint; // マウスが乗っている小ボタンの説明（なければ null）
    private static readonly SolidColorBrush BrushMidiText = Frozen(Color.FromRgb(0x8F, 0xB8, 0xE0)); // MIDI 受信（XAML の初期色と同じ）
    private static readonly SolidColorBrush BrushHintText = Frozen(Colors.White);                    // パッドの小ボタンの説明

    /// <summary>MIDI の表示中（受信から 5 秒）か。</summary>
    private bool IsMidiMonitorShowing => _midiMonitorTimer?.IsEnabled == true;

    /// <summary>
    /// パッドの小ボタンにマウスオーバー中はその説明を MIDI モニターの場所に白で出す（v2.3.6〜。離れたら消す）。
    /// MIDI の表示中（受信から 5 秒）は MIDI を優先し、終わったときにまだ乗っていれば説明に戻す（v2.3.10〜）。
    /// </summary>
    private void ShowPadHint(string? hint)
    {
        _padHint = hint;
        if (IsMidiMonitorShowing) return;
        RenderPadHint();
    }

    private void RenderPadHint()
    {
        MidiMonitor.Foreground = BrushHintText;
        MidiMonitor.Text = _padHint ?? "";
    }

    private void ShowMidiMonitor(string source, string? func, int faderIndex)
    {
        string text = $"MIDI {source} → {func ?? L.S("Str_Midi_Unassigned")}";
        if (faderIndex >= 0 && !_ccPickedUp[faderIndex])
            text += L.F("Str_Midi_PickupWait", (int)Math.Round(_faders[faderIndex].Value * 100.0));
        MidiMonitor.Foreground = BrushMidiText;
        MidiMonitor.Text = text;

        if (_midiMonitorTimer == null)
        {
            _midiMonitorTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _midiMonitorTimer.Tick += (_, _) => { _midiMonitorTimer!.Stop(); RenderPadHint(); }; // 乗っていれば説明に戻す
        }
        _midiMonitorTimer.Stop();   // 受信のたびに 5 秒をリセット
        _midiMonitorTimer.Start();
    }

    private void ApplyMidiSettings()
    {
        _midi.InputMode    = _settings.MidiInputMode;
        _midi.OctaveOffset = Math.Clamp(_settings.MidiOctaveOffset, -2, 2);
        // 設定変更時はホールドを全解除し、ホールド前の状態に戻す
        ReleaseAllTalkHolds();
    }

    // ------------------------------------------------------------------
    // MIDI CC フェーダー（ピックアップ方式）
    // 物理フェーダーが画面のフェーダー値に到達（またはまたいだ）するまで入力を無視し、
    // 値の急な飛びを防ぐ。画面操作・メモリ移動・プロジェクト読込でフェーダーが動いたら再度ピックアップ待ちにする。
    // ------------------------------------------------------------------
    private const int CcPickupTolerance = 2;
    private readonly bool[] _ccPickedUp = new bool[4];
    private readonly int[]  _ccLastValue = [-1, -1, -1, -1];
    private bool _applyingFaderCC;

    private void OnFaderCC(int idx, int val)
    {
        var fader = _faders[idx];
        int current = (int)Math.Round(fader.Value * 100.0);  // スライダー値 0〜127
        int last = _ccLastValue[idx];
        _ccLastValue[idx] = val;

        if (!_ccPickedUp[idx])
        {
            bool near    = Math.Abs(val - current) <= CcPickupTolerance;
            bool crossed = last >= 0 && Math.Sign(last - current) != Math.Sign(val - current);
            if (!near && !crossed) return;
            _ccPickedUp[idx] = true;
        }

        _applyingFaderCC = true;
        fader.SmoothMoveTo(val / 100.0, 0);  // VolumeChanged を発火させてエンジンへ反映
        _applyingFaderCC = false;
        MarkDirty();
    }

    private void ResetFaderPickup()
    {
        Array.Clear(_ccPickedUp);
    }

    // ------------------------------------------------------------------
    // TALK ボタン操作（M キー・フットスイッチ CC64。v2.5.1 までは L キー）
    // トークボタンモード:
    //   押すたびに切り替え … 押すたびにトグル（画面ボタン・MIDI ノートと同じ扱い。最後の操作が有効）
    //   押している間だけ ON … M キーとフットスイッチのどちらかが押されている間 ON（OR）。
    //                          両方離したら「ホールド前の状態」に戻す。ホールド中は画面ボタン・MIDI ノートを無効化
    // ------------------------------------------------------------------
    [Flags]
    private enum TalkHold { None = 0, FootSwitch = 1, Key = 2, Mouse = 4 }

    private TalkHold _talkHolds;
    private bool _talkLatched;  // ホールド前（保持）の TALK 状態

    private void OnFootSwitch(bool down)
    {
        if (down) PressTalk(TalkHold.FootSwitch);
        else ReleaseTalk(TalkHold.FootSwitch);
    }

    private void PressTalk(TalkHold source)
    {
        var talk = _faders[TalkFaderIndex];
        if (_settings.TalkButtonMode != TalkButtonMode.Momentary)
        {
            talk.ToggleTalk();
            return;
        }
        if ((_talkHolds & source) != 0) return;  // 既にホールド中（リピート等）
        _talkHolds |= source;
        talk.IsTalkLocked = true;
        talk.SetTalkOn(true);
    }

    private void ReleaseTalk(TalkHold source)
    {
        if ((_talkHolds & source) == 0) return;
        _talkHolds &= ~source;
        if (_talkHolds != TalkHold.None) return;  // もう一方がまだ押されている
        var talk = _faders[TalkFaderIndex];
        talk.IsTalkLocked = false;
        talk.SetTalkOn(_talkLatched);
    }

    private void ReleaseAllTalkHolds()
    {
        ReleaseTalk(TalkHold.Key);
        ReleaseTalk(TalkHold.FootSwitch);
        ReleaseTalk(TalkHold.Mouse);
    }

    /// <summary>TALK ボタン右クリックメニューからトークボタンモードを変更</summary>
    private void SetTalkButtonMode(bool momentary)
    {
        ReleaseAllTalkHolds();  // モード変更時はホールドを全解除し、ホールド前の状態に戻す
        _settings.TalkButtonMode = momentary ? TalkButtonMode.Momentary : TalkButtonMode.Toggle;
        _settings.Save();
        _faders[TalkFaderIndex].IsTalkMomentary = momentary;
    }

    // ------------------------------------------------------------------
    // LOCK ボタン
    // ------------------------------------------------------------------
    private void UpdateLockButton()
    {
        _lockBd ??= LockButton.Template.FindName("LockBd", LockButton) as System.Windows.Controls.Border;
        if (_lockBd == null) return;
        _lockBd.BorderBrush     = _isLocked
            ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00))
            : new SolidColorBrush(Color.FromRgb(0x7A, 0x2A, 0x2A));
        _lockBd.BorderThickness = _isLocked ? new Thickness(2.5) : new Thickness(2);
        // メニューバーの小さなボタンになったので、ロック中は背景も明るい赤にして見落とさないようにする（v2.5.2〜）
        _lockBd.Background = _isLocked ? BrushLockOnBg : BrushLockOffBg;
    }
    private static readonly SolidColorBrush BrushLockOnBg  = Frozen(Color.FromRgb(0xB0, 0x1C, 0x1C));
    private static readonly SolidColorBrush BrushLockOffBg = Frozen(Color.FromRgb(0x3A, 0x0E, 0x0E));

    private void SetLocked(bool locked)
    {
        _isLocked = locked;
        foreach (var pad in _padButtons)
            pad.CanEdit = !locked;
        UpdateLockButton();
    }

    private void UpdateBankLoading() => SetBankLoading(_playback.IsBankLoading(_playback.ActiveBank));

    private void SetBankLoading(bool loading)
    {
        if (_bankLoading == loading) return;
        _bankLoading = loading;
        double opacity = loading ? 0.45 : 1.0;
        foreach (var pad in _padButtons)
            pad.Opacity = opacity;
        if (loading)
        {
            InfoLine2.Text = L.S("Str_Info_Loading") + "...";
            InfoLine2.Foreground = BrushInfoWarnText;
            InfoLine2Border.Background = BrushInfoWarnBg;
            _infoClearPending = false;
        }
        else if (InfoLine2.Text.StartsWith(L.S("Str_Info_Loading")))
        {
            string? pendingMsg = _pendingBankSwitchMsg;
            _pendingBankSwitchMsg = null;
            SetInfo2(pendingMsg ?? "");
        }
    }

    // ------------------------------------------------------------------
    // パッド / バンク 入れ替え（D&D）
    // ------------------------------------------------------------------
    /// <summary>パッドをドロップしたときのメニュー（v2.3.1〜）。上から 挿入 / 入れ替え / 上書き / キャンセル。</summary>
    private void ShowPadDropMenu(int srcIdx, int dstIdx)
    {
        var cm = new ContextMenu();
        MenuItem Item(string key, Action? act)
        {
            var mi = new MenuItem { Header = L.S(key) };
            if (act != null) mi.Click += (_, _) => act();
            cm.Items.Add(mi);
            return mi;
        }
        Item("Str_CM_Insert",    () => InsertPad(srcIdx, dstIdx));
        Item("Str_CM_Swap",      () => SwapPads(srcIdx, dstIdx));
        Item("Str_CM_Overwrite", () => OverwritePad(srcIdx, dstIdx));
        cm.Items.Add(new Separator());
        Item("Str_Btn_Cancel",   null);
        cm.Closed += (_, _) => Dispatcher.BeginInvoke(Keyboard.ClearFocus);
        cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        cm.IsOpen = true;
    }

    /// <summary>
    /// 入れ替え・挿入・上書きで動いたパッドを、元の位置から新しい位置へ滑らせて見せる（v2.3.3〜）。
    /// 中身を先に描き直してから、新しい位置のボタンを元の位置へずらして表示し、0.3 秒で戻す。
    /// </summary>
    private void AnimatePadMoves(IEnumerable<(int from, int to)> moves) => AnimateMoves(_padButtons, moves);

    /// <summary>パッド・バンクボタン共通（バンクは v2.3.9〜）。</summary>
    private void AnimateMoves(FrameworkElement[] buttons, IEnumerable<(int from, int to)> moves)
    {
        UiTimer_Tick(null, EventArgs.Empty); // 次のタイマーを待たずにパッドの中身を描き直す
        UpdateBankHighlight();
        var dur  = TimeSpan.FromMilliseconds(300);
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        foreach (var (from, to) in moves)
        {
            if (from == to) continue;
            var btn = buttons[to];
            var off = buttons[from].TranslatePoint(new Point(0, 0), btn);
            var tt  = new TranslateTransform(off.X, off.Y);
            btn.RenderTransform = tt;
            Panel.SetZIndex(btn, 1); // ほかのパッドの上を通る
            var ax = new System.Windows.Media.Animation.DoubleAnimation(off.X, 0, dur) { EasingFunction = ease };
            var ay = new System.Windows.Media.Animation.DoubleAnimation(off.Y, 0, dur) { EasingFunction = ease };
            ay.Completed += (_, _) =>
            {
                if (btn.RenderTransform != tt) return; // 途中で次の移動が始まった
                btn.RenderTransform = Transform.Identity;
                Panel.SetZIndex(btn, 0);
            };
            tt.BeginAnimation(TranslateTransform.XProperty, ax);
            tt.BeginAnimation(TranslateTransform.YProperty, ay);
        }
    }

    /// <summary>表示中のバンクのそのパッドが鳴っている・映っているか（挿入・上書きで動かさない）。</summary>
    private bool IsPadBusy(int padIdx)
    {
        int key = ViewKey(padIdx);
        if (StateAt(key) != PadPlayState.Idle) return true;
        foreach (int k in new[] { _imageDisplayingKey, _imageFadingKey, _freezeLastFrameKey, _pendingAudioKey, _videoLoopingKey })
            if (k == key) return true;
        return false;
    }

    private bool SwapPads(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        PushUndo();
        EndLoopInBank(_playback.ActiveBank); // 「次を再生」の並びが変わる
        SwapPadsCore(srcIdx, dstIdx);
        AnimatePadMoves([(srcIdx, dstIdx), (dstIdx, srcIdx)]);
        SetInfo2(L.F("Str_Info_SwapPads", srcIdx + 1, dstIdx + 1));
        MarkDirty();
        return true;
    }

    private void SwapPadsCore(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return;
        int bankIdx = _playback.ActiveBank;
        var bank = _project.Banks[bankIdx];

        (bank.Pads[srcIdx], bank.Pads[dstIdx]) = (bank.Pads[dstIdx], bank.Pads[srcIdx]);
        (_missingPads[bankIdx, srcIdx], _missingPads[bankIdx, dstIdx]) =
            (_missingPads[bankIdx, dstIdx], _missingPads[bankIdx, srcIdx]);

        _engine.SetPadCategory(bankIdx, srcIdx, bank.Pads[srcIdx].Category);
        _engine.SetPadCategory(bankIdx, dstIdx, bank.Pads[dstIdx].Category);
        _engine.SwapSources(bankIdx, srcIdx, dstIdx);
    }

    /// <summary>
    /// 挿入（v2.3.1〜）: ドラッグしたパッドを dstIdx へ移し、dstIdx から右のパッドを 1 つずつ右へずらす。
    /// ずらしは段を越え、16 番の次は 1 番へ回る。何も入っていないパッド（移したあとの元の場所を含む）に来たらそこで止まる。
    /// </summary>
    private bool InsertPad(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        var pads = _project.Banks[_playback.ActiveBank].Pads;
        // ずらす範囲: dstIdx から右へ、空きパッドか元の場所まで
        var chain = new List<int>();
        for (int i = 0; i < BankData.PadCount; i++)
        {
            int idx = (dstIdx + i) % BankData.PadCount;
            chain.Add(idx);
            if (idx == srcIdx || string.IsNullOrEmpty(pads[idx].FilePath)) break;
        }
        if (IsPadBusy(srcIdx) || chain.Any(IsPadBusy)) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return false; }

        PushUndo();
        EndLoopInBank(_playback.ActiveBank);
        // 元の場所を作業場所にして順に入れ替える: 元 → dst、dst → dst+1、…、最後の空きパッドが元の場所へ
        foreach (int idx in chain)
            if (idx != srcIdx) SwapPadsCore(srcIdx, idx);
        // ドラッグしたパッド: 元 → dst、ずらしたパッド: 1 つ右へ（最後の空きパッドが元の場所へ飛ぶのは動かさない）
        var moves = new List<(int from, int to)> { (srcIdx, dstIdx) };
        for (int i = 0; i + 1 < chain.Count; i++) moves.Add((chain[i], chain[i + 1]));
        AnimatePadMoves(moves);
        Logger.Log($"[MW] Insert pad {srcIdx + 1} -> {dstIdx + 1} (shift {string.Join(",", chain.Select(i => i + 1))})");
        SetInfo2(L.F("Str_Info_InsertPad", srcIdx + 1, dstIdx + 1));
        MarkDirty();
        return true;
    }

    /// <summary>上書き（v2.3.1〜）: ドラッグしたパッドを dstIdx へ移す。dstIdx にあった設定は消え、元の場所は空になる。</summary>
    private bool OverwritePad(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        if (IsPadBusy(srcIdx) || IsPadBusy(dstIdx)) { SetInfo2Warning(L.S("Str_Info_PadMoveBusy")); return false; }
        PushUndo();
        EndLoopInBank(_playback.ActiveBank);
        SwapPadsCore(srcIdx, dstIdx);
        ClearPad(srcIdx, pushUndo: false);
        AnimatePadMoves([(srcIdx, dstIdx)]);
        Logger.Log($"[MW] Overwrite pad {dstIdx + 1} with pad {srcIdx + 1}");
        SetInfo2(L.F("Str_Info_OverwritePad", srcIdx + 1, dstIdx + 1));
        MarkDirty();
        return true;
    }

    private void ShowBankDropMenu(int srcIdx, int dstIdx)
    {
        var cm = new ContextMenu();
        void Item(string key, Action? act)
        {
            var mi = new MenuItem { Header = L.S(key) };
            if (act != null) mi.Click += (_, _) => act();
            cm.Items.Add(mi);
        }
        Item("Str_CM_Insert",    () => InsertBank(srcIdx, dstIdx));
        Item("Str_CM_Swap",      () => SwapBanks(srcIdx, dstIdx));
        Item("Str_CM_Overwrite", () => OverwriteBank(srcIdx, dstIdx));
        cm.Items.Add(new Separator());
        Item("Str_Btn_Cancel",   null);
        cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        cm.IsOpen = true;
    }

    private bool SwapBanks(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        if (IsAnyPadActive())
        {
            SetInfo2(L.S("Str_Info_SwapBankPlaying"));
            return false;
        }
        PushUndo();
        SwapBanksCore(srcIdx, dstIdx);
        AnimateMoves(_bankButtons, [(srcIdx, dstIdx), (dstIdx, srcIdx)]);
        MarkDirty();
        SetInfo2(L.F("Str_Info_SwapBanks", BankNames[srcIdx], BankNames[dstIdx]));
        return true;
    }

    private void SwapBanksCore(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return;
        (_project.Banks[srcIdx], _project.Banks[dstIdx]) = (_project.Banks[dstIdx], _project.Banks[srcIdx]);
        for (int p = 0; p < BankData.PadCount; p++)
        {
            (_missingPads[srcIdx, p], _missingPads[dstIdx, p]) =
                (_missingPads[dstIdx, p], _missingPads[srcIdx, p]);
            _engine.SetPadCategory(srcIdx, p, _project.Banks[srcIdx].Pads[p].Category);
            _engine.SetPadCategory(dstIdx, p, _project.Banks[dstIdx].Pads[p].Category);
        }
        _engine.SwapBankSources(srcIdx, dstIdx);
        RefreshBankLabel(srcIdx);
        RefreshBankLabel(dstIdx);
    }

    private bool IsBankEmpty(int bankIdx) => _project.Banks[bankIdx].Pads.All(p => string.IsNullOrEmpty(p.FilePath));

    /// <summary>
    /// バンクの挿入（v2.3.9〜）: src を dst へ移し、dst から右（A→B→…→H→A）のバンクを 1 つずつずらす。
    /// 空のバンク（パッドが全部空）か元の場所に来たらそこで止まる。パッドの挿入と同じ考え方。
    /// </summary>
    private bool InsertBank(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        if (IsAnyPadActive()) { SetInfo2Warning(L.S("Str_Info_BankMoveBusy")); return false; }
        var chain = new List<int>();
        for (int i = 0; i < ProjectData.BankCount; i++)
        {
            int idx = (dstIdx + i) % ProjectData.BankCount;
            chain.Add(idx);
            if (idx == srcIdx || IsBankEmpty(idx)) break;
        }
        PushUndo();
        foreach (int idx in chain)
            if (idx != srcIdx) SwapBanksCore(srcIdx, idx);
        var moves = new List<(int from, int to)> { (srcIdx, dstIdx) };
        for (int i = 0; i + 1 < chain.Count; i++) moves.Add((chain[i], chain[i + 1]));
        AnimateMoves(_bankButtons, moves);
        Logger.Log($"[MW] Insert bank {srcIdx} -> {dstIdx} (shift {string.Join(",", chain)})");
        SetInfo2(L.F("Str_Info_InsertBank", BankNames[srcIdx], BankNames[dstIdx]));
        MarkDirty();
        return true;
    }

    /// <summary>バンクの上書き（v2.3.9〜）: src を dst へ移す。dst にあった内容は消え、元の場所は空になる。</summary>
    private bool OverwriteBank(int srcIdx, int dstIdx)
    {
        if (srcIdx == dstIdx) return false;
        if (IsAnyPadActive()) { SetInfo2Warning(L.S("Str_Info_BankMoveBusy")); return false; }
        PushUndo();
        SwapBanksCore(srcIdx, dstIdx);
        ClearBankCore(srcIdx);
        AnimateMoves(_bankButtons, [(srcIdx, dstIdx)]);
        Logger.Log($"[MW] Overwrite bank {dstIdx} with bank {srcIdx}");
        SetInfo2(L.F("Str_Info_OverwriteBank", BankNames[srcIdx], BankNames[dstIdx]));
        MarkDirty();
        return true;
    }

    private void CopyBank(int bankIdx, bool cut)
    {
        _bankClipboard = _project.Banks[bankIdx].Clone();
        _bankClipboardSource = _project.Banks[bankIdx];
        _bankClipboardCut = cut;
        SetInfo2(L.F(cut ? "Str_Info_BankCut" : "Str_Info_BankCopied", BankNames[bankIdx]));
    }

    /// <summary>コピー元のバンクが今どこにあるか（参照で探す。なければ -1）。</summary>
    private int FindBankClipboardSource()
    {
        if (_bankClipboardSource == null) return -1;
        return Array.FindIndex(_project.Banks, b => ReferenceEquals(b, _bankClipboardSource));
    }

    private List<Control> BankPasteItems(int dst)
    {
        int src = FindBankClipboardSource();
        bool moving = _bankClipboardCut && src >= 0;
        var list = new List<Control>();
        void Add(string key, PasteKind kind, bool enabled)
        {
            var mi = new MenuItem { Header = L.S(key), IsEnabled = enabled };
            mi.Click += (_, _) => PasteBank(kind, dst);
            list.Add(mi);
        }
        Add("Str_CM_Insert",    PasteKind.Insert,    !(moving && src == dst));
        Add("Str_CM_Swap",      PasteKind.Swap,      src >= 0 && src != dst);
        Add("Str_CM_Overwrite", PasteKind.Overwrite, !(moving && src == dst));
        return list;
    }

    private void PasteBank(PasteKind kind, int dst)
    {
        if (_bankClipboard == null || _project == null) return;
        int src = FindBankClipboardSource();
        if (_bankClipboardCut && src >= 0)
        {
            bool done = kind switch
            {
                PasteKind.Insert => InsertBank(src, dst),
                PasteKind.Swap   => SwapBanks(src, dst),
                _                => OverwriteBank(src, dst)
            };
            if (done) { _bankClipboard = null; _bankClipboardSource = null; _bankClipboardCut = false; }
            return;
        }
        _ = kind switch
        {
            PasteKind.Insert => PasteInsertBank(dst),
            PasteKind.Swap   => src >= 0 && SwapBanks(src, dst),
            _                => PasteBankSettings(dst)
        };
    }

    /// <summary>バンクのペーストの挿入（v2.3.9〜）: dst から右のバンクを空のバンクまで 1 つずつずらし、空いた dst にペースト。</summary>
    private bool PasteInsertBank(int dstIdx)
    {
        if (_bankClipboard == null) return false;
        if (IsAnyPadActive()) { SetInfo2Warning(L.S("Str_Info_BankMoveBusy")); return false; }
        var chain = new List<int>();
        int i = 0;
        for (; i < ProjectData.BankCount; i++)
        {
            int idx = (dstIdx + i) % ProjectData.BankCount;
            chain.Add(idx);
            if (IsBankEmpty(idx)) break;
        }
        if (i == ProjectData.BankCount) { SetInfo2Warning(L.S("Str_Info_PasteInsertBankFull")); return false; }
        PushUndo();
        for (int k = chain.Count - 1; k > 0; k--) SwapBanksCore(chain[k - 1], chain[k]);
        PasteBankSettings(dstIdx, pushUndo: false);
        var moves = new List<(int from, int to)>();
        for (int k = 0; k + 1 < chain.Count; k++) moves.Add((chain[k], chain[k + 1]));
        AnimateMoves(_bankButtons, moves);
        Logger.Log($"[MW] Paste insert bank at {dstIdx} (shift {string.Join(",", chain)})");
        return true;
    }

    // PAUSE中カットアウト後にPAUSE可能パッドが残っていなければPAUSE解除
    private void CheckReleasePauseAll()
    {
        if (!_isPauseAllActive) return;
        for (int k = 0; k < PlaybackController.KeyCount; k++)
        {
            if (StateAt(k) == PadPlayState.Idle) continue;
            var cat = PadAt(k)?.Category;
            if (cat is AudioCategory.Movie or AudioCategory.BGM or AudioCategory.Picture) return;
        }
        _isPauseAllActive = false;
        UpdateActionButtons();
    }

    // ------------------------------------------------------------------
    // FULL / DISPLAY ボタン
    // ------------------------------------------------------------------
    private void LockButton_Click(object sender, RoutedEventArgs e) => SetLocked(!_isLocked);

    private bool _fullButtonBusy;

    private async void FullButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isLocked || _fullButtonBusy) return;
        _fullButtonBusy = true;
        try
        {
            _fullBd   ??= FullButton.Template.FindName("FullBd",   FullButton) as System.Windows.Controls.Border;
            _fullText ??= FullButton.Template.FindName("FullText", FullButton) as System.Windows.Controls.TextBlock;
            if (_fullBd != null) { _fullBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)); _fullBd.BorderThickness = new Thickness(2.5); }
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            _movieCtrl.ToggleFullScreen();
            UpdateFullButton(_movieCtrl.IsFullScreen);

            // 画面遷移が完了するまでグレーアウト（ON時は黄色枠維持・OFF時はすぐ暗く）
            FullButton.IsEnabled = false;
            if (_fullBd   != null) { _fullBd.Background = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)); _fullBd.BorderBrush = _movieCtrl.IsFullScreen ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)) : new SolidColorBrush(Color.FromRgb(0x2A, 0x7A, 0x2A)); }
            if (_fullText != null) _fullText.Foreground  = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
            await Task.Delay(1000);
        }
        finally
        {
            _fullButtonBusy = false;
            FullButton.IsEnabled = true;
            UpdateFullButton(_movieCtrl.IsFullScreen);
        }
    }

    private bool _dispButtonBusy;

    private async void DispButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isLocked || _dispButtonBusy) return;
        _dispButtonBusy = true;
        try
        {
            _dispBd   ??= DispButton.Template.FindName("DispBd",   DispButton) as System.Windows.Controls.Border;
            _dispText ??= DispButton.Template.FindName("DispText", DispButton) as System.Windows.Controls.TextBlock;
            if (_dispBd != null) { _dispBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)); _dispBd.BorderThickness = new Thickness(2.5); }
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            bool wasActive = _movieCtrl.DisplayActive;
            _movieCtrl.ToggleDisplay();
            if (_movieCtrl.DisplayActive && !wasActive)
                ResumeMovieIfPlaying();

            // VLC が安定するまでグレーアウト（ON時は黄色枠維持・OFF時はすぐ暗く）
            DispButton.IsEnabled = false;
            if (_dispBd   != null) { _dispBd.Background = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)); _dispBd.BorderBrush = _movieCtrl.DisplayActive ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)) : new SolidColorBrush(Color.FromRgb(0x2A, 0x7A, 0x2A)); }
            if (_dispText != null) _dispText.Foreground  = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
            await Task.Delay(1000);
        }
        finally
        {
            _dispButtonBusy = false;
            DispButton.IsEnabled = true;
            UpdateDispButton(_movieCtrl.DisplayActive);
        }
    }

    // DISP を開き直した際に静止画 or 動画を再開する
    private void ResumeMovieIfPlaying()
    {
        // 静止画パッドが待機中なら再表示
        if (_imageDisplayingKey >= 0)
        {
            var imgPad = PadAt(_imageDisplayingKey);
            if (imgPad != null && !string.IsNullOrEmpty(imgPad.FilePath) && IsImageFile(imgPad.FilePath))
            {
                _movieCtrl.PlayVideo(imgPad.FilePath, imgPad.StartPositionSec, imgPad.EndPositionSec, PlaybackController.VideoAfterOf(imgPad), rotationDeg: imgPad.RotationDeg);
                return;
            }
        }

        // Bug C: FreezeLastFrame フリーズ中は最終フレームを再表示して静止
        if (_freezeLastFrameKey >= 0)
        {
            var frozenPad = PadAt(_freezeLastFrameKey);
            if (IsVideoPad(frozenPad) && !string.IsNullOrEmpty(frozenPad!.FilePath))
            {
                double frozenSec = _freezeLastFrameDisplayedSec > 0 ? (double)_freezeLastFrameDisplayedSec : 0;
                double endSec    = frozenPad.EndPositionSec;
                // frozenSec が endSec（終端）と同一か超えている場合、VLC が即終了して黒画面になる。
                // 2 秒前から再生して確実にフレームをデコードさせる。
                if (endSec > 0 && frozenSec >= endSec - 0.5)
                    frozenSec = Math.Max(0, endSec - 2.0);
                // 開始位置＝終了位置の動画（静止画）は、止める位置のフレームをそのまま出す（v3.0.12〜。
                // それまでは 2 秒前から再生していたため、DISPLAY を出し直すと静止画の前の 2 秒が流れていた）
                if (frozenPad.IsStillFrame) frozenSec = frozenPad.StartPositionSec;
                Logger.Log($"[Main] ResumeMovieIfPlaying: frozen pad={_freezeLastFrameKey} frozenSec={frozenSec:F1} endSec={endSec:F1} rawDisplayed={_freezeLastFrameDisplayedSec}");
                ++_movieLoopSession;
                _currentVideoIsPic = frozenPad.Category == AudioCategory.Picture;
                _movieCtrl.PlayVideo(frozenPad.FilePath, frozenSec, endSec, AfterPlaybackBehavior.FreezeLastFrame, rotationDeg: frozenPad.RotationDeg);
            }
            return;
        }

        // 音声付き Movie パッドが再生中なら映像を再開（壁掛け時計・パッドIndexも復元）
        for (int i = 0; i < PlaybackController.KeyCount; i++)
        {
            var state = StateAt(i);
            if (state == PadPlayState.Idle || state == PadPlayState.FadingOut) continue; // フェード中は映像を再起動しない
            var pad = PadAt(i);
            if (!IsVideoPad(pad)) continue;
            if (string.IsNullOrEmpty(pad!.FilePath)) continue;
            if (i == _auditionNoVideoKey) continue; // 試聴で映像を出さないパッド（v3.2.19〜）
            float pos       = SrcAt(i).PlaybackPosition;
            float totalSec  = SrcAt(i).FileTotalSec;
            double startSec = pos * totalSec;
            ++_movieLoopSession;
            _currentMovieKey = i;
            _currentVideoIsPic = pad.Category == AudioCategory.Picture;
            StartMovieWallClock(startSec);
            if (state == PadPlayState.Paused)
            {
                // Bug D: 一時停止中は映像を再開してすぐ一時停止状態を復元
                _movieSecPaused = true;
                _pendingPauseAfterVideoShown = true;
            }
            _movieCtrl.PlayVideo(pad.FilePath, startSec, pad.EndPositionSec, PlaybackController.VideoAfterOf(pad), rotationDeg: pad.RotationDeg);
            break;
        }
    }

    // ─── STANDBY PIC（スタンバイ画像の ON/OFF、v2.9.3〜） ───────────────────────
    private System.Windows.Controls.Border? _standbyBd;

    private void StandbyButton_Click(object sender, RoutedEventArgs e) => ToggleStandbyPic();

    /// <summary>
    /// 右クリックで、全体設定にかかわらずカット／フェードを選んで切り替える（v3.0.1〜）。
    /// ON のときは カットアウト / フェードアウト、OFF のときは カットイン / フェードイン。LOCK 中も使える
    /// </summary>
    private void StandbyButton_RightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!HasStandbyImage) return;
        bool on = _movieCtrl.StandbyEnabled;
        var cm = new ContextMenu { PlacementTarget = StandbyButton };
        var cut  = new MenuItem { Header = L.S(on ? "Str_CM_CutOut"  : "Str_CM_CutIn") };
        var fade = new MenuItem { Header = L.S(on ? "Str_CM_FadeOut" : "Str_CM_FadeIn") };
        cut.Click  += (_, _) => SetStandbyPic(!on, fade: false);
        fade.Click += (_, _) => SetStandbyPic(!on, fade: true);
        cm.Items.Add(cut);
        cm.Items.Add(fade);
        ikePon.UI.MenuCancel.Add(cm);
        cm.IsOpen = true;
    }

    /// <summary>スタンバイ画像が設定されているか。未設定なら STANDBY PIC はグレーアウトして押せない（ON/OFF は覚えておく、v3.2.1〜）</summary>
    private bool HasStandbyImage => !string.IsNullOrWhiteSpace(_settings.MovieStandbyImagePath);

    private void SetStandbyPic(bool on, bool fade)
    {
        if (!HasStandbyImage) return;
        _movieCtrl.SetStandby(on, fade);
        Logger.Log($"[Main] STANDBY PIC -> {(on ? "ON" : "OFF")} ({(fade ? "fade" : "cut")})");
    }

    /// <summary>STANDBY PIC の ON/OFF（ボタン・[0] キー・MIDI）。OFF でスタンバイ画像を消して真っ黒に</summary>
    private void ToggleStandbyPic()
    {
        if (!HasStandbyImage) return;
        _movieCtrl.ToggleStandby();
        Logger.Log($"[Main] STANDBY PIC -> {(_movieCtrl.StandbyEnabled ? "ON" : "OFF")}");
    }

    // 色は TALK と同じ: 紺地、ON は黄枠（太）、OFF は青枠。OFF のあいだは右に「スタンバイ画像消去中」
    // スタンバイ画像が未設定のときはグレーアウト（青枠・消去中は出さない）。ON/OFF はそのまま覚えておき、設定したら戻す（v3.2.1〜）
    private void UpdateStandbyButton(bool isOn)
    {
        bool enabled = HasStandbyImage;
        StandbyButton.IsEnabled = enabled;
        bool showOn = isOn && enabled;
        _standbyBd ??= StandbyButton.Template.FindName("StandbyBd", StandbyButton) as System.Windows.Controls.Border;
        if (_standbyBd != null)
        {
            _standbyBd.BorderBrush     = showOn ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)) : new SolidColorBrush(Color.FromRgb(0x2A, 0x4A, 0x7A));
            _standbyBd.BorderThickness = new Thickness(showOn ? 2.5 : 2);
        }
        StandbyOffBadge.Visibility = enabled && !isOn ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateFullButton(bool isOn)
    {
        _fullBd   ??= FullButton.Template.FindName("FullBd",   FullButton) as System.Windows.Controls.Border;
        _fullText ??= FullButton.Template.FindName("FullText", FullButton) as System.Windows.Controls.TextBlock;
        if (_fullBd == null || _fullText == null) return;

        if (isOn)
        {
            _fullBd.Background      = new SolidColorBrush(Color.FromRgb(0x1A, 0x5C, 0x1A));
            _fullBd.BorderBrush     = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00));
            _fullBd.BorderThickness = new Thickness(2.5);
            _fullText.Foreground    = new SolidColorBrush(Colors.White);
        }
        else
        {
            _fullBd.Background      = new SolidColorBrush(Color.FromRgb(0x0E, 0x3A, 0x0E));
            _fullBd.BorderBrush     = new SolidColorBrush(Color.FromRgb(0x2A, 0x7A, 0x2A));
            _fullBd.BorderThickness = new Thickness(2);
            _fullText.Foreground    = new SolidColorBrush(Colors.White);
        }
    }

    private void UpdateDispButton(bool isOn)
    {
        _dispBd   ??= DispButton.Template.FindName("DispBd",   DispButton) as System.Windows.Controls.Border;
        _dispText ??= DispButton.Template.FindName("DispText", DispButton) as System.Windows.Controls.TextBlock;
        if (_dispBd == null || _dispText == null) return;

        if (isOn)
        {
            _dispBd.Background      = new SolidColorBrush(Color.FromRgb(0x1A, 0x5C, 0x1A));
            _dispBd.BorderBrush     = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00));
            _dispBd.BorderThickness = new Thickness(2.5);
            _dispText.Foreground    = new SolidColorBrush(Colors.White);
        }
        else
        {
            _dispBd.Background      = new SolidColorBrush(Color.FromRgb(0x0E, 0x3A, 0x0E));
            _dispBd.BorderBrush     = new SolidColorBrush(Color.FromRgb(0x2A, 0x7A, 0x2A));
            _dispBd.BorderThickness = new Thickness(2);
            _dispText.Foreground    = new SolidColorBrush(Colors.White);
        }
    }

    // ------------------------------------------------------------------
    // FADE/CUTモードボタン
    // ------------------------------------------------------------------
    // ALL FADEボタン
    private void FadeCutButton_Click(object sender, RoutedEventArgs e) => ExecuteAllFade();

    private void ExecuteAllFade()
    {
        if (!_playback.HasAnyPlaying() && _imageDisplayingKey < 0 && _freezeLastFrameKey < 0 && !IsVideoStarting()) return;
        EndBankLoop();

        _fadeCutBd ??= FadeCutButton.Template.FindName("FadeCutBd", FadeCutButton) as System.Windows.Controls.Border;
        if (_fadeCutBd != null)
        {
            _fadeCutBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00));
            _fadeAnimTimer?.Stop();
            _fadeAnimStartTick = Environment.TickCount64;
            double duration = Math.Max(_settings.LongFadeDuration, 0.1);
            _fadeAnimTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _fadeAnimTimer.Tick += (_, _) =>
            {
                double t = Math.Clamp((Environment.TickCount64 - _fadeAnimStartTick) / 1000.0 / duration, 0.0, 1.0);
                byte r = (byte)(0xFF + (0x44 - 0xFF) * t);
                byte g = (byte)(0xD7 + (0x88 - 0xD7) * t);
                byte b = (byte)(0x00 + (0xFF - 0x00) * t);
                _fadeCutBd!.BorderBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
                if (t >= 1.0) { _fadeAnimTimer!.Stop(); _fadeAnimTimer = null; }
            };
            _fadeAnimTimer.Start();
        }

        bool allFadeWasPaused = _isPauseAllActive;
        _isPauseAllActive = false;
        if (_imageDisplayingKey >= 0)
        {
            _imageFadingKey = _imageDisplayingKey;
            _imageFadeStartTick  = Environment.TickCount64;
            _imageFadeDuration   = _settings.LongFadeDuration;
        }
        _imageDisplayingKey = -1;
        CancelVideoLoop(); // ALL FADE中にループ再起動が始まらないようキャンセル
        _pendingAudioKey = -1; // 映像の初回フレーム待ちの音声開始もキャンセル
        _playback.PanicFadeAll();
        if (allFadeWasPaused)
        {
            _playback.StopPausedPads(); // PAUSE中パッドはカットアウト扱い
            _pauseBd ??= PauseAllButton.Template.FindName("PauseBd", PauseAllButton) as System.Windows.Controls.Border;
            if (_pauseBd != null) _pauseBd.BorderBrush = BrushPauseGreen;
        }
        _freezeLastFrameKey = -1; // FreezeLastFrame フリーズ状態を解除（映像フェード対象）
        _currentMovieKey = -1;    // フェード開始時にクリア: FreezeLastFrame が再起動しないよう防止
        _movieSecPaused = false;       // 一時停止状態を強制解除（ALL FADE後に続行しないよう）
        _movieSecTick = -1;
        _movieCtrl.PanicFade(_settings.LongFadeDuration);
    }

    // ------------------------------------------------------------------
    // ALL CUTボタン（即停止）
    // ------------------------------------------------------------------
    private void PanicButton_Click(object sender, RoutedEventArgs e) => ExecutePanic();

    private void ExecutePanic()
    {
        if (!_playback.HasAnyPlaying() && _imageDisplayingKey < 0 && _freezeLastFrameKey < 0 && !_movieCtrl.IsFading
            && !IsVideoStarting()) return;
        EndBankLoop();

        _panicBd ??= PanicButton.Template.FindName("Bd", PanicButton) as System.Windows.Controls.Border;
        if (_panicBd != null)
        {
            _panicBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00));
            _panicFlashTimer?.Stop();
            _panicFlashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _panicFlashTimer.Tick += (_, _) =>
            {
                _panicFlashTimer!.Stop();
                _panicFlashTimer = null;
                if (_panicBd != null) _panicBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x44, 0x44));
            };
            _panicFlashTimer.Start();
        }

        // ALL FADE 中の場合、フェードアニメを即終了（完了状態の色に移行）
        if (_fadeAnimTimer != null)
        {
            _fadeAnimTimer.Stop();
            _fadeAnimTimer = null;
            _fadeCutBd ??= FadeCutButton.Template.FindName("FadeCutBd", FadeCutButton) as System.Windows.Controls.Border;
            if (_fadeCutBd != null)
                _fadeCutBd.BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x88, 0xFF));
        }

        bool wasPaused = _isPauseAllActive;
        _isPauseAllActive = false;
        _imageDisplayingKey = -1;
        _imageFadingKey = -1;
        _freezeLastFrameKey = -1; // FreezeLastFrame フリーズ状態を解除
        CancelVideoLoop(); _currentMovieKey = -1; _pendingAudioKey = -1; // ループ再起動・映像待ちの音声開始をキャンセル
        _movieSecPaused = false;       // 一時停止状態を強制解除（ALL CUT後に続行しないよう）
        _movieSecTick = -1;
        _playback.PanicStopAll();
        _playback.FlushOutput();
        if (wasPaused)
        {
            _pauseBd ??= PauseAllButton.Template.FindName("PauseBd", PauseAllButton) as System.Windows.Controls.Border;
            if (_pauseBd != null) _pauseBd.BorderBrush = BrushPauseGreen;
            _movieCtrl.ResumeVideo(); // PAUSE状態のVLCを正常に停止させる
        }
        _movieCtrl.StopVideo(); // DISPウィンドウは閉じず映像のみ停止
    }

    // ------------------------------------------------------------------
    // PAUSEボタン（MOV/BGM 一時停止・再開）
    // ------------------------------------------------------------------
    private void PauseAllButton_Click(object sender, RoutedEventArgs e) => ExecutePauseAll();

    private void ExecutePauseAll()
    {
        // 一時停止対象がなく、かつ再開すべき状態でもない場合は無反応
        if (!_playback.HasMovieBgmPlaying() && !_isPauseAllActive) return;

        if (_isPauseAllActive)
        {
            _isPauseAllActive = false;
            _playback.ResumeAllPaused();
            _movieCtrl.ResumeVideo();
            ResumeMovieWallClock();
        }
        else
        {
            _isPauseAllActive = true;
            _playback.PauseAllMovieBgm();
            _movieCtrl.PauseVideo();
            PauseMovieWallClock();
        }
        UpdateActionButtons(); // 押した直後にボタン状態を即座に反映
    }

    // ------------------------------------------------------------------
    // バンク切り替えリクエスト
    // ------------------------------------------------------------------
    private void RequestBankSwitch(int bankIndex)
    {
        if (bankIndex == _playback.ActiveBank) return;
        // パッドの名前の入力中なら確定してから切り替える（入力欄が別のバンクのパッドに残らないように、v2.5.1〜）
        if (_renamePad != null) Keyboard.ClearFocus();
        // v2.1.3〜 再生中でも切り替えられる。再生中のパッド・映像・ループプレイはそのまま続く
        _playback.SwitchBank(bankIndex);
        UpdateBankLoading();
        UpdateBankHighlight();
        MarkDirty(); // 開いているバンクも .ikp に保存するので、切り替えただけでも変更あり（v3.2.10〜）
        string msg = L.F("Str_Info_BankSwitched", BankNames[bankIndex]);
        if (_bankLoading) _pendingBankSwitchMsg = msg; // 読み込み中なら読み終えてから表示
        else              SetInfo2(msg);               // 裏で読み込み済み
    }

    private bool IsAnyPadActive() =>
        _freezeLastFrameKey >= 0 || _imageDisplayingKey >= 0 ||
        Enumerable.Range(0, PlaybackController.KeyCount).Any(k => StateAt(k) != PadPlayState.Idle);

    // ------------------------------------------------------------------
    // バンクハイライト更新
    // ------------------------------------------------------------------
    // 表示していないバンクで鳴っているときのバンクボタンの枠（v2.1.4〜 黄色の点滅、v2.3.1〜 薄い黄色で点灯）。
    // 選択中のバンク（黄色の太枠）と見分けやすくする
    private static readonly SolidColorBrush BrushBankBorderSounding = Frozen(Color.FromRgb(0x9A, 0x88, 0x30));
    private readonly bool[] _bankBlinking = new bool[ProjectData.BankCount];

    /// <summary>そのバンクのパッドが鳴っている・映っているか（再生中・一時停止中・フェードアウト中・静止画表示中・最終フレーム静止中など）。</summary>
    private bool IsBankSounding(int bank)
    {
        if (_playback.IsBankActive(bank)) return true;
        foreach (int key in new[] { _imageDisplayingKey, _imageFadingKey, _freezeLastFrameKey, _pendingAudioKey, _videoLoopingKey })
            if (key >= 0 && PlaybackController.BankOfKey(key) == bank) return true;
        return false;
    }

    private void UpdateBankBlink()
    {
        int active = _playback.ActiveBank;
        for (int i = 0; i < ProjectData.BankCount; i++)
        {
            bool blink = i != active && IsBankSounding(i);
            if (blink)
            {
                var brush = BrushBankBorderSounding;
                if (_bankButtons[i].BorderBrush != brush) _bankButtons[i].BorderBrush = brush;
                if (!_bankBlinking[i]) { _bankBlinking[i] = true; _bankButtons[i].BorderThickness = new Thickness(2); }
            }
            else if (_bankBlinking[i])
            {
                _bankBlinking[i] = false;
                UpdateBankHighlight(); // 点滅をやめて通常の枠に戻す
            }
        }
    }

    private void UpdateBankHighlight()
    {
        int active = _playback.ActiveBank;
        for (int i = 0; i < ProjectData.BankCount; i++)
        {
            bool sel = i == active;
            var bgColor = _project.Banks[i].BankBackgroundColor;
            _bankButtons[i].Background = string.IsNullOrEmpty(bgColor)
                ? BrushBankNormal
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgColor));
            // 選択中は黄色の太枠
            _bankBlinking[i] = false; // 表示していないバンクで鳴っていれば、次の UpdateBankBlink で点滅に戻る
            _bankButtons[i].BorderBrush      = sel ? BrushBankBorderS : BrushBankBorderN;
            _bankButtons[i].BorderThickness  = sel ? new Thickness(2.5) : new Thickness(1.5);

            // ボタン内 TextBlock の色更新（常に白。キーバッジは v2.5.1〜 スタイルのまま）
            if (_bankButtons[i].Content is Grid g)
            {
                if (g.Children[0] is TextBlock tb)
                    tb.Foreground = new SolidColorBrush(Colors.White);
            }
        }
    }

    // ------------------------------------------------------------------
    // インフォメーションエリア
    // ------------------------------------------------------------------
    // 確認（Y / N キーで答える）が待っているか。YES / NO ボタンは廃止（v2.4.1〜）
    // ------------------------------------------------------------------
    // インフォメーションの Y・N ボタン（v2.5.6〜。確認があるときだけ押せる。Y キー・N キーと同じ）
    // ------------------------------------------------------------------
    private void WireConfirmButtons()
    {
        ConfirmYesButton.Click += (_, _) => AnswerConfirm(true);
        ConfirmNoButton.Click  += (_, _) => AnswerConfirm(false);
        // 押せないときのボタンはマウスを受けないので、並びの StackPanel で位置から判断する
        ConfirmButtons.MouseMove  += (_, e) =>
        {
            if (!AnyConfirmPending) { ShowPadHint(L.S("Str_Hint_ConfirmIdle")); return; }
            bool yes = e.GetPosition(ConfirmButtons).X < ConfirmNoButton.TranslatePoint(new Point(0, 0), ConfirmButtons).X;
            ShowPadHint(L.S(yes ? "Str_Hint_ConfirmYes" : "Str_Hint_ConfirmNo"));
        };
        ConfirmButtons.MouseLeave += (_, _) => ShowPadHint(null);
    }

    private void UpdateConfirmButtons()
    {
        if (Environment.TickCount64 < _confirmFlashUntil) return; // 押した直後の黄色い枠を見せている間は待つ
        bool on = AnyConfirmPending;
        if (ConfirmYesButton.IsEnabled == on && !_confirmFlashed) return;
        _confirmFlashed = false;
        ConfirmYesButton.Tag = ConfirmNoButton.Tag = null;
        ConfirmYesButton.IsEnabled = ConfirmNoButton.IsEnabled = on;
        // 押せるときは Y = ALL CUT の赤・N = ALL FADE の青（v2.5.8〜）。押せないときはキー表示と同じグレー
        ConfirmYesButton.Background  = on ? BrushConfirmYesBg : BrushConfirmIdleBg;
        ConfirmYesButton.BorderBrush = on ? BrushConfirmYesBd : BrushConfirmIdleBd;
        ConfirmNoButton.Background   = on ? BrushConfirmNoBg  : BrushConfirmIdleBg;
        ConfirmNoButton.BorderBrush  = on ? BrushConfirmNoBd  : BrushConfirmIdleBd;
    }

    private static readonly SolidColorBrush BrushConfirmYesBg  = Frozen(Color.FromRgb(0xBB, 0x11, 0x11)); // ALL CUT と同じ
    private static readonly SolidColorBrush BrushConfirmYesBd  = Frozen(Color.FromRgb(0xFF, 0x44, 0x44));
    private static readonly SolidColorBrush BrushConfirmNoBg   = Frozen(Color.FromRgb(0x11, 0x33, 0xBB)); // ALL FADE と同じ
    private static readonly SolidColorBrush BrushConfirmNoBd   = Frozen(Color.FromRgb(0x44, 0x88, 0xFF));
    private static readonly SolidColorBrush BrushConfirmIdleBg = Frozen(Color.FromRgb(0x44, 0x44, 0x44)); // キー表示と同じ
    private static readonly SolidColorBrush BrushConfirmIdleBd = Frozen(Color.FromRgb(0x6A, 0x6A, 0x6A));

    /// <summary>
    /// Y/N 確認に答える（Y キー・N キー・インフォメーションの Y・N ボタン。v2.5.6〜）。確認中でなければ false。
    /// </summary>
    private bool AnswerConfirm(bool yes)
    {
        if (!AnswerConfirmCore(yes)) return false;
        FlashConfirmButton(yes);
        return true;
    }

    private long _confirmFlashUntil;
    private bool _confirmFlashed;

    /// <summary>答えた方の Y・N の枠を一瞬黄色く光らせる（v2.5.8〜。キーで答えたときも）。消すのは UpdateConfirmButtons。</summary>
    private void FlashConfirmButton(bool yes)
    {
        var btn = yes ? ConfirmYesButton : ConfirmNoButton;
        btn.Tag = "flash"; // テンプレートのトリガーで枠を黄色に
        _confirmFlashUntil = Environment.TickCount64 + 250;
        _confirmFlashed = true;
    }

    private bool AnswerConfirmCore(bool yes)
    {
        // メモリ上書き確認中
        if (_pendingMemOverwrite.HasValue)
        {
            if (yes) ConfirmMemOverwrite();
            else     CancelMemOverwrite();
            return true;
        }

        // ikpファイル読み込み確認中
        if (_pendingIkpPath != null)
        {
            if (yes) ConfirmIkpLoad();
            else     CancelIkpLoad();
            return true;
        }

        // ファイルメニュー「開く」確認中
        if (_pendingOpenConfirm)
        {
            if (yes) ConfirmOpenLoad();
            else     CancelOpenLoad();
            return true;
        }

        // 新規プロジェクト確認中
        if (_pendingNewConfirm)
        {
            if (yes) ConfirmNew();
            else     CancelNew();
            return true;
        }

        // バンク削除確認中
        if (_pendingBankClearIndex >= 0)
        {
            if (yes) ExecuteBankClear();
            else     { _pendingBankClearIndex = -1; SetInfo2(""); }
            return true;
        }

        // 設定変更後の再起動確認中
        if (_pendingRestartConfirm)
        {
            if (yes) ConfirmRestart();
            else     CancelRestart();
            return true;
        }

        // 前のプロジェクトへの Undo の確認中
        if (_pendingUndoCrossConfirm)
        {
            if (yes) ConfirmUndoCross();
            else     CancelUndoCross();
            return true;
        }

        // 未保存の終了確認中
        if (_pendingCloseConfirm)
        {
            if (yes) ConfirmClose();
            else     CancelClose();
            return true;
        }

        return false;
    }

    private bool AnyConfirmPending =>
        _pendingMemOverwrite.HasValue || _pendingIkpPath != null || _pendingOpenConfirm || _pendingNewConfirm ||
        _pendingBankClearIndex >= 0 || _pendingRestartConfirm || _pendingCloseConfirm || _pendingUndoCrossConfirm;

    private void ConfirmMemOverwrite()
    {
        if (!_pendingMemOverwrite.HasValue) return;
        PushUndo();
        var (fader, slot, gain) = _pendingMemOverwrite.Value;
        _pendingMemOverwrite = null;
        fader.StoreMemory(slot, gain);
        SetInfo2("");
    }

    private void CancelMemOverwrite()
    {
        _pendingMemOverwrite = null;
        SetInfo2("");
    }

    // ikpファイル D&D 読み込み
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] files &&
            files.Length > 0 &&
            System.IO.Path.GetExtension(files[0]).Equals(".ikp", StringComparison.OrdinalIgnoreCase))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        string? ikp = null;
        foreach (var f in files)
        {
            if (System.IO.Path.GetExtension(f).Equals(".ikp", StringComparison.OrdinalIgnoreCase))
            { ikp = f; break; }
        }
        if (ikp == null) return;

        // 既存の確認が進行中なら ikp D&D を無視
        if (_pendingMemOverwrite.HasValue || _pendingBankClearIndex >= 0
            || _pendingOpenConfirm || _pendingNewConfirm) return;

        // 初期状態（未変更・未保存）なら確認なしで即読み込み
        if (!_projectDirty && _projectFilePath == null)
        {
            await LoadProjectAsync(ikp);
            e.Handled = true;
            return;
        }

        _pendingIkpPath = ikp;
        SetInfo2WarnConfirm(L.S("Str_Info_DiscardConfirm"));
        e.Handled = true;
    }

    private async void ConfirmIkpLoad()
    {
        if (_pendingIkpPath == null) return;
        string path = _pendingIkpPath;
        _pendingIkpPath = null;
        SetInfo2("");
        await LoadProjectAsync(path);
    }

    private void CancelIkpLoad()
    {
        _pendingIkpPath = null;
        SetInfo2("");
    }

    private void SetInfo2(string text)
    {
        InfoLine2.Text = text;
        InfoLine2.Foreground = BrushInfoNormal;
        InfoLine2Border.Background = Brushes.Transparent;
        _infoClearPending = !string.IsNullOrEmpty(text); // 次のアクションで消去
    }

    /// <summary>Y/N 確認を警告色で表示する（答えるまで消えない）。</summary>
    private void SetInfo2WarnConfirm(string text)
    {
        InfoLine2.Text = text;
        InfoLine2.Foreground = BrushInfoWarnText;
        InfoLine2Border.Background = BrushInfoWarnBg;
        _infoClearPending = false; // 確認メッセージは自動消去しない
    }

    /// <summary>警告を警告色で表示する（確認ではない。次の操作で消える）。</summary>
    private void SetInfo2Warning(string text)
    {
        InfoLine2.Text = text;
        InfoLine2.Foreground = BrushInfoWarnText;
        InfoLine2Border.Background = BrushInfoWarnBg;
        _infoClearPending = true;
    }

    private void SetInfo2Error(string text) => SetInfo2Warning(text);

    // ------------------------------------------------------------------
    // メニュー: ファイル
    // ------------------------------------------------------------------
    private void Menu_New(object sender, RoutedEventArgs e)
    {
        if (!_projectDirty && _projectFilePath == null)
        {
            DoNewProject();
            return;
        }
        if (_pendingMemOverwrite.HasValue || _pendingIkpPath != null
            || _pendingBankClearIndex >= 0 || _pendingOpenConfirm || _pendingNewConfirm) return;

        _pendingNewConfirm = true;
        SetInfo2WarnConfirm(L.S("Str_Info_DiscardConfirm"));
    }

    private void ConfirmNew()
    {
        if (!_pendingNewConfirm) return;
        _pendingNewConfirm = false;
        SetInfo2("");
        DoNewProject();
    }

    private void CancelNew()
    {
        _pendingNewConfirm = false;
        SetInfo2("");
    }

    private void DoNewProject()
    {
        _projectGen++;
        _project = new ProjectData();
        _projectFilePath = null;
        _projectDirty = false;
        _missingPads = new bool[ProjectData.BankCount, BankData.PadCount];
        EndBankLoop();
        _playback.SetProject(_project);
        ClearWave(); // 新規・読み込みの直後は波形を出さない（v2.5.3〜）
        SyncFadersFromProject();
        UpdateTitle();
        SetInfo2(L.S("Str_Info_NewProject"));
    }

    private async void Menu_Open(object sender, RoutedEventArgs e)
    {
        // 初期状態（未変更・未保存）なら確認なしで即ダイアログ
        if (!_projectDirty && _projectFilePath == null)
        {
            await DoOpenFileDialog();
            return;
        }
        // 他の確認が進行中なら無視
        if (_pendingMemOverwrite.HasValue || _pendingIkpPath != null
            || _pendingBankClearIndex >= 0 || _pendingOpenConfirm) return;

        _pendingOpenConfirm = true;
        SetInfo2WarnConfirm(L.S("Str_Info_DiscardConfirm"));
    }

    private async void ConfirmOpenLoad()
    {
        if (!_pendingOpenConfirm) return;
        _pendingOpenConfirm = false;
        SetInfo2("");
        string? recent = _pendingRecentPath;
        _pendingRecentPath = null;
        if (recent != null) await LoadProjectAsync(recent);
        else await DoOpenFileDialog();
    }

    private void CancelOpenLoad()
    {
        _pendingOpenConfirm = false;
        _pendingRecentPath = null;
        SetInfo2("");
    }

    // ------------------------------------------------------------------
    // 最近使ったファイル
    // ------------------------------------------------------------------
    private string? _pendingRecentPath;

    private void RecentMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != RecentMenu) return;
        RecentMenu.Items.Clear();
        var files = _settings.RecentProjectFiles;
        if (files.Count == 0)
        {
            RecentMenu.Items.Add(new MenuItem { Header = L.S("Str_Menu_RecentNone"), IsEnabled = false });
            return;
        }
        for (int i = 0; i < files.Count; i++)
        {
            string path = files[i];
            // 先頭に 1〜9, 0 のアクセスキーを付ける。パス中の "_" はアクセスキー扱いされないよう二重化
            string key = i < 9 ? (i + 1).ToString() : "0";
            var item = new MenuItem { Header = $"_{key}  {path.Replace("_", "__")}" };
            item.Click += (_, _) => OpenRecentProject(path);
            RecentMenu.Items.Add(item);
        }
    }

    private async void OpenRecentProject(string path)
    {
        if (!System.IO.File.Exists(path))
        {
            _settings.RecentProjectFiles.Remove(path);
            _settings.Save();
            SetInfo2Warning(L.F("Str_Info_RecentMissing", System.IO.Path.GetFileName(path)));
            return;
        }
        // 初期状態（未変更・未保存）なら確認なしで即読み込み
        if (!_projectDirty && _projectFilePath == null)
        {
            await LoadProjectAsync(path);
            return;
        }
        if (_pendingMemOverwrite.HasValue || _pendingIkpPath != null
            || _pendingBankClearIndex >= 0 || _pendingOpenConfirm) return;

        _pendingRecentPath  = path;
        _pendingOpenConfirm = true;
        SetInfo2WarnConfirm(L.S("Str_Info_DiscardConfirm"));
    }

    private void AddRecentProject(string path)
    {
        _settings.AddRecentProjectFile(path);
        _settings.Save();
    }

    private async Task DoOpenFileDialog()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title      = L.S("Str_File_OpenProject"),
            Filter     = L.S("Str_File_FilterProject"),
            DefaultExt = ".ikp"
        };
        if (dlg.ShowDialog() != true) return;
        await LoadProjectAsync(dlg.FileName);
    }

    private void Menu_Save(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath == null) { Menu_SaveAs(sender, e); return; }
        SaveProject(_projectFilePath);
    }

    private void Menu_SaveAs(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title      = L.S("Str_File_SaveAs"),
            Filter     = L.S("Str_File_FilterProject"),
            DefaultExt = ".ikp",
            FileName   = _project.ProjectName
        };
        if (dlg.ShowDialog() != true) return;
        _projectFilePath = dlg.FileName;
        _project.ProjectName = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
        SaveProject(dlg.FileName);
    }

    private void Menu_Exit(object sender, RoutedEventArgs e) => Close();

    // ------------------------------------------------------------------
    // バンク右クリック
    // ------------------------------------------------------------------
    private void BankRightClick(int bankIdx, MouseButtonEventArgs e)
    {
        if (_isLocked) { e.Handled = true; return; }
        var cm = new ContextMenu();

        var detail = new MenuItem { Header = L.S("Str_CM_Detail"), InputGestureText = "Ctrl+D" };
        detail.Click += (_, _) => OpenBankDetail(bankIdx);
        cm.Items.Add(detail);

        var rename = new MenuItem { Header = L.S("Str_CM_Rename"), InputGestureText = "Ctrl+R" };
        rename.Click += (_, _) => AfterMenuClosed(() => BeginBankRename(bankIdx));
        cm.Items.Add(rename);
        cm.Items.Add(new Separator());

        var cut = new MenuItem { Header = L.S("Str_CM_Cut"), InputGestureText = "Ctrl+X", IsEnabled = !IsBankEmpty(bankIdx) };
        cut.Click += (_, _) => CopyBank(bankIdx, cut: true);
        cm.Items.Add(cut);

        var copy = new MenuItem { Header = L.S("Str_CM_Copy"), InputGestureText = "Ctrl+C" };
        copy.Click += (_, _) => CopyBank(bankIdx, cut: false);
        cm.Items.Add(copy);

        // ペースト（v2.3.9〜）: マウスを乗せると右に 挿入 / 入れ替え / 上書き
        var paste = new MenuItem { Header = L.S("Str_CM_Paste"), InputGestureText = "Ctrl+V", IsEnabled = _bankClipboard != null };
        if (_bankClipboard != null)
            foreach (var it in BankPasteItems(bankIdx)) paste.Items.Add(it);
        cm.Items.Add(paste);

        var delete = new MenuItem { Header = L.S("Str_CM_Delete"), InputGestureText = "Del" };
        delete.Click += (_, _) => RequestBankClear(bankIdx);
        cm.Items.Add(delete);

        ikePon.UI.MenuCancel.Add(cm); // 一番下に「キャンセル」（v2.5.11〜）
        cm.IsOpen = true;
        e.Handled = true;
    }

    private void RequestBankClear(int bankIdx)
    {
        if (_pendingMemOverwrite.HasValue || _pendingIkpPath != null
            || _pendingBankClearIndex >= 0 || _pendingOpenConfirm) return;
        _pendingBankClearIndex = bankIdx;
        SetInfo2WarnConfirm(L.F("Str_Info_BankClearConfirm", BankNames[bankIdx]));
    }

    private void ExecuteBankClear()
    {
        if (_pendingBankClearIndex < 0) return;
        int bankIdx = _pendingBankClearIndex;
        _pendingBankClearIndex = -1;
        PushUndo();
        ClearBankCore(bankIdx);
        MarkDirty();
        SetInfo2(L.F("Str_Info_BankCleared", BankNames[bankIdx]));
    }

    private void ClearBankCore(int bankIdx)
    {
        EndLoopInBank(bankIdx);
        var bank = _project.Banks[bankIdx];
        bank.BankLabel = null;
        bank.BankBackgroundColor = null;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            _engine.GetSource(bankIdx, p).Unload();
            var pad = bank.Pads[p];
            pad.FilePath           = null;
            pad.CustomLabel        = null;
            pad.PadGain            = 1.0f;
            pad.PadBackgroundColor = null;
            pad.StartPositionSec   = 0f;
            pad.EndPositionSec     = -1f;
            pad.RotationDeg        = 0;
            pad.AfterPlayback      = AfterPlaybackBehavior.Stop;
            pad.TapBehavior        = TapBehavior.Stop;
            pad.LoopStartSec       = -1f;
            pad.FadeIn             = false;
            pad.FadeOut            = true; // 初期値は ON（v3.2.8〜）
            pad.Category           = AudioCategory.BGM; // 空きパッドは全部 BGM（v2.3.5〜）
            _engine.SetPadCategory(bankIdx, p, pad.Category);
            _missingPads[bankIdx, p] = false;
        }
        RefreshBankLabel(bankIdx);
        UpdateBankHighlight();
    }

    private void OpenBankDetail(int bankIdx)
    {
        var bank = _project.Banks[bankIdx];
        string currentLabel = bank.BankLabel ?? $"Bank {BankNames[bankIdx]}";
        var dlg = new ikePon.UI.Dialogs.BankDetailDialog(currentLabel, bank.BankBackgroundColor) { Owner = this };
        ikePon.UI.DialogPlacement.Attach(dlg, _settings, "BankDetail");
        if (dlg.ShowDialog() != true) return;
        PushUndo();

        bank.BankLabel = string.IsNullOrWhiteSpace(dlg.ResultLabel) ? null : dlg.ResultLabel;
        bank.BankBackgroundColor = dlg.ResultBgColor;
        RefreshBankLabel(bankIdx);
        UpdateBankHighlight();
        MarkDirty();
    }

    private void RefreshBankLabel(int bankIdx)
    {
        if (_bankButtons[bankIdx].Content is Grid g && g.Children[0] is TextBlock tb)
            tb.Text = _project.Banks[bankIdx].BankLabel ?? $"Bank {BankNames[bankIdx]}";
    }

    private void RefreshAllBankLabels()
    {
        for (int i = 0; i < ProjectData.BankCount; i++)
            RefreshBankLabel(i);
    }

    private bool PasteBankSettings(int bankIdx, bool pushUndo = true)
    {
        if (_bankClipboard == null) return false;
        if (pushUndo) PushUndo();
        EndLoopInBank(bankIdx);
        _project.Banks[bankIdx].BankLabel = _bankClipboard.BankLabel;
        _project.Banks[bankIdx].BankBackgroundColor = _bankClipboard.BankBackgroundColor;
        for (int p = 0; p < BankData.PadCount; p++)
        {
            _project.Banks[bankIdx].Pads[p] = _bankClipboard.Pads[p].Clone();
            _engine.SetPadCategory(bankIdx, p, _project.Banks[bankIdx].Pads[p].Category);
        }
        string bankMsg = L.F("Str_Info_BankPasted", BankNames[bankIdx]);
        _playback.LoadBank(bankIdx, () => SetInfo2(bankMsg));
        RefreshBankLabel(bankIdx);
        UpdateBankHighlight();
        MarkDirty();
        return true;
    }

    private string? ShowInputDialog(string title, string current)
    {
        var dlg = new Window
        {
            Title = title, Width = 300, SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.ToolWindow, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E))
        };
        var sp = new StackPanel { Margin = new Thickness(12) };
        var tb = new TextBox
        {
            Text = current, Margin = new Thickness(0, 0, 0, 10),
            Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x2E, 0x2E)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
            Padding = new Thickness(4, 3, 4, 3), FontSize = 13
        };
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var ok     = new Button { Content = "OK", Width = 64, Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x44, 0x6E)),
            Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x9F, 0xFF)) };
        var cancel = new Button { Content = L.S("Str_Btn_Cancel"), Width = 80,
            Background = new SolidColorBrush(Color.FromRgb(0x3C, 0x3C, 0x3C)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)) };
        btns.Children.Add(ok); btns.Children.Add(cancel);
        sp.Children.Add(tb); sp.Children.Add(btns);
        dlg.Content = sp;

        string? result = null;
        ok.Click     += (_, _) => { result = tb.Text; dlg.DialogResult = true; };
        cancel.Click += (_, _) => { dlg.DialogResult = false; };
        tb.KeyDown   += (_, ke) => { if (ke.Key == Key.Return) { result = tb.Text; dlg.DialogResult = true; } };
        dlg.Loaded   += (_, _) => { tb.Focus(); tb.SelectAll(); };
        dlg.ShowDialog();
        return result;
    }

    // ------------------------------------------------------------------
    // メニュー: Language（v2.1.6〜。全体設定から移した）
    // ------------------------------------------------------------------
    private void LanguageMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        LangJaItem.IsChecked = _settings.Language != "en";
        LangEnItem.IsChecked = _settings.Language == "en";
    }

    private void Menu_Language(object sender, RoutedEventArgs e)
    {
        string lang = (sender as MenuItem)?.Tag as string ?? "ja";
        LanguageMenu_SubmenuOpened(sender, e); // チェックは今の言語のまま（再起動するまで切り替わらない）
        string current = _settings.Language == "en" ? "en" : "ja";
        if (lang == current) return;
        _settings.Language = lang;
        _settings.Save();
        // 言語は再起動で反映。どちらの言語の人にも読めるよう日英両方で確認する
        _pendingRestartConfirm = true;
        // 2 行に収める（v2.5.10〜。インフォメーションの幅は最小ウィンドウでも全画面でも同じ）
        SetInfo2WarnConfirm("言語を切り替えるため再起動しますか？ [Y] 再起動 / [N] キャンセル\nRestart to change the language?  [Y] Restart  /  [N] Cancel");
    }

    private void Menu_Settings(object sender, RoutedEventArgs e)
    {
        int    prevPreload = _settings.PreloadThresholdSeconds;
        string prevDriver  = _settings.AudioOutputDriver;
        string prevSlideShow = System.Text.Json.JsonSerializer.Serialize(_settings.SlideShow);

        var dlg = new ikePon.UI.Dialogs.SettingsDialog(_settings) { Owner = this };
        ikePon.UI.DialogPlacement.Attach(dlg, _settings, "Settings");
        if (dlg.ShowDialog() == true)
        {
            _engine.PaSeparate = _settings.PaSeparateMode;
            // スライドショーの設定が変わったら、取っておいたスライドショーを新しい設定で作り直す
            if (System.Text.Json.JsonSerializer.Serialize(_settings.SlideShow) != prevSlideShow)
            {
                _movieCtrl.ResetSlideShows();
                _slideShowCounts.Clear();    // サブフォルダを含めるかで枚数が変わる
                _slideShowCounting.Clear();  // 数えている途中の結果は捨てる
            }
            _movieCtrl.ReloadStandbyImage();
            UpdateStandbyButton(_movieCtrl.StandbyEnabled); // スタンバイ画像の設定／解除でグレーアウトを切り替え
            ApplyMidiSettings();
            _midi.SetDevice(_settings.SelectedMidiDeviceName);
            _settings.Save();

            bool audioChanged = _settings.PreloadThresholdSeconds != prevPreload
                             || _settings.AudioOutputDriver != prevDriver;

            if (audioChanged)
            {
                _pendingRestartConfirm = true;
                SetInfo2WarnConfirm(L.S("Str_Info_RestartConfirm"));
            }
            else
            {
                SetInfo2(L.S("Str_Info_SettingsSaved"));
            }
        }
    }

    private void ConfirmRestart()
    {
        if (!_pendingRestartConfirm) return;
        _pendingRestartConfirm = false;
        _isRestarting = true;
        _settings.Save();
        var exePath = Environment.ProcessPath
            ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
        if (exePath != null)
        {
            // 現プロセス終了後に新プロセスを起動（二重起動防止のため Exit イベントで開始）
            Application.Current.Exit += (_, _) =>
            {
                App.ReleaseSingletonMutex();
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(exePath) { UseShellExecute = true });
            };
        }
        Application.Current.Shutdown();
    }

    private void CancelRestart()
    {
        if (!_pendingRestartConfirm) return;
        _pendingRestartConfirm = false;
        SetInfo2(L.S("Str_Info_SettingsSaved"));
    }

    private void ConfirmClose()
    {
        if (!_pendingCloseConfirm) return;
        _pendingCloseConfirm = false;
        _closeConfirmed = true;
        SetInfo2("");
        Application.Current.Shutdown();
    }

    private void ShowCloseConfirm()
    {
        if (_projectDirty) SetInfo2WarnConfirm(L.S("Str_Info_UnsavedClose"));
        else               SetInfo2WarnConfirm(L.S("Str_Info_CloseConfirm")); // 保存済みでも黄色（v2.5.7〜。白だと目立たなかった）
    }

    private void CancelClose()
    {
        if (!_pendingCloseConfirm) return;
        _pendingCloseConfirm = false;
        SetInfo2("");
    }

    // ------------------------------------------------------------------
    // プロジェクト読み込み（スマートリロケート付き）
    // ------------------------------------------------------------------
    private async Task LoadProjectAsync(string path)
    {
        var loaded = ProjectData.Load(path);
        if (loaded == null)
        {
            SetInfo2Warning(L.S("Str_Info_LoadFailed"));
            return;
        }

        var relocator = new Controller.RelocateController();
        relocator.StatusMessage += msg => Dispatcher.Invoke(() => SetInfo2(msg));

        var stillMissing = await relocator.RelocateAsync(
            loaded,
            path,
            _settings.LastSelectedResourceDirectory,
            async missingPath =>
            {
                string? result = null;
                await Dispatcher.InvokeAsync(() =>
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog
                    {
                        Title    = L.F("Str_File_SelectManual", System.IO.Path.GetFileName(missingPath)),
                        Filter   = L.S("Str_File_FilterMedia"),
                        FileName = System.IO.Path.GetFileName(missingPath)
                    };
                    if (dlg.ShowDialog() == true) result = dlg.FileName;
                });
                return result;
            });

        if (!string.IsNullOrEmpty(relocator.ManuallySelectedDirectory))
            _settings.LastSelectedResourceDirectory = relocator.ManuallySelectedDirectory;

        _missingPads = new bool[ProjectData.BankCount, BankData.PadCount];
        foreach (var (b, p) in stillMissing)
            _missingPads[b, p] = true;

        EndBankLoop();
        _projectGen++;
        _project         = loaded;
        _projectFilePath = path;
        _projectDirty    = false;
        AddRecentProject(path);
        string fileName = System.IO.Path.GetFileName(path);
        Action? onComplete = relocator.AnyMissingFound ? null
            : () => SetInfo2(L.F("Str_Info_Loaded", fileName));
        _playback.SetProject(_project, onComplete);
        ClearWave();
        SyncFadersFromProject();
        RefreshAllBankLabels();
        UpdateBankHighlight();
        UpdateTitle();
    }

    private void SaveProject(string path)
    {
        SyncFadersToProject();
        try
        {
            _project.Save(path);
            _projectDirty = false;
            AddRecentProject(path);
            UpdateTitle();
            SetInfo2(L.F("Str_Info_Saved", System.IO.Path.GetFileName(path)));
            // 終了確認中に保存した場合は、保存済みの終了確認に切り替える
            if (_pendingCloseConfirm) ShowCloseConfirm();
        }
        catch (Exception ex)
        {
            MessageBox.Show(L.F("Str_Msg_SaveFailed", ex.Message), "ikePon", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SyncFadersFromProject()
    {
        ResetFaderPickup();
        for (int i = 0; i < 4; i++)
            _faders[i].Value = _project.FaderPositions[i];

        for (int f = 0; f < 4; f++)
            for (int m = 0; m < 3; m++) // M1-M3 のみ（M4廃止）
                if (f != TalkFaderIndex && _project.FaderMemories[f][m].HasValue)
                    _faders[f].StoreMemory(m, _project.FaderMemories[f][m]!.Value);

        // フェーダー値・ミュートをエンジンに反映
        _playback.TalkDepth    = TalkDepthFromFader(_project.FaderPositions[0]);
        _playback.MovieVolume  = _project.FaderPositions[1];
        _playback.BgmVolume    = _project.FaderPositions[1];
        _playback.SeVolume     = _project.FaderPositions[2];
        _playback.MasterVolume = _project.FaderPositions[3];

        for (int i = 0; i < 4; i++)
            _faders[i].SetMuted(_project.FaderMutes[i]);
        _playback.MuteMovie  = _project.FaderMutes[1];
        _playback.MuteBgm    = _project.FaderMutes[1];
        _playback.MuteSe     = _project.FaderMutes[2];
        _playback.MuteMaster = _project.FaderMutes[3];
    }

    private void SyncFadersToProject()
    {
        for (int i = 0; i < 4; i++)
        {
            _project.FaderPositions[i] = (float)_faders[i].Value;
            _project.FaderMutes[i]     = _faders[i].IsMuted;
        }

        for (int f = 0; f < 4; f++)
            for (int m = 0; m < 3; m++) // M1-M3 のみ（M4廃止）
                _project.FaderMemories[f][m] = _faders[f].GetMemory(m);
    }

    private static readonly string _appVersion =
        System.Reflection.Assembly.GetExecutingAssembly()
            .GetName().Version is { } v
            ? $"v{v.Major}.{v.Minor}.{v.Build}"
            : "v?";

    private void UpdateTitle()
    {
        if (_authorTitleActive)
        {
            Title = $"ikePon {_appVersion} by Ike-san";
            return;
        }
        string dirty = _projectDirty ? " *" : "";
        string fname = _projectFilePath != null
            ? $" — {System.IO.Path.GetFileName(_projectFilePath)}"
            : $" — {L.S("Str_Info_Unsaved")}";
        Title = $"ikePon {_appVersion}{fname}{dirty}";
    }

    // ------------------------------------------------------------------
    // クローズ
    // ------------------------------------------------------------------
    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // × ボタン・メニューの終了は常に Y/N で確認する（未保存なら警告色で保存を促す）
        if (!_isRestarting && !_closeConfirmed)
        {
            e.Cancel = true;
            _pendingCloseConfirm = true;
            ShowCloseConfirm();
            return;
        }
        _pendingCloseConfirm = false;
        ComponentDispatcher.ThreadPreprocessMessage -= OnGlobalKey;
        _uiTimer.Stop();
        _midi.Dispose();
        _engine.Dispose();
        _movieCtrl.Dispose(); // CloseDisplay + LibVLC解放
        _settings.WindowWidth  = Width;
        _settings.WindowHeight = Height;
        _settings.Save();
    }
}
