using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ikePon.Audio;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon.UI.Controls;

public partial class PadButton : UserControl
{
    // ──────────────────────────────────────────────
    // カラー定数（参考画像に合わせたダーク系パレット）
    // ──────────────────────────────────────────────
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

    private static readonly SolidColorBrush BrushPadDefault  = new(Color.FromRgb(0x3C, 0x3C, 0x3C));
    private static readonly SolidColorBrush BrushPadBgm      = new(Color.FromRgb(0x2A, 0x38, 0x45));
    private static readonly SolidColorBrush BrushPadSe       = new(Color.FromRgb(0x2A, 0x3D, 0x2A));
    private static readonly SolidColorBrush BrushPadMovie    = new(Color.FromRgb(0x3D, 0x2A, 0x3D));
    private static readonly SolidColorBrush BrushShift       = new(Color.FromRgb(0x0E, 0x22, 0x3A));
    private static readonly SolidColorBrush BrushCtrl        = new(Color.FromRgb(0x3A, 0x0E, 0x0E));
    private static readonly SolidColorBrush BrushPause       = new(Color.FromRgb(0x0E, 0x3A, 0x0E));
    private static readonly SolidColorBrush BrushBorderNormal  = new(Color.FromRgb(0x55, 0x55, 0x55));
    private static readonly SolidColorBrush BrushBorderPlay   = new(Color.FromRgb(0xFF, 0xD7, 0x00));
    private static readonly SolidColorBrush BrushBorderMissing = new(Colors.Red);
    private static readonly SolidColorBrush BrushTextNormal  = new(Colors.White);
    private static readonly SolidColorBrush BrushTextPlay    = new(Color.FromRgb(0xFF, 0xD7, 0x00));
    private static readonly SolidColorBrush BrushKeyGray     = new(Color.FromRgb(0xAA, 0xAA, 0xAA));
    private static readonly SolidColorBrush BrushKeyBorder   = new(Color.FromRgb(0x6A, 0x6A, 0x6A)); // キーバッジの普段の枠（App.xaml の KeyBadge と同じ）
    private static readonly SolidColorBrush BrushProgress    = new(Color.FromRgb(0x3A, 0x7F, 0xC1));
    private static readonly SolidColorBrush BrushProgressPlay= new(Color.FromRgb(0xFF, 0xD7, 0x00));
    private static readonly SolidColorBrush BrushCatBgm      = new(Color.FromRgb(0x3A, 0x7F, 0xC1));
    private static readonly SolidColorBrush BrushCatSe       = new(Color.FromRgb(0x3A, 0xA0, 0x4A));
    private static readonly SolidColorBrush BrushCatMovie    = new(Color.FromRgb(0x9A, 0x4A, 0xCC));
    private static readonly SolidColorBrush BrushCatPic      = new(Color.FromRgb(0xB8, 0x30, 0x30)); // 濃い赤（v2.2.1〜 MOV と分ける）
    private static readonly SolidColorBrush BrushTapPause    = new(Color.FromRgb(0x44, 0xCC, 0x44)); // 一時停止 ON（緑、PAUSE ボタンと同色）
    private static readonly SolidColorBrush BrushFadeInOn    = new(Color.FromRgb(0xAA, 0xAA, 0xAA)); // 他アイコンと同色
    private static readonly SolidColorBrush BrushFadeInOff   = new(Color.FromRgb(0x4E, 0x4E, 0x4E)); // 薄く表示
    private static readonly SolidColorBrush BrushHoverFrame  = new(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)); // 押せる場所のマウスオーバー枠（うっすら）
    private static readonly SolidColorBrush BrushFocusFrame  = new(Color.FromRgb(0xAA, 0xAA, 0xAA));        // 音量・現在時間の入力中の枠
    private static readonly SolidColorBrush BrushProgressBg      = new(Color.FromRgb(0x22, 0x22, 0x22));
    private static readonly SolidColorBrush BrushProgressBgHover = new(Color.FromRgb(0x3A, 0x3A, 0x3A)); // シークできるときのマウスオーバー

    private PadPlayState _state = PadPlayState.Idle;
    private AudioCategory _category = AudioCategory.BGM;
    private AfterPlaybackBehavior _afterPlayback = AfterPlaybackBehavior.Stop;
    private TapBehavior _tapBehavior = TapBehavior.Stop;
    private bool _fadeIn;
    private bool _fadeOut;
    private float _progress;
    private float _fadeGain = 1f;
    private float _totalSec;
    private float _startSec;
    private float _syncedStartSec; // padSettings.StartPositionSec 追跡（ローカル表示と分離）
    private float _endSec = -1f;
    private double _padWidth;
    private bool _initialized;
    private string? _padBgColor;
    private int _padGainInt = 100;
    private bool _hasFile;
    private bool _imageDisplaying;
    private float _imageFadeGain = -1f;
    private bool _isMissing;
    private bool _blinkPhase;
    private bool _isImagePad;
    private bool _isPreparingVideo;

    private bool _canEdit = true;
    /// <summary>LOCK OFF なら true。LOCK 中はバッジ（‖ ＜ ＞ ■ カテゴリ）と音量を変更できない（再生位置は変更できる）。</summary>
    public bool CanEdit
    {
        get => _canEdit;
        set
        {
            _canEdit = value;
            // 音量は LOCK 中は触れない（v2.3.1〜）。クリックは上部エリアが吸収する
            VolumeLabel.IsHitTestVisible = value;
            VolumeLabel.Focusable        = value;
            if (!value && VolumeLabel.IsKeyboardFocused) Keyboard.ClearFocus();
            RefreshHoverFrames();
        }
    }

    // マウスオーバーで「押せる」ことを示す枠（v2.3.1〜）。押せないとき（LOCK 中など）は付けない
    private readonly List<(FrameworkElement el, Action<Brush> set, Func<bool> canUse, Func<bool> focused)> _hoverFrames = new();

    /// <summary>現在時間表示値（ドラッグ/ホイール/入力で設定された再生開始位置）</summary>
    public float CurrentStartSec => _startSec;

    // 音量ドラッグ状態
    private double _volumeDragStartY;
    private int _volumeDragStartVal;
    private bool _volumeDragging;
    private long _lastVolumeWheelTick;

    // シークバードラッグ状態
    private bool _seekDragging;
    private float _seekDragFraction;

    // 現在時間ドラッグ状態
    private bool _timeDragging;
    private double _timeDragStartY;
    private float _timeDragStartVal;

    private static byte Lerp(byte a, byte b, float t)
        => (byte)Math.Clamp(a + (b - a) * t, 0, 255);

    public event EventHandler? CategoryTapped;
    public event EventHandler<AfterPlaybackBehavior>? AfterPlaybackChanged;
    public event EventHandler<TapBehavior>? TapBehaviorChanged;
    public event EventHandler<bool>? FadeInChanged;
    public event EventHandler<bool>? FadeOutChanged;
    /// <summary>フェードアウトを ON にできるか（false なら ON にしない。警告表示は呼び出し側）</summary>
    public Func<bool>? CanEnableFadeOut;
    /// <summary>フェードインを ON にできるか（false なら ON にしない。警告表示は呼び出し側）</summary>
    public Func<bool>? CanEnableFadeIn;
    public event EventHandler<float>? SeekRequested;
    public event EventHandler<int>? PadVolumeChanged;
    /// <summary>スライドショー表示中に番目を変えた（v2.9.2〜。引数は 1〜の番目）</summary>
    public event EventHandler<int>? SlideShowJumpRequested;
    /// <summary>PIC の回転ボタンを押した（引数は +90 / -90、v3.0.2〜）</summary>
    public event EventHandler<int>? RotateRequested;
    public event EventHandler? PadVolumeDragStarted;

    public PadButton()
    {
        InitializeComponent();
        SizeChanged += (_, e) => { _padWidth = e.NewSize.Width - 8; UpdateProgress(); };
        ContentBg.Background = BrushPadDefault;
        DeadZone.Background = BrushPadDefault;

        // ContentBg（内部Gridの余白部分）でのタップを吸収（余白誤タップ防止）
        ContentBg.MouseLeftButtonDown += (_, e) => e.Handled = true;

        // 上部エリア全体でON/OFFを防ぐ
        TopArea.MouseLeftButtonDown += (_, e) => e.Handled = true;

        RotateBadge.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            if (!CanEdit) return;
            bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
            RotateRequested?.Invoke(this, shift ? -90 : 90);
        };
        CategoryBadge.MouseLeftButtonDown += (s, e) =>
        {
            if (!CanEdit || _state != PadPlayState.Idle) { e.Handled = true; return; }
            CategoryTapped?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        };
        // ‖ ＜ ＞ ■ は LOCK OFF なら再生中も変更できる（v2.1.5〜。今の再生にも効く）。カテゴリは停止中のみ
        AfterPlaybackBadge.MouseLeftButtonDown += (s, e) =>
        {
            if (!CanEdit) { e.Handled = true; return; }
            CycleAfterPlayback();
            e.Handled = true;
        };
        TapBehaviorBadge.MouseLeftButtonDown += (s, e) =>
        {
            if (!CanEdit) { e.Handled = true; return; }
            CycleTapBehavior();
            e.Handled = true;
        };
        FadeInBadge.MouseLeftButtonDown += (s, e) =>
        {
            if (!CanEdit) { e.Handled = true; return; }
            if (!_fadeIn && CanEnableFadeIn?.Invoke() == false) { e.Handled = true; return; }
            _fadeIn = !_fadeIn;
            UpdateFadeInIcon();
            FadeInChanged?.Invoke(this, _fadeIn);
            e.Handled = true;
        };
        FadeOutBadge.MouseLeftButtonDown += (s, e) =>
        {
            if (!CanEdit) { e.Handled = true; return; }
            if (!_fadeOut && CanEnableFadeOut?.Invoke() == false) { e.Handled = true; return; }
            _fadeOut = !_fadeOut;
            UpdateFadeInIcon();
            FadeOutChanged?.Invoke(this, _fadeOut);
            e.Handled = true;
        };
        ProgressBorder.MouseLeftButtonDown += (s, e) =>
        {
            if (_state == PadPlayState.Idle) { e.Handled = true; return; }
            _seekDragging = true;
            ProgressBorder.CaptureMouse();
            double clickX = e.GetPosition(ProgressBorder).X;
            double totalWidth = ProgressBorder.ActualWidth;
            if (totalWidth > 0)
            {
                _seekDragFraction = (float)Math.Clamp(clickX / totalWidth, 0.0, 1.0);
                ShowSeekDragDisplay();
            }
            e.Handled = true;
        };
        ProgressBorder.MouseMove += (s, e) =>
        {
            if (!_seekDragging || !ProgressBorder.IsMouseCaptured) return;
            double clickX = e.GetPosition(ProgressBorder).X;
            double totalWidth = ProgressBorder.ActualWidth;
            if (totalWidth > 0)
            {
                _seekDragFraction = (float)Math.Clamp(clickX / totalWidth, 0.0, 1.0);
                ShowSeekDragDisplay();
            }
            e.Handled = true;
        };
        ProgressBorder.MouseLeftButtonUp += (s, e) =>
        {
            if (!_seekDragging) return;
            _seekDragging = false;
            ProgressBorder.ReleaseMouseCapture();
            SeekRequested?.Invoke(this, _seekDragFraction);
            e.Handled = true;
        };
        ProgressBorder.LostMouseCapture += (s, e) =>
        {
            if (!_seekDragging) return;
            _seekDragging = false;
            SeekRequested?.Invoke(this, _seekDragFraction);
        };
        DeadZone.MouseLeftButtonDown += (_, e) => e.Handled = true;

        // TimePanel / TimeDeadZone クリックがパッドに伝わらないよう吸収
        TimePanel.MouseLeftButtonDown    += (_, e) => e.Handled = true;
        TimeDeadZone.MouseLeftButtonDown += (_, e) => e.Handled = true;
        // キーバッジのクリックで背景色を次へ、Shift+クリックで前へ（v2.5.1〜。O / Shift+O と同じ）
        KeyBadge.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (!CanEdit) return;
            BgColorTapped?.Invoke(this, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
        };

        // 表示名の入力欄（v2.5.1〜）。パッドのタップ・ドラッグに伝えない
        RenameBox.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Return or Key.Enter) { EndRename(commit: true);  e.Handled = true; }
            else if (e.Key == Key.Escape)         { EndRename(commit: false); e.Handled = true; }
        };
        RenameBox.LostKeyboardFocus += (_, _) => EndRename(commit: true);
        RenameBox.MouseLeftButtonDown += (_, e) => e.Handled = true;
        RenameBox.MouseLeftButtonUp   += (_, e) => e.Handled = true;
        RenameBox.MouseRightButtonUp  += (_, e) => e.Handled = true; // 入力欄の右クリックは文字のメニュー

        // 現在時間TextBoxのイベント
        CurrentTimeBox.GotFocus += (_, _) =>
        {
            if (_isSlideShowPad)
            {
                RefreshHoverFrames();
                if (_slidePos <= 0) return;
                CurrentTimeBox.Text = _slidePos.ToString();
                CurrentTimeBox.SelectAll();
                return;
            }
            if (_state != PadPlayState.Idle) return; // 再生中はドラッグ用にフォーカスを保持
            RefreshHoverFrames();
            CurrentTimeBox.Text = CurrentTimeBox.Text.Trim();
            CurrentTimeBox.SelectAll();
        };
        CurrentTimeBox.LostFocus += (_, _) =>
        {
            RefreshHoverFrames();
            if (_isSlideShowPad) CommitSlideShowPos();
            else CommitTimeBox();
        };
        CurrentTimeBox.KeyDown += CurrentTimeBox_KeyDown;
        CurrentTimeBox.PreviewMouseLeftButtonDown += CurrentTimeBox_MouseDown;
        CurrentTimeBox.PreviewMouseMove += CurrentTimeBox_MouseMove;
        CurrentTimeBox.PreviewMouseLeftButtonUp += CurrentTimeBox_MouseUp;
        CurrentTimeBox.PreviewMouseWheel += CurrentTimeBox_MouseWheel;
        CurrentTimeBox.LostMouseCapture += (_, _) => { _timeDragging = false; };

        // 音量TextBoxのイベント
        VolumeLabel.GotFocus += (_, _) =>
        {
            RefreshHoverFrames();
            if (_volumeIsLabel) { Keyboard.ClearFocus(); return; }
            // フォーカス時は % を除去して数値のみ編集
            string raw = VolumeLabel.Text.TrimEnd('%').Trim();
            VolumeLabel.Text = raw;
            VolumeLabel.SelectAll();
        };
        VolumeLabel.LostFocus += VolumeLabel_LostFocus;
        VolumeLabel.KeyDown += VolumeLabel_KeyDown;
        VolumeLabel.PreviewMouseLeftButtonDown += VolumeLabel_MouseDown;
        VolumeLabel.PreviewMouseMove += VolumeLabel_MouseMove;
        VolumeLabel.PreviewMouseLeftButtonUp += VolumeLabel_MouseUp;
        VolumeLabel.PreviewMouseWheel += VolumeLabel_MouseWheel;

        // パッド全体のマウスオーバー（v2.3.6〜）
        MouseEnter += (_, _) => HoverOverlay.Visibility = Visibility.Visible;
        MouseLeave += (_, _) => { HoverOverlay.Visibility = Visibility.Collapsed; RefreshHoverFrames(); };

        AddHoverFrame(CategoryBadge,      b => CategoryBadge.BorderBrush = b,      () => _canEdit && _state == PadPlayState.Idle);
        AddHoverFrame(TapBehaviorBadge,   b => TapBehaviorBadge.BorderBrush = b,   () => _canEdit && _category != AudioCategory.SE && !_isImagePad);
        AddHoverFrame(FadeInBadge,        b => FadeInBadge.BorderBrush = b,        () => _canEdit);
        AddHoverFrame(FadeOutBadge,       b => FadeOutBadge.BorderBrush = b,       () => _canEdit);
        AddHoverFrame(AfterPlaybackBadge, b => AfterPlaybackBadge.BorderBrush = b, () => _canEdit && GetNextAfterPlayback(_afterPlayback) != _afterPlayback);
        AddHoverFrame(KeyBadge,           b => KeyBadge.BorderBrush = b == Brushes.Transparent ? BrushKeyBorder : b, () => _canEdit); // 普段の枠はグレー
        AddHoverFrame(VolumeLabel,        b => VolumeLabel.BorderBrush = b,        () => _canEdit && !_volumeIsLabel, () => VolumeLabel.IsKeyboardFocused);
        AddHoverFrame(RotateBadge,        b => RotateBadge.BorderBrush = b,        () => _canEdit);
        AddHoverFrame(CurrentTimeBox,     b => CurrentTimeBox.BorderBrush = b,     () => true, () => CurrentTimeBox.IsKeyboardFocused && _state == PadPlayState.Idle);
        // プログレスバーは細いので枠ではなく背景を少し明るくする（シークできる再生中だけ）
        AddHoverFrame(ProgressBorder,     b => ProgressBorder.Background = b == BrushHoverFrame ? BrushProgressBgHover : BrushProgressBg,
                      () => _state != PadPlayState.Idle);
    }

    private void AddHoverFrame(FrameworkElement el, Action<Brush> set, Func<bool> canUse, Func<bool>? focused = null)
    {
        _hoverFrames.Add((el, set, canUse, focused ?? (() => false)));
        el.MouseEnter += (_, _) => RefreshHoverFrames();
        el.MouseLeave += (_, _) => RefreshHoverFrames();
    }

    /// <summary>マウスオーバー枠を今の状態に合わせる（マウスの出入り・LOCK・再生状態が変わったとき）。</summary>
    private void RefreshHoverFrames()
    {
        string? hint = null;
        foreach (var (el, set, canUse, focused) in _hoverFrames)
        {
            bool over = el.IsMouseOver && el.IsVisible;
            Brush brush = focused() ? BrushFocusFrame
                        : over && canUse() ? BrushHoverFrame
                        : Brushes.Transparent;
            set(brush);
            if (over && hint == null)
            {
                hint = HintOf(el);
                if (hint != null && !canUse()) hint += NoUseReason(el); // 押せないときは理由も（v3.2.8〜）
            }
        }
        if (hint != _hint) { _hint = hint; HintChanged?.Invoke(this, hint); }
    }

    // マウスオーバー中の小ボタンの説明（メニューバー右端に出す。v2.3.6〜）
    private string? _hint;
    /// <summary>マウスオーバー中の小ボタンの説明が変わったとき（離れたら null）。</summary>
    public event EventHandler<string?>? HintChanged;

    private string CategoryName(AudioCategory c) => c switch
    {
        AudioCategory.BGM     => "BGM",
        AudioCategory.SE      => "SE",
        AudioCategory.Picture => "PIC",
        _                     => "MOV"
    };

    private string? HintOf(FrameworkElement el)
    {
        static string OnOff(bool on) => on ? "ON" : "OFF";
        if (el == CategoryBadge)    return L.F("Str_Hint_Category", CategoryName(_category));
        if (el == TapBehaviorBadge) return L.F("Str_Hint_Tap", L.S(_tapBehavior switch
        {
            TapBehavior.PauseResume => "Str_Hint_TapPause",
            TapBehavior.CutOut      => "Str_Hint_TapCutOut",
            _                       => "Str_Hint_TapStop"
        }));
        if (el == FadeInBadge)  return L.F("Str_Hint_FadeIn",  OnOff(_fadeIn));
        if (el == FadeOutBadge) return L.F("Str_Hint_FadeOut", OnOff(_fadeOut));
        if (el == AfterPlaybackBadge) return L.F("Str_Hint_After", IsStillVideo ? L.S("Str_Dlg_Pad_AfterStop") : _afterPlayback switch
        {
            AfterPlaybackBehavior.Loop            => L.S("Str_Dlg_Pad_AfterLoop"),
            AfterPlaybackBehavior.FreezeLastFrame => L.S("Str_Dlg_Pad_AfterFreeze"),
            AfterPlaybackBehavior.PlayNext        => L.F("Str_Dlg_Pad_AfterNext", CategoryName(_category)),
            _                                     => L.S("Str_Dlg_Pad_AfterStop")
        });
        if (el == VolumeLabel)    return _volumeIsLabel ? L.S("Str_Hint_SlideLabel") : L.F("Str_Hint_Volume", _padGainInt);
        if (el == RotateBadge)    return L.F("Str_Hint_Rotate", _rotationDeg);
        if (el == CurrentTimeBox && _isSlideShowPad)
            return _slidePos > 0 ? L.F("Str_Hint_SlideShowPos", _slidePos, _slideCount) : L.F("Str_Hint_SlideShowCount", _slideCount);
        if (el == CurrentTimeBox) return L.F(_state == PadPlayState.Idle ? "Str_Hint_StartPos" : "Str_Hint_PlayPos", CurrentTimeBox.Text);
        if (el == ProgressBorder) return _state == PadPlayState.Idle ? null : L.S("Str_Hint_Seek");
        if (el == KeyBadge)       return BgColors.Describe(BgColors.PadPalette, _padBgColor);
        return null;
    }

    /// <summary>押せない小ボタンの説明に足す理由（v3.2.8〜）。理由を出さないものは ""</summary>
    private string NoUseReason(FrameworkElement el)
    {
        if (el == CurrentTimeBox || el == ProgressBorder || (el == VolumeLabel && _volumeIsLabel)) return "";
        if (!_canEdit) return L.S("Str_Hint_NoUse_Lock");
        bool isSE = _category == AudioCategory.SE;
        if (el == CategoryBadge) return L.S("Str_Hint_NoUse_Playing");
        if (el == TapBehaviorBadge) return L.S(isSE ? "Str_Hint_NoUse_SePause" : "Str_Hint_NoUse_ImagePause");
        if (el == AfterPlaybackBadge)
        {
            if (isSE) return L.S("Str_Hint_NoUse_SeAfter");
            if (_isImagePad) return L.S("Str_Hint_NoUse_ImageAfter");
            return L.S("Str_Hint_NoUse_StillFrame");
        }
        return "";
    }

    // ------------------------------------------------------------------
    // 表示名の入力（v2.5.1〜）
    // ------------------------------------------------------------------
    /// <summary>表示名の入力欄で、確定した文字（取り消しは呼ばない）。空なら表示名を外してファイル名に戻す。</summary>
    public event EventHandler<string>? RenameCommitted;

    /// <summary>キーバッジのクリック（+1 = 次の背景色、-1 = 前の背景色）。</summary>
    public event EventHandler<int>? BgColorTapped;

    public bool IsRenaming => RenameBox.Visibility == Visibility.Visible;

    /// <summary>マウスを押した場所が表示名の入力欄の中か（入力欄の中ではフォーカスを外さない）。</summary>
    public bool IsInRenameBox(object source) =>
        IsRenaming && source is Visual v && (v == RenameBox || RenameBox.IsAncestorOf(v));

    /// <summary>入力欄を取り消して閉じる（バンクの切り替えなど）。</summary>
    public void CancelRename() => EndRename(commit: false);

    /// <summary>表示名の入力欄を出す（今の表示名を全選択）。</summary>
    public void BeginRename(string current)
    {
        RenameBox.Text = current;
        RenameBox.Visibility = Visibility.Visible;
        FileNameLabel.Visibility = Visibility.Hidden;
        RenameBox.UpdateLayout();
        RenameBox.Focus();
        RenameBox.SelectAll();
    }

    private void EndRename(bool commit)
    {
        if (!IsRenaming) return;
        RenameBox.Visibility = Visibility.Collapsed; // 先に閉じる（フォーカスが外れて 2 回目が来ても何もしない）
        FileNameLabel.Visibility = Visibility.Visible;
        if (RenameBox.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        if (commit) RenameCommitted?.Invoke(this, RenameBox.Text.Trim());
    }

    // ------------------------------------------------------------------
    // 音量TextBoxのイベントハンドラ
    // ------------------------------------------------------------------
    private void VolumeLabel_LostFocus(object sender, RoutedEventArgs e)
    {
        RefreshHoverFrames();
        if (_volumeIsLabel) return;
        CommitVolumeLabel();
    }

    private void VolumeLabel_KeyDown(object sender, KeyEventArgs e)
    {
        if (_volumeIsLabel) { e.Handled = true; return; }
        if (e.Key is Key.Return or Key.Enter)
        {
            CommitVolumeLabel();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            VolumeLabel.Text = _padGainInt.ToString();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private void VolumeLabel_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_volumeIsLabel) { e.Handled = true; return; }
        PadVolumeDragStarted?.Invoke(this, EventArgs.Empty);
        _volumeDragStartY = e.GetPosition(this).Y;
        _volumeDragging = false;
        if (int.TryParse(VolumeLabel.Text, out int v))
            _volumeDragStartVal = v;
        else
            _volumeDragStartVal = _padGainInt;
        VolumeLabel.CaptureMouse();
        VolumeLabel.Focus();
        e.Handled = true;
    }

    private void VolumeLabel_MouseMove(object sender, MouseEventArgs e)
    {
        if (!VolumeLabel.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        double deltaY = _volumeDragStartY - e.GetPosition(this).Y;
        if (!_volumeDragging && Math.Abs(deltaY) < 3) return;
        _volumeDragging = true;
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        int steps = (int)(deltaY / 5.0);
        int stepSize = shift ? 10 : 1;
        int newVal = Math.Clamp(_volumeDragStartVal + steps * stepSize, 0, 500);
        VolumeLabel.Text = newVal.ToString();
        // ドラッグ中もリアルタイムで音量を反映
        if (newVal != _padGainInt)
        {
            _padGainInt = newVal;
            PadVolumeChanged?.Invoke(this, newVal);
        }
        e.Handled = true;
    }

    private void VolumeLabel_MouseUp(object sender, MouseButtonEventArgs e)
    {
        VolumeLabel.ReleaseMouseCapture();
        if (_volumeDragging)
        {
            CommitVolumeLabel();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        _volumeDragging = false;
    }

    private void VolumeLabel_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        int step = e.Delta > 0 ? (shift ? 10 : 1) : (shift ? -10 : -1);
        if (_volumeIsLabel) { e.Handled = true; return; }
        string raw = VolumeLabel.Text.TrimEnd('%').Trim();
        if (!int.TryParse(raw, out int val)) val = _padGainInt;
        SetVolumeStepped(val + step);
        e.Handled = true;
    }

    /// <summary>音量を step（%）だけ変える。カーソルキー上下から呼ぶ（v2.4.1〜）。LOCK 中・ファイルなしは何もしない。</summary>
    public void StepVolume(int step)
    {
        if (!_canEdit || !_hasFile || _volumeIsLabel) return;
        SetVolumeStepped(_padGainInt + step);
    }

    // ホイール・カーソルキーの連続操作は 1 秒あくまで 1 回の Undo にまとめる
    private void SetVolumeStepped(int val)
    {
        long now = Environment.TickCount64;
        if (now - _lastVolumeWheelTick > 1000)
            PadVolumeDragStarted?.Invoke(this, EventArgs.Empty);
        _lastVolumeWheelTick = now;
        VolumeLabel.Text = Math.Clamp(val, 0, 500).ToString() + "%";
        CommitVolumeLabel();
    }

    // ------------------------------------------------------------------
    // 現在時間TextBoxのイベントハンドラ
    // ------------------------------------------------------------------
    private void CurrentTimeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Return or Key.Enter)
        {
            if (_isSlideShowPad) CommitSlideShowPos();
            else CommitTimeBox();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CurrentTimeBox.Text = _isSlideShowPad ? SlideShowPosText() : FormatTimeFixed(_startSec);
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private void CurrentTimeBox_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _timeDragStartY = e.GetPosition(this).Y;
        _timeDragging   = false;
        if (_isSlideShowPad)
        {
            // 番目を変えられるのは表示中だけ
            e.Handled = true;
            if (_slidePos <= 0) return;
            _timeDragStartVal = _slidePos;
        }
        else if (_state != PadPlayState.Idle)
        {
            // 再生中: 現在再生位置をドラッグ基準値に設定
            float displayEnd = _endSec > 0f ? _endSec : _totalSec;
            _timeDragStartVal = displayEnd > 0f
                ? Math.Clamp(_progress * _totalSec, 0f, displayEnd)
                : 0f;
        }
        else
        {
            _timeDragStartVal = _startSec;
        }
        CurrentTimeBox.CaptureMouse();
        CurrentTimeBox.Focus();
        e.Handled = true;
    }

    private void CurrentTimeBox_MouseMove(object sender, MouseEventArgs e)
    {
        if (!CurrentTimeBox.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        double deltaY = _timeDragStartY - e.GetPosition(this).Y;
        if (!_timeDragging && Math.Abs(deltaY) < 3) return;
        _timeDragging = true;
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        int steps = (int)(deltaY / 5.0);
        float stepSize = shift ? 10f : 1f;
        if (_isSlideShowPad)
        {
            // 番目はドラッグ中は数字だけ変え、離したところへ移る
            CurrentTimeBox.Text = Math.Clamp((int)_timeDragStartVal + steps * (int)stepSize, 1, Math.Max(1, _slideCount)).ToString();
            e.Handled = true;
            return;
        }
        float displayEnd = _endSec > 0f ? _endSec : _totalSec;
        float newVal = Math.Max(0f, _timeDragStartVal + steps * stepSize);
        if (displayEnd > 0f) newVal = Math.Min(newVal, displayEnd - 0.1f);

        if (_state != PadPlayState.Idle)
        {
            // 再生中: シーク
            CurrentTimeBox.Text = FormatTimeFixed(newVal);
            if (_totalSec > 0f)
                SeekRequested?.Invoke(this, newVal / _totalSec);
        }
        else
        {
            // アイドル: 表示のみ（詳細設定の再生開始位置には反映しない）
            if (Math.Abs(newVal - _startSec) > 0.05f)
            {
                _startSec = newVal;
                CurrentTimeBox.Text = FormatTimeFixed(newVal);
            }
        }
        e.Handled = true;
    }

    private void CurrentTimeBox_MouseUp(object sender, MouseButtonEventArgs e)
    {
        CurrentTimeBox.ReleaseMouseCapture();
        if (_timeDragging)
        {
            if (_isSlideShowPad)
                CommitSlideShowPos();
            else if (_state == PadPlayState.Idle)
            {
                // ドラッグは表示のみ（再生開始位置には反映しない）
            }
            else if (_totalSec > 0f)
            {
                // 再生中: 最終シーク確定
                string raw = ToHalfWidth(CurrentTimeBox.Text).Trim();
                if (TryParseSimpleTime(raw, out float secs))
                {
                    float displayEnd = _endSec > 0f ? _endSec : _totalSec;
                    secs = Math.Clamp(secs, 0f, displayEnd > 0f ? displayEnd - 0.1f : _totalSec);
                    SeekRequested?.Invoke(this, secs / _totalSec);
                }
            }
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (_state != PadPlayState.Idle)
        {
            // 再生中の単純クリック（ドラッグなし）→ フォーカスを解除
            Keyboard.ClearFocus();
        }
        _timeDragging = false;
    }

    private void CurrentTimeBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        float step = e.Delta > 0 ? (shift ? 10f : 1f) : (shift ? -10f : -1f);
        float displayEnd = _endSec > 0f ? _endSec : _totalSec;

        if (_isSlideShowPad)
        {
            if (_slidePos > 0)
            {
                CurrentTimeBox.Text = Math.Clamp(_slidePos + (int)step, 1, Math.Max(1, _slideCount)).ToString();
                CommitSlideShowPos();
            }
            e.Handled = true;
            return;
        }

        if (_state != PadPlayState.Idle)
        {
            // 再生中: 現在位置を基準にホイールシーク
            StepPlayPosition(step);
            e.Handled = true;
            return;
        }

        // アイドル時: 表示のみ（詳細設定の再生開始位置には反映しない）
        float cap = displayEnd;
        float newVal2 = Math.Max(0f, _startSec + step);
        if (cap > 0f) newVal2 = Math.Min(newVal2, cap - 0.1f);
        _startSec = newVal2;
        CurrentTimeBox.Text = FormatTimeFixed(newVal2);
        e.Handled = true;
    }

    /// <summary>再生中・一時停止中のパッドの再生位置を step 秒だけ動かす（ホイール・カーソルキー左右）。停止中は何もしない。</summary>
    public void StepPlayPosition(float step)
    {
        if (_state == PadPlayState.Idle || _totalSec <= 0f) return;
        float displayEnd = _endSec > 0f ? _endSec : _totalSec;
        float currentSec = Math.Clamp(_progress * _totalSec, 0f, displayEnd);
        float newVal = Math.Max(0f, currentSec + step);
        newVal = Math.Min(newVal, displayEnd - 0.1f);
        CurrentTimeBox.Text = FormatTimeFixed(newVal);
        _progress = newVal / _totalSec; // 押し続けたとき、次の表示更新を待たずに続きから動かす
        SeekRequested?.Invoke(this, _progress);
    }

    private void CommitTimeBox()
    {
        string raw = ToHalfWidth(CurrentTimeBox.Text).Trim();
        if (TryParseSimpleTime(raw, out float secs))
        {
            float cap = _endSec > 0f ? _endSec : _totalSec;
            secs = Math.Max(0f, secs);
            if (cap > 0f) secs = Math.Min(secs, cap - 0.1f);
            _startSec = secs; // ローカル表示値のみ更新（padSettingsには反映しない）
        }
        CurrentTimeBox.Text = FormatTimeFixed(_startSec);
    }

    private static bool TryParseSimpleTime(string s, out float secs)
    {
        secs = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();
        int colonIdx = s.IndexOf(':');
        if (colonIdx >= 0)
        {
            string mStr = s[..colonIdx].Trim();
            string sStr = s[(colonIdx + 1)..].Trim();
            if (int.TryParse(mStr, out int m) && int.TryParse(sStr, out int sec))
            {
                secs = m * 60f + sec;
                return secs >= 0;
            }
            return false;
        }
        if (float.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float plain))
        {
            secs = plain;
            return secs >= 0;
        }
        return false;
    }

    // ------------------------------------------------------------------

    private static string ToHalfWidth(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c >= '！' && c <= '～') sb.Append((char)(c - 0xFEE0));
            else if (c == '　') sb.Append(' ');
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private void CommitVolumeLabel()
    {
        string raw = ToHalfWidth(VolumeLabel.Text).TrimEnd('%').Trim();
        if (!int.TryParse(raw, out int val) || val < 0 || val > 500)
            val = _padGainInt;
        val = Math.Clamp(val, 0, 500);
        VolumeLabel.Text = val.ToString() + "%";
        if (val != _padGainInt)
        {
            _padGainInt = val;
            PadVolumeChanged?.Invoke(this, val);
        }
    }

    // ------------------------------------------------------------------

    private void CycleAfterPlayback()
    {
        _afterPlayback = GetNextAfterPlayback(_afterPlayback);
        UpdateAfterPlaybackIcon();
        AfterPlaybackChanged?.Invoke(this, _afterPlayback);
    }

    // 一時停止バッジ（‖）の ON/OFF。SE・静止画は一時停止がないため変わらない
    private void CycleTapBehavior()
    {
        bool noPause = _category == AudioCategory.SE || _isImagePad;
        TapBehavior next = _tapBehavior == TapBehavior.Stop && !noPause ? TapBehavior.PauseResume : TapBehavior.Stop;
        if (next == _tapBehavior) return;
        _tapBehavior = next;
        UpdateTapBehaviorIcon();
        TapBehaviorChanged?.Invoke(this, next);
    }

    private void UpdateTapBehaviorIcon()
    {
        bool isSE = _category == AudioCategory.SE;
        TapBehaviorMark.Visibility = isSE ? Visibility.Hidden : Visibility.Visible;
        if (!isSE)
        {
            // ON（再生中タップで一時停止）は緑、OFF（停止）は ＜ ＞ の OFF と同じ薄い色
            var brush = _tapBehavior == TapBehavior.PauseResume ? BrushTapPause : BrushFadeInOff;
            TapPauseBarL.Fill = brush;
            TapPauseBarR.Fill = brush;
        }
    }

    private AfterPlaybackBehavior GetNextAfterPlayback(AfterPlaybackBehavior current)
    {
        // 静止画にした動画（PIC）は「最終フレームで止める」固定
        if (!_isImagePad && _category == AudioCategory.Picture && PadSettings.IsStillFramePos(_syncedStartSec, _endSec))
            return AfterPlaybackBehavior.FreezeLastFrame;
        var next = current switch
        {
            AfterPlaybackBehavior.Stop            => AfterPlaybackBehavior.FreezeLastFrame,
            AfterPlaybackBehavior.FreezeLastFrame => AfterPlaybackBehavior.Loop,
            AfterPlaybackBehavior.Loop            => AfterPlaybackBehavior.PlayNext,
            _                                     => AfterPlaybackBehavior.Stop
        };
        bool isVideo = !_isImagePad && (_category == AudioCategory.Movie || _category == AudioCategory.Picture);
        if (next == AfterPlaybackBehavior.FreezeLastFrame && !isVideo)
            return GetNextAfterPlayback(next);
        // スライドショーはループできる（v2.9.5〜。ループしなければ 1 周で終わる）
        if (next == AfterPlaybackBehavior.Loop && (_category == AudioCategory.SE || (_isImagePad && !_isSlideShowPad)))
            return GetNextAfterPlayback(next);
        // 次の同じカテゴリを再生: SE は不可。表示時間（終了位置）が空欄の静止画は終わらないので不可（スライドショーは 1 周で終わるので可）
        if (next == AfterPlaybackBehavior.PlayNext && (_category == AudioCategory.SE || (_isImagePad && !_isSlideShowPad && _endSec <= 0f)))
            return GetNextAfterPlayback(next);
        return next;
    }

    private void UpdateFadeInIcon()
    {
        IconFadeIn.Stroke  = _fadeIn  ? BrushFadeInOn : BrushFadeInOff;
        IconFadeOut.Stroke = _fadeOut ? BrushFadeInOn : BrushFadeInOff;
    }

    /// <summary>静止画にした動画（PIC。v3.2.25〜 再生終了位置での挙動は、ただの静止画と同じく「そのまま終了」でグレーに見せる）</summary>
    private bool IsStillVideo => !_isImagePad && _category == AudioCategory.Picture && PadSettings.IsStillFramePos(_syncedStartSec, _endSec);

    private void UpdateAfterPlaybackIcon()
    {
        IconStop.Visibility   = Visibility.Collapsed;
        IconFreeze.Visibility = Visibility.Collapsed;
        IconLoop.Visibility   = Visibility.Collapsed;
        IconNext.Visibility   = Visibility.Collapsed;
        switch (IsStillVideo ? AfterPlaybackBehavior.Stop : _afterPlayback)
        {
            case AfterPlaybackBehavior.PlayNext:
                IconNext.Visibility = Visibility.Visible; break;
            case AfterPlaybackBehavior.FreezeLastFrame:
                IconFreeze.Visibility = Visibility.Visible; break;
            case AfterPlaybackBehavior.Loop:
                IconLoop.Visibility = Visibility.Visible; break;
            default:
                IconStop.Visibility = Visibility.Visible; break;
        }
        // 選び替えられないとき（表示時間が空の静止画は「そのまま終了」だけ）はグレー（v2.3.16〜）
        IconStop.Fill = GetNextAfterPlayback(_afterPlayback) == _afterPlayback ? BrushFadeInOff : BrushKeyGray;
    }

    // 枠の太さを変えても中身の位置・大きさが変わらないよう、太くなった分は外側（BorderRoot の Margin）に広げる
    private const double BorderOuterSpace = 3.5; // Margin + 通常時の枠（2 + 1.5）
    private void SetBorderThickness(Thickness t)
    {
        BorderRoot.BorderThickness = t;
        BorderRoot.Margin = new Thickness(BorderOuterSpace - t.Left);
    }

    public void SetKey(string label) => KeyLabel.Text = label;

    // スライドショーのパッドは、時間の欄に「番目/枚数」を出す（v2.9.4〜。v2.9.2〜v2.9.3 は音量の欄）。
    // スライドショーには再生時間がないため。表示中は番目を変えるとその番目から再生する。表示していないときは「-/枚数」
    private bool    _isSlideShowPad;
    private bool    _volumeIsLabel;  // 音量の欄にスライドショーの「SLIDE」を出している（v2.9.6〜）
    private bool    _rotateLabel;    // 音量の場所に PIC の回転ボタン（RotateBadge）を出す（v3.0.2〜）
    private int     _rotationDeg;
    private string? _slideCheckedPath;
    private int     _slidePos, _slideCount;

    /// <summary>スライドショーのフォルダのパッドなら true（UpdateState でファイルが変わったときだけ調べる）</summary>
    public bool IsSlideShowPad => _isSlideShowPad;

    /// <summary>スライドショーの番目（表示していなければ 0）と枚数（分からなければ 0）を時間の欄に出す</summary>
    public void SetSlideShowCounter(int pos, int count)
    {
        if (_slidePos == pos && _slideCount == count) return;
        _slidePos   = pos;
        _slideCount = count;
        if (_isSlideShowPad) UpdateSlideShowTimeLabel();
    }

    private string SlideShowPosText() => _slidePos > 0 ? _slidePos.ToString() : "-";

    private void UpdateSlideShowTimeLabel()
    {
        if (_slideCount <= 0 && _slidePos <= 0)
        {
            TimePanel.Visibility = Visibility.Collapsed;
            return;
        }
        TimePanel.Visibility = Visibility.Visible;
        CurrentTimeBox.Width = double.NaN; // 番目は桁数が変わるので中身に合わせる（時間は 40 固定の右寄せ）
        if (!CurrentTimeBox.IsKeyboardFocused && !_timeDragging) CurrentTimeBox.Text = SlideShowPosText();
        TotalTimeLabel.Text = " / " + (_slideCount > 0 ? _slideCount.ToString() : "-");
        CurrentTimeBox.IsReadOnly = _slidePos <= 0;
        CurrentTimeBox.Cursor = _slidePos > 0 ? Cursors.SizeNS : Cursors.Arrow;
    }

    private void CommitSlideShowPos()
    {
        if (_slidePos <= 0) { CurrentTimeBox.Text = SlideShowPosText(); return; }
        string raw = ToHalfWidth(CurrentTimeBox.Text);
        int slash = raw.IndexOf('/');
        if (slash >= 0) raw = raw[..slash];
        if (!int.TryParse(raw.Trim(), out int val)) val = _slidePos;
        val = Math.Clamp(val, 1, Math.Max(1, _slideCount));
        if (val != _slidePos)
        {
            _slidePos = val;
            SlideShowJumpRequested?.Invoke(this, val);
        }
        CurrentTimeBox.Text = SlideShowPosText();
    }

    public void UpdateState(PadPlayState state, float progress, PadSettings? settings, float fadeGain = 1f, float totalSec = 0f, bool imageDisplaying = false, float imageFadeGain = -1f, bool isMissing = false, bool isPreparingVideo = false)
    {
        int newGainInt = settings != null ? Math.Clamp((int)Math.Round(settings.PadGain * 100), 0, 500) : 100;
        bool fileExists = settings != null && !string.IsNullOrEmpty(settings.FilePath);
        float newStartSec = settings?.StartPositionSec ?? 0f;
        float newEndSec   = settings?.EndPositionSec   ?? -1f;
        // スライドショーのフォルダか（フォルダの有無を毎回調べないよう、ファイルが変わったときだけ）
        string? path = settings?.FilePath;
        bool slideChanged = false;
        if (!string.Equals(_slideCheckedPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _slideCheckedPath = path;
            bool isSlide = PadSettings.IsSlideShowPath(path);
            slideChanged = isSlide != _isSlideShowPad;
            _isSlideShowPad = isSlide;
        }
        TapBehavior newTap = settings?.TapBehavior ?? TapBehavior.Stop;
        bool newBlinkPhase = (Environment.TickCount64 / 500) % 2 == 0;
        bool startSecChanged = Math.Abs(_syncedStartSec - newStartSec) > 0.05f;
        bool wasUninitialized = !_initialized;
        bool changed = !_initialized ||
                       _state != state ||
                       _tapBehavior != newTap ||
                       _imageDisplaying != imageDisplaying ||
                       Math.Abs(_imageFadeGain - imageFadeGain) > 0.01f ||
                       (settings != null && _category != settings.Category) ||
                       (settings != null && _afterPlayback != settings.AfterPlayback) ||
                       (settings != null && _fadeIn != settings.FadeIn) ||
                       (settings != null && _fadeOut != settings.FadeOut) ||
                       (settings?.IsVideo == true && totalSec > 0f
                           ? (int)(progress * totalSec) != (int)(_progress * _totalSec)
                           : Math.Abs(_progress - progress) > 0.001f) ||
                       Math.Abs(_totalSec - totalSec) > 0.5f ||
                       startSecChanged ||
                       Math.Abs(_endSec   - newEndSec)   > 0.05f ||
                       (state == PadPlayState.FadingOut && Math.Abs(_fadeGain - fadeGain) > 0.01f) ||
                       _isMissing != isMissing ||
                       slideChanged ||
                       _isPreparingVideo != isPreparingVideo ||
                       (isMissing && _blinkPhase != newBlinkPhase) ||
                       state == PadPlayState.Paused;
        _initialized = true;

        var prevState = _state;
        _state = state;
        _tapBehavior = newTap;
        _fadeGain = fadeGain;
        _imageDisplaying = imageDisplaying;
        _imageFadeGain = imageFadeGain;
        _isMissing = isMissing;
        _isPreparingVideo = isPreparingVideo;
        // 再生中の枠の色は黄色（v2.3.0 までの「連続再生」の紫は廃止）
        const byte pr = 0xFF, pg = 0xD7, pb = 0x00;
        var brushPlay = BrushBorderPlay;
        _blinkPhase = newBlinkPhase;
        _syncedStartSec = newStartSec; // padSettings値を常に追跡（!changedでも更新）

        if (settings != null)
        {
            _category = settings.Category;
            _afterPlayback = settings.AfterPlayback;
            _fadeIn = settings.FadeIn;
            _fadeOut = settings.FadeOut;
            string label = settings.CustomLabel
                ?? System.IO.Path.GetFileNameWithoutExtension(settings.FilePath ?? "");
            string displayName = string.IsNullOrEmpty(label) ? "---" : label;
            FileNameLabel.Text = isPreparingVideo ? "準備中..."
                                 : isMissing      ? $"[未リンク] {displayName}"
                                 : displayName;

            CategoryLabel.Text = settings.Category switch
            {
                AudioCategory.BGM   => "BGM",
                AudioCategory.SE      => "SE",
                AudioCategory.Picture => "PIC",
                _                     => "MOV"
            };
            CategoryLabel.Foreground = settings.Category switch
            {
                AudioCategory.BGM   => BrushCatBgm,
                AudioCategory.SE      => BrushCatSe,
                AudioCategory.Picture => BrushCatPic,
                _                     => BrushCatMovie
            };

            if (_padBgColor != settings.PadBackgroundColor)
            {
                _padBgColor = settings.PadBackgroundColor;
                ContentBg.Background = string.IsNullOrEmpty(_padBgColor)
                    ? BrushPadDefault
                    : new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(_padBgColor));
                DeadZone.Background = ContentBg.Background;
            }

            // 音量表示更新（入力中は上書きしない）。IsFocused は Enter で確定したあとも残るので
            // キーボードフォーカスで見る（v2.4.1〜。直打ちのあとの Undo が表示に出なかった）
            // PIC は音が出ないので音量を出さない。スライドショーは代わりに「SLIDE」（変えられない、v2.9.6〜）、
            // 静止画・音無し動画は回転ボタン（クリックで右に 90°、Shift+クリックで左に 90°、v3.0.2〜）
            bool isPic      = settings.Category == AudioCategory.Picture;
            bool slideLabel = isPic && _isSlideShowPad;
            _rotateLabel    = isPic && !_isSlideShowPad;
            int  rot        = PadSettings.NormalizeRotation(settings.RotationDeg);
            if (slideLabel != _volumeIsLabel)
            {
                _volumeIsLabel = slideLabel;
                _hasFile = !fileExists; // 音量の表示に戻すときに書き直させる
                VolumeLabel.IsReadOnly = slideLabel;
                VolumeLabel.Cursor     = slideLabel ? Cursors.Arrow : Cursors.SizeNS;
                if (slideLabel) VolumeLabel.Text = "SLIDE";
            }
            _rotationDeg = rot; // マウスを乗せたときの説明に出す
            if (!VolumeLabel.IsKeyboardFocused && !slideLabel)
            {
                if (_hasFile != fileExists || _padGainInt != newGainInt)
                {
                    _hasFile = fileExists;
                    _padGainInt = newGainInt;
                    VolumeLabel.Text = _padGainInt.ToString() + "%";
                }
            }
            VolumeLabel.Visibility = fileExists && (!isPic || slideLabel) ? Visibility.Visible : Visibility.Collapsed;
            RotateBadge.Visibility = fileExists && _rotateLabel ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            FileNameLabel.Text = "---";
            _hasFile = false;
            VolumeLabel.Visibility = Visibility.Collapsed;
            RotateBadge.Visibility = Visibility.Collapsed;
        }

        if (!changed) { if (IsMouseOver) RefreshHoverFrames(); return; }
        _progress  = progress;
        _totalSec  = totalSec;
        // padSettings変更・初期化・再生→アイドル遷移時のみローカル表示値をリセット
        if (wasUninitialized || startSecChanged || (state == PadPlayState.Idle && prevState != PadPlayState.Idle))
            _startSec = newStartSec;
        _endSec    = newEndSec;

        bool playing = state != PadPlayState.Idle;

        // デッドゾーンはパッド背景色と同一（TapBehavior表示はカテゴリ右の ‖ バッジ）
        DeadZone.Background = ContentBg.Background;

        // ボーダー色・テキスト色（ショートカットキーのバッジは状態によらず同じ。枠はマウスオーバーの枠に使う、v2.5.1〜）
        if (isPreparingVideo)
        {
            // 動画バッファリング中: グレーボーダー（準備中）
            BorderRoot.BorderBrush     = BrushBorderNormal;
            SetBorderThickness(new Thickness(1.5));
            FileNameLabel.Foreground   = BrushTextNormal;
        }
        else if (isMissing)
        {
            // 未リンク: 赤点滅
            BorderRoot.BorderBrush     = newBlinkPhase ? BrushBorderMissing : BrushBorderNormal;
            SetBorderThickness(newBlinkPhase ? new Thickness(2.5) : new Thickness(1.5));
            FileNameLabel.Foreground   = BrushTextNormal;
        }
        else if (imageFadeGain >= 0f)
        {
            // 静止画フェードアウト中: 黄色→グレー補間
            float g = Math.Clamp(imageFadeGain, 0f, 1f);
            byte br = Lerp(0x55, pr, g); byte bg2 = Lerp(0x55, pg, g); byte bb = Lerp(0x55, pb, g);
            BorderRoot.BorderBrush = new SolidColorBrush(Color.FromRgb(br, bg2, bb));
            SetBorderThickness(new Thickness(2.5));
            FileNameLabel.Foreground = BrushTextNormal;
        }
        else if (imageDisplaying)
        {
            // 静止画表示中: 黄色ボーダー
            BorderRoot.BorderBrush = brushPlay;
            SetBorderThickness(new Thickness(2.5));
            FileNameLabel.Foreground = BrushTextNormal;
        }
        else if (state == PadPlayState.FadingOut)
        {
            float g = Math.Clamp(fadeGain, 0f, 1f);
            byte br = Lerp(0x55, pr, g); byte bg2 = Lerp(0x55, pg, g); byte bb = Lerp(0x55, pb, g);
            BorderRoot.BorderBrush = new SolidColorBrush(Color.FromRgb(br, bg2, bb));
            SetBorderThickness(new Thickness(2.5));
            FileNameLabel.Foreground = BrushTextNormal;
        }
        else if (state == PadPlayState.Paused)
        {
            // 一時停止中: 黄色⇔グレー じんわり点滅（サイン波 1秒周期）
            float t = (float)(Environment.TickCount64 % 1000) / 1000.0f;
            float gain = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * t));
            byte br = Lerp(0x55, pr, gain);
            byte bg2 = Lerp(0x55, pg, gain);
            byte bb = Lerp(0x55, pb, gain);
            BorderRoot.BorderBrush     = new SolidColorBrush(Color.FromRgb(br, bg2, bb));
            SetBorderThickness(new Thickness(2.5));
            FileNameLabel.Foreground   = BrushTextNormal;
        }
        else
        {
            BorderRoot.BorderBrush = playing ? brushPlay : BrushBorderNormal;
            SetBorderThickness(playing ? new Thickness(2.5) : new Thickness(1.5));
            FileNameLabel.Foreground = BrushTextNormal;
        }
        ProgressBar.Fill    = playing ? BrushProgressPlay : BrushProgress;
        ProgressBar.Opacity = (state == PadPlayState.FadingOut) ? Math.Clamp(fadeGain, 0f, 1f) : 1.0;

        UpdateProgress();
        bool isImgPad = settings != null && !string.IsNullOrEmpty(settings.FilePath)
                        && (ImageExts.Contains(System.IO.Path.GetExtension(settings.FilePath)) || _isSlideShowPad);
        _isImagePad = isImgPad;
        UpdateAfterPlaybackIcon();
        // 静止画も常に表示（v2.3.16〜。表示時間がなければ「そのまま終了」だけで押しても変わらない。v2.3.15 までは隠していた）
        AfterPlaybackBadge.Visibility = Visibility.Visible;
        UpdateFadeInIcon();
        UpdateTapBehaviorIcon();
        UpdateTimeLabel(state, progress, totalSec, _startSec, newEndSec);
        RefreshHoverFrames();
    }

    private void ShowSeekDragDisplay()
    {
        float displayEnd = _endSec > 0f ? _endSec : _totalSec;
        if (displayEnd <= 0f) return;
        float currentSec = Math.Clamp(_seekDragFraction * _totalSec, 0f, displayEnd);
        if (!CurrentTimeBox.IsFocused)
            CurrentTimeBox.Text = FormatTimeFixed(currentSec);
        double w = _padWidth * Math.Clamp(_seekDragFraction, 0f, 1f);
        ProgressBar.Width = double.IsNaN(w) || w < 0 ? 0 : w;
    }

    private static string FormatTimeFixed(float secs)
    {
        if (secs < 0) secs = 0;
        int totalSec = (int)Math.Round(secs);
        int m = totalSec / 60;
        int s = totalSec % 60;
        return m < 10 ? $" {m}:{s:00}" : $"{m}:{s:00}";
    }

    private void UpdateTimeLabel(PadPlayState state, float progress, float totalSec, float startSec, float endSec)
    {
        if (_seekDragging) return;
        if (_isSlideShowPad) { UpdateSlideShowTimeLabel(); return; }
        float displayEnd = endSec > 0f ? endSec : totalSec;
        if (displayEnd <= 0f)
        {
            TimePanel.Visibility = Visibility.Collapsed;
            return;
        }

        TimePanel.Visibility = Visibility.Visible;
        CurrentTimeBox.Width = 40;
        float displayCurrent = state == PadPlayState.Idle
            ? startSec
            : Math.Clamp(progress * totalSec, 0f, displayEnd);

        bool idle = state == PadPlayState.Idle;
        // アイドル時のテキスト入力中は上書きしない。再生中は常に更新（フォーカス残留による停止を防ぐ）。
        if (!idle || !CurrentTimeBox.IsFocused)
            CurrentTimeBox.Text = FormatTimeFixed(displayCurrent);
        TotalTimeLabel.Text = "/" + FormatTimeFixed(displayEnd);

        CurrentTimeBox.IsReadOnly = !idle; // テキスト直接入力はアイドル時のみ
        CurrentTimeBox.Cursor = Cursors.SizeNS;
    }

    private void UpdateProgress()
    {
        if (_seekDragging) return;
        double w = _padWidth * Math.Clamp(_progress, 0f, 1f);
        ProgressBar.Width = double.IsNaN(w) || w < 0 ? 0 : w;
    }

    public void ClearState()
    {
        _state = PadPlayState.Idle;
        _progress = 0f;
        _padBgColor = null;
        _hasFile = false;
        ContentBg.Background = BrushPadDefault;
        DeadZone.Background = BrushPadDefault;
        BorderRoot.BorderBrush = BrushBorderNormal;
        SetBorderThickness(new Thickness(1.5));
        FileNameLabel.Text = "---";
        FileNameLabel.Foreground = BrushTextNormal;
        ProgressBar.Width   = 0;
        ProgressBar.Opacity = 1.0;
        VolumeLabel.Visibility = Visibility.Collapsed;
        RotateBadge.Visibility = Visibility.Collapsed;
        TimePanel.Visibility   = Visibility.Collapsed;
    }
}

