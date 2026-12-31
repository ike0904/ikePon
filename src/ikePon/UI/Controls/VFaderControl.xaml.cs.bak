using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ikePon.UI.Controls;

public partial class VFaderControl : UserControl
{
    // 0-127 linear scale: 100 = unity gain (±0dB)
    private const double SLIDER_MAX  = 127.0;
    private const double SLIDER_ZERO = 100.0;  // ±0dB position

    public const double FaderMax = SLIDER_MAX / SLIDER_ZERO;  // ≈1.27

    private const double ThumbHalf = 10.0;

    private float?[] _memories = new float?[4]; // slot 3 は未使用（MU button に変更）
    private bool _suppressEvent;
    private bool _isMuted;
    private bool _isTalkMode;
    private bool _isTalkOn;
    private long _lastWheelTick;

    // アニメーション
    private readonly DispatcherTimer _animTimer;
    private double _animFrom;
    private double _animTarget;
    private double _animDuration;
    private DateTime _animStartTime;

    private static readonly SolidColorBrush BrushMemStored       = new(Color.FromRgb(0xFF, 0xAA, 0x00));
    private static readonly SolidColorBrush BrushMemEmpty        = new(Color.FromRgb(0x2E, 0x2E, 0x2E));
    private static readonly SolidColorBrush BrushMemText         = new(Color.FromRgb(0x66, 0x66, 0x66));
    private static readonly SolidColorBrush BrushMuteInactive    = new(Color.FromRgb(0x3A, 0x0E, 0x0E)); // CutOut と同じ暗赤
    private static readonly SolidColorBrush BrushMuteInactiveBd  = new(Color.FromRgb(0x7A, 0x2A, 0x2A));
    private static readonly SolidColorBrush BrushMemTextMatch    = new(Colors.White);
    private static readonly SolidColorBrush BrushMemTextReg      = new(Colors.White);
    private static readonly SolidColorBrush BrushMemRegistered   = new(Color.FromRgb(0x0E, 0x22, 0x3A)); // 青
    private static readonly SolidColorBrush BrushMemBorderYellow = new(Color.FromRgb(0xFF, 0xD7, 0x00));
    private static readonly SolidColorBrush BrushMemBorderEmpty  = new(Color.FromRgb(0x44, 0x44, 0x44));
    private static readonly SolidColorBrush BrushTalkInactive    = new(Color.FromRgb(0x0E, 0x1E, 0x3A)); // MU の青版
    private static readonly SolidColorBrush BrushTalkInactiveBd  = new(Color.FromRgb(0x2A, 0x4A, 0x7A));
    private static readonly SolidColorBrush BrushThumbNormal     = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush BrushTrackNormal     = new(Color.FromRgb(0x18, 0x18, 0x18));
    private static readonly SolidColorBrush BrushTrackNormalBd   = new(Color.FromRgb(0x3A, 0x3A, 0x3A));
    private static readonly SolidColorBrush BrushTalkThumb       = new(Color.FromRgb(0x2F, 0x5A, 0x9A)); // TALK つまみ（青）
    private static readonly SolidColorBrush BrushTalkTrack       = new(Color.FromRgb(0x10, 0x22, 0x44)); // TALK トラック
    private static readonly SolidColorBrush BrushTalkTrackBd     = new(Color.FromRgb(0x2A, 0x4A, 0x7A));
    private static readonly SolidColorBrush BrushScaleGray       = new(Color.FromRgb(0xAA, 0xAA, 0xAA));
    private static readonly SolidColorBrush BrushScaleWhite      = new(Color.FromRgb(0xFF, 0xFF, 0xFF));

    public event EventHandler<double>? VolumeChanged;
    /// <summary>マウスが乗った部品の説明（離れたら null。v2.5.6〜 右上の MIDI モニターの場所に出す）</summary>
    public event EventHandler<string?>? HintChanged;
    public event EventHandler? FaderDragStarted;
    public event EventHandler<(int slot, bool quick)>? MemoryRecall;
    public event EventHandler<(int slot, double gain)>? MemoryRegisterRequested;
    public event EventHandler<bool>? MuteChanged;
    public event EventHandler<bool>? TalkChanged;
    /// <summary>「押している間だけON」モードで画面の TALK ボタンが押された(true)/離された(false)</summary>
    public event EventHandler<bool>? TalkHoldChanged;
    /// <summary>TALK ボタン右クリックでモードが選ばれた（true = 押している間だけON）</summary>
    public event EventHandler<bool>? TalkMomentaryRequested;

    public string Label { get => FaderLabel.Text; set => FaderLabel.Text = value; }
    public System.Windows.Media.Brush LabelBrush { get => FaderLabel.Foreground; set => FaderLabel.Foreground = value; }

    public double Value
    {
        get => SliderToGain(FaderSlider.Value);
        set
        {
            _suppressEvent = true;
            FaderSlider.Value = Math.Round(Math.Clamp(GainToSlider(value), 0, SLIDER_MAX));
            _suppressEvent = false;
        }
    }

    public bool IsMuted => _isMuted;

    /// <summary>ラベルを色違いの部分文字列で構成する（例: "MOV" をピンク、"/BGM" を青）。</summary>
    public void SetLabelRuns(params (string text, Brush brush)[] runs)
    {
        FaderLabel.Inlines.Clear();
        foreach (var (text, brush) in runs)
            FaderLabel.Inlines.Add(new System.Windows.Documents.Run(text) { Foreground = brush });
    }

    // ------------------------------------------------------------------
    // TALK モード: メモリ/MU の代わりに TALK ボタンを表示し、フェーダーを一回り小さくする
    // ------------------------------------------------------------------
    public bool IsTalkMode
    {
        get => _isTalkMode;
        set
        {
            _isTalkMode = value;
            MemGrid.Visibility   = value ? Visibility.Hidden : Visibility.Visible; // 高さは確保して他フェーダーと揃える
            TalkPanel.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            // ラベル「TALK」はほかの列と同じ場所に出す（v2.5.6〜。v2.5.5 まではボタンに TALK と書いてラベルは非表示）
            // 大きさ・長さは他フェーダーと同じ。色（青系）で区別する
            FaderSlider.Background  = value ? BrushTalkThumb   : BrushThumbNormal;
            FaderSlider.Foreground  = value ? BrushTalkTrack   : BrushTrackNormal;
            FaderSlider.BorderBrush = value ? BrushTalkTrackBd : BrushTrackNormalBd;
            UpdateTalkButton();
            DrawScale();
        }
    }

    public bool IsTalkOn => _isTalkOn;

    /// <summary>true の間はボタン・MIDI からの TALK トグルを受け付けない（フットスイッチ「押している間だけ ON」用）</summary>
    public bool IsTalkLocked { get; set; }

    public void ToggleTalk()
    {
        if (!_isTalkMode || IsTalkLocked) return;
        SetTalkOn(!_isTalkOn);
    }

    public void SetTalkOn(bool on)
    {
        if (!_isTalkMode || _isTalkOn == on) return;
        _isTalkOn = on;
        UpdateTalkButton();
        TalkChanged?.Invoke(this, _isTalkOn);
    }

    /// <summary>トークボタンモード（true = 押している間だけON）。右クリックメニューの ✓ と画面ボタンの動作に反映</summary>
    public bool IsTalkMomentary
    {
        get => _isTalkMomentary;
        set { _isTalkMomentary = value; UpdateTalkModeButtons(); RaiseHint(); }
    }
    private bool _isTalkMomentary;

    // トークボタンモードのボタン（v2.5.9〜。右クリックのメニューと同じ）
    private void TalkModeToggle_Click(object sender, RoutedEventArgs e) => TalkMomentaryRequested?.Invoke(this, false);
    private void TalkModeHold_Click(object sender, RoutedEventArgs e)   => TalkMomentaryRequested?.Invoke(this, true);

    private void UpdateTalkModeButtons()
    {
        foreach (var (btn, on) in new[] { (TalkModeToggleBtn, !_isTalkMomentary), (TalkModeHoldBtn, _isTalkMomentary) })
        {
            // パッドのフェードインバッジと同じ灰色の地。選んでいる方は黄枠・白文字（v3.1.2〜）
            btn.Background  = on ? BrushTalkModeOnBg : BrushTalkModeOffBg;
            btn.BorderBrush = on ? BrushMemBorderYellow : Brushes.Transparent;
            btn.Foreground  = on ? BrushMemTextMatch : BrushTalkModeOff;
        }
    }

    private static readonly SolidColorBrush BrushTalkModeOff   = new(Color.FromRgb(0x88, 0x88, 0x88));
    private static readonly SolidColorBrush BrushTalkModeOffBg = new(Color.FromRgb(0x44, 0x44, 0x44));
    private static readonly SolidColorBrush BrushTalkModeOnBg  = new(Color.FromRgb(0x55, 0x48, 0x10));

    private bool _talkMouseHolding;

    private void Talk_Click(object sender, RoutedEventArgs e)
    {
        if (IsTalkMomentary) return;  // 押している間だけ ON のときは MouseDown/Up で処理
        ToggleTalk();
    }

    private void Talk_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsTalkMomentary || _talkMouseHolding) return;
        _talkMouseHolding = true;
        TalkHoldChanged?.Invoke(this, true);
    }

    private void Talk_MouseUp(object sender, MouseButtonEventArgs e) => EndTalkMouseHold();
    private void Talk_LostMouseCapture(object sender, MouseEventArgs e) => EndTalkMouseHold();

    private void EndTalkMouseHold()
    {
        if (!_talkMouseHolding) return;
        _talkMouseHolding = false;
        TalkHoldChanged?.Invoke(this, false);
    }

    // 右クリックのモードメニューは廃止（v2.5.10〜。上の段の 切替 / 押す間 で選ぶ）
    private void Talk_RightClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    /// <summary>隣のフェーダーとつなげて表示する（境界側の枠線と角丸を消す）</summary>
    public void JoinBorder(bool left, bool right)
    {
        var t = RootBorder.BorderThickness;
        RootBorder.BorderThickness = new Thickness(left ? 0 : t.Left, t.Top, right ? 0 : t.Right, t.Bottom);
        var r = RootBorder.CornerRadius;
        RootBorder.CornerRadius = new CornerRadius(left ? 0 : r.TopLeft, right ? 0 : r.TopRight,
                                                   right ? 0 : r.BottomRight, left ? 0 : r.BottomLeft);
        _normalBorderThickness = RootBorder.BorderThickness;
    }

    private Thickness _normalBorderThickness = new(1);
    private static readonly Thickness BasePadding = new(4, 8, 4, 6);  // XAML の RootBorder と同じ

    private void UpdateTalkButton()
    {
        TalkBtn.Background      = BrushTalkInactive;
        TalkBtn.BorderBrush     = _isTalkOn ? BrushMemBorderYellow : BrushTalkInactiveBd;
        TalkBtn.BorderThickness = new Thickness(_isTalkOn ? 2.5 : 1);
        // TALK 中はフェーダーを含めた縦の列全体を警告色（赤）に（v3.1.2〜。隣とつないだ側の枠も出す）
        bool warn = _isTalkMode && _isTalkOn;
        RootBorder.Background      = warn ? BrushTalkWarnBg : BrushStripBg;
        RootBorder.BorderBrush     = warn ? BrushTalkWarnBd : BrushStripBd;
        var t = warn ? new Thickness(2) : _normalBorderThickness;
        RootBorder.BorderThickness = t;
        // 枠が太くなった分だけ内側の余白を減らして、中身が動かないようにする
        RootBorder.Padding = new Thickness(BasePadding.Left   + _normalBorderThickness.Left   - t.Left,
                                           BasePadding.Top    + _normalBorderThickness.Top    - t.Top,
                                           BasePadding.Right  + _normalBorderThickness.Right  - t.Right,
                                           BasePadding.Bottom + _normalBorderThickness.Bottom - t.Bottom);
    }

    private static readonly SolidColorBrush BrushStripBg    = new(Color.FromRgb(0x25, 0x25, 0x25));
    private static readonly SolidColorBrush BrushStripBd    = new(Color.FromRgb(0x38, 0x38, 0x38));
    private static readonly SolidColorBrush BrushTalkWarnBg = new(Color.FromRgb(0x6E, 0x14, 0x14));
    private static readonly SolidColorBrush BrushTalkWarnBd = new(Color.FromRgb(0xFF, 0x46, 0x46));

    public void SetMuted(bool value)
    {
        if (_isMuted == value) return;
        _isMuted = value;
        UpdateMuteButton();
    }

    public VFaderControl()
    {
        InitializeComponent();
        WireHints();
        FaderSlider.Tag = 36.0;  // Thumb 幅
        _animTimer = new DispatcherTimer(DispatcherPriority.Render)
            { Interval = TimeSpan.FromMilliseconds(16) };
        _animTimer.Tick += AnimTimer_Tick;
        Loaded += (_, _) =>
        {
            DrawScale();
            UpdateMuteButton();
            // Thumb のドラッグ開始でUndo用イベントを発火
            FaderSlider.AddHandler(Thumb.DragStartedEvent,
                new DragStartedEventHandler((_, _) => FaderDragStarted?.Invoke(this, EventArgs.Empty)));
        };
    }

    // ------------------------------------------------------------------
    // ゲイン↔スライダー値変換（0-127 linear: 100=1.0）
    // ------------------------------------------------------------------
    private static double SliderToGain(double sliderVal) => sliderVal / SLIDER_ZERO;
    private static double GainToSlider(double gain) => Math.Clamp(gain * SLIDER_ZERO, 0.0, SLIDER_MAX);

    // ------------------------------------------------------------------
    // アニメーション
    // ------------------------------------------------------------------
    public void SmoothMoveTo(double gain, double durationSecs)
    {
        _animTimer.Stop();
        double sliderTarget = Math.Clamp(GainToSlider(gain), 0, SLIDER_MAX);
        if (durationSecs <= 0)
        {
            _suppressEvent = true;
            FaderSlider.Value = sliderTarget;
            _suppressEvent = false;
            VolumeChanged?.Invoke(this, SliderToGain(sliderTarget));
            return;
        }
        _animFrom     = FaderSlider.Value;
        _animTarget   = sliderTarget;
        _animDuration = durationSecs;
        _animStartTime = DateTime.UtcNow;
        _animTimer.Start();
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        double elapsed = (DateTime.UtcNow - _animStartTime).TotalSeconds;
        double t       = Math.Clamp(elapsed / _animDuration, 0.0, 1.0);
        double current = _animFrom + (_animTarget - _animFrom) * t;

        _suppressEvent = true;
        FaderSlider.Value = current;
        _suppressEvent = false;
        VolumeChanged?.Invoke(this, SliderToGain(current));

        if (t >= 1.0) _animTimer.Stop();
    }

    private void FaderSlider_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        long now = Environment.TickCount64;
        if (now - _lastWheelTick > 1000)
            FaderDragStarted?.Invoke(this, EventArgs.Empty);
        _lastWheelTick = now;
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        double step = e.Delta > 0 ? FaderSlider.SmallChange : -FaderSlider.SmallChange;
        if (shift) step *= 10;
        FaderSlider.Value = Math.Round(Math.Clamp(FaderSlider.Value + step, 0, SLIDER_MAX));
        e.Handled = true;
    }

    private void FaderSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateAllMemoryButtons();
        RaiseHint();
        if (!_suppressEvent)
            VolumeChanged?.Invoke(this, SliderToGain(e.NewValue));
    }

    // ------------------------------------------------------------------
    // マウスを乗せたときの説明（v2.5.6〜）
    // ------------------------------------------------------------------
    private FrameworkElement? _hintTarget;

    private void WireHints()
    {
        foreach (var el in new FrameworkElement[] { FaderSlider, Mem1, Mem2, Mem3, MuteBtn, TalkBtn, TalkModeToggleBtn, TalkModeHoldBtn })
        {
            el.MouseEnter += (s, _) => { _hintTarget = (FrameworkElement)s; RaiseHint(); };
            el.MouseLeave += (s, _) => { if (_hintTarget == s) { _hintTarget = null; HintChanged?.Invoke(this, null); } };
        }
    }

    /// <summary>乗っている部品の説明を出し直す（値やメモリが変わったとき）。</summary>
    private void RaiseHint()
    {
        if (_hintTarget == null) return;
        string name = FaderLabel.Text;
        int v = (int)Math.Round(FaderSlider.Value);
        string? text = _hintTarget switch
        {
            _ when _hintTarget == FaderSlider => _isTalkMode ? L.F("Str_Hint_FaderTalk", v) : L.F("Str_Hint_Fader", name, v),
            _ when _hintTarget == MuteBtn     => L.F("Str_Hint_Mute", name),
            _ when _hintTarget == TalkBtn     => L.S(IsTalkMomentary ? "Str_Hint_TalkMomentary" : "Str_Hint_TalkToggle"),
            _ when _hintTarget == TalkModeToggleBtn => L.S("Str_Hint_TalkModeT"),
            _ when _hintTarget == TalkModeHoldBtn   => L.S("Str_Hint_TalkModeH"),
            Button b when b.Tag != null       => MemHint(name, Convert.ToInt32(b.Tag)),
            _ => null,
        };
        HintChanged?.Invoke(this, text);
    }

    private string MemHint(string name, int slot) =>
        _memories[slot] is float g
            ? L.F("Str_Hint_MemSet", name, slot + 1, (int)Math.Round(GainToSlider(g)))
            : L.F("Str_Hint_MemEmpty", name, slot + 1);

    private void FaderSlider_SizeChanged(object sender, SizeChangedEventArgs e) => DrawScale();

    // ------------------------------------------------------------------
    // 目盛り描画（10刻み、120-127のみ7刻み、100位置は太く白）
    // ------------------------------------------------------------------
    private static readonly int[] ScaleMarkValues = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 127];

    private void DrawScale()
    {
        ScaleCanvas.Children.Clear();
        double h = FaderSlider.ActualHeight;
        if (h < 20) return;

        double trackH   = h - ThumbHalf * 2;
        double trackTop = ThumbHalf + FaderSlider.Margin.Top;
        double cw       = ScaleCanvas.ActualWidth > 0 ? ScaleCanvas.ActualWidth : 24;
        double tickLen  = 9;  // TALK もほかと同じ長さ（v2.5.2〜。v2.5.1 までは半分）。TALK は 100 の太線なし

        foreach (int m in ScaleMarkValues)
        {
            bool isZero = !_isTalkMode && m == (int)SLIDER_ZERO;
            double pct  = 1.0 - (m / SLIDER_MAX);
            double y    = trackTop + pct * trackH;

            var line = new Line
            {
                X1 = cw - 1 - tickLen, X2 = cw - 1,
                Y1 = y, Y2 = y,
                Stroke = isZero ? BrushScaleWhite : BrushScaleGray,
                StrokeThickness = isZero ? 2 : 1
            };
            ScaleCanvas.Children.Add(line);
        }
    }

    // ------------------------------------------------------------------
    // メモリ操作（M1-M3 のみ: slot 0-2）
    // ------------------------------------------------------------------
    public void StoreMemory(int slot, double gain)
    {
        if (slot < 0 || slot >= 3) return;
        _memories[slot] = (float)gain;
        UpdateMemoryButton(slot);
    }

    public float? GetMemory(int slot) => slot >= 0 && slot < 3 ? _memories[slot] : null;

    private void UpdateMemoryButton(int slot)
    {
        if (_hintTarget is Button { Tag: not null }) RaiseHint(); // 登録・削除で説明も変わる
        var btn = slot switch { 0 => Mem1, 1 => Mem2, _ => Mem3 };
        bool stored = _memories[slot].HasValue;
        if (!stored)
        {
            btn.Background  = BrushMemEmpty;
            btn.Foreground  = BrushMemText;
            btn.BorderBrush = BrushMemBorderEmpty;
            btn.BorderThickness = new Thickness(1);
        }
        else
        {
            bool match = Math.Abs((double)_memories[slot]!.Value - Value) < 0.001;
            if (match)
            {
                btn.Background      = BrushMemRegistered; // 背景は青のまま（黄色化廃止）
                btn.Foreground      = BrushMemTextReg;
                btn.BorderBrush     = BrushMemBorderYellow; // 枠のみ黄色
                btn.BorderThickness = new Thickness(2.5);
            }
            else
            {
                btn.Background      = BrushMemRegistered; // 常時青
                btn.Foreground      = BrushMemTextReg;
                btn.BorderBrush     = BrushMemBorderEmpty;
                btn.BorderThickness = new Thickness(1);
            }
        }
    }

    private void UpdateAllMemoryButtons()
    {
        if (Mem1 == null) return;
        for (int i = 0; i < 3; i++)
            UpdateMemoryButton(i);
    }

    private void Memory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        int slot = Convert.ToInt32(btn.Tag);
        if (slot >= 3) return;
        if (_memories[slot].HasValue)
            MemoryRecall?.Invoke(this, (slot, false));  // 常時フェード移動
        else
            StoreMemory(slot, Value);
    }

    private void Memory_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button btn) return;
        int slot = Convert.ToInt32(btn.Tag);
        if (slot >= 3 || !_memories[slot].HasValue) { e.Handled = true; return; }

        var cm    = new ContextMenu();
        var fade  = new MenuItem { Header = "フェード移動" };
        var quick = new MenuItem { Header = "即座に移動" };
        var reReg = new MenuItem { Header = "再登録" };
        var del   = new MenuItem { Header = "削除" };
        fade.Click  += (_, _) => MemoryRecall?.Invoke(this, (slot, false));
        quick.Click += (_, _) => MemoryRecall?.Invoke(this, (slot, true));
        reReg.Click += (_, _) => RequestStoreMemory(slot);
        del.Click   += (_, _) => { _memories[slot] = null; UpdateMemoryButton(slot); };
        cm.Items.Add(fade);
        cm.Items.Add(quick);
        cm.Items.Add(reReg);
        cm.Items.Add(del);
        MenuCancel.Add(cm); // 一番下に「キャンセル」（v2.5.11〜）
        cm.IsOpen = true;
        e.Handled = true;
    }

    private void FaderSlider_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (_isTalkMode) { e.Handled = true; return; }
        var cm = new ContextMenu();
        for (int i = 0; i < 3; i++) // M1-M3 のみ（M4廃止）
        {
            int captured = i;
            var item = new MenuItem { Header = $"M{i + 1}に登録" };
            item.Click += (_, _) => RequestStoreMemory(captured);
            cm.Items.Add(item);
        }
        MenuCancel.Add(cm); // 一番下に「キャンセル」（v2.5.11〜）
        cm.IsOpen = true;
        e.Handled = true;
    }

    private void RequestStoreMemory(int slot)
    {
        if (slot >= 3) return;
        if (_memories[slot].HasValue)
            MemoryRegisterRequested?.Invoke(this, (slot, Value));
        else
            StoreMemory(slot, Value);
    }

    // ------------------------------------------------------------------
    // ミュートボタン
    // ------------------------------------------------------------------
    /// <summary>MIDI等から Memory_Click と同等の操作を行う（未登録→登録、登録済→フェード移動）</summary>
    public void TriggerMemory(int slot)
    {
        if (slot >= 3 || _isTalkMode) return;
        if (_memories[slot].HasValue)
            MemoryRecall?.Invoke(this, (slot, false));
        else
            StoreMemory(slot, Value);
    }

    private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

    public void ToggleMute()
    {
        _isMuted = !_isMuted;
        UpdateMuteButton();
        MuteChanged?.Invoke(this, _isMuted);
    }

    private void UpdateMuteButton()
    {
        if (MuteBtn == null) return;
        if (_isMuted)
        {
            MuteBtn.Background      = BrushMuteInactive;     // 暗赤のまま（黄色化廃止）
            MuteBtn.Foreground      = BrushMemTextMatch;     // 白
            MuteBtn.BorderBrush     = BrushMemBorderYellow;  // 枠のみ黄色
            MuteBtn.BorderThickness = new Thickness(2.5);
        }
        else
        {
            MuteBtn.Background      = BrushMuteInactive;     // 暗赤（常時有効色）
            MuteBtn.Foreground      = BrushMemTextMatch;     // 白
            MuteBtn.BorderBrush     = BrushMuteInactiveBd;
            MuteBtn.BorderThickness = new Thickness(1);
        }
    }
}
