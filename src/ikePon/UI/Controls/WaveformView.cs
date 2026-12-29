using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ikePon.Audio;

namespace ikePon.UI.Controls;

/// <summary>
/// 波形表示（v2.5.3〜）。再生位置の線だけを毎フレーム動かし、波形は拡大・スクロールしたときだけ描き直す。
/// 操作: ホイール = マウスの位置を中心に拡大・縮小 / ドラッグ = 左右でスクロール・上下で拡大縮小（同時に使える）/
/// 動かさずに離す = 再生中ならその位置へシーク。キー（↑↓←→）とボタンは呼び出し側から ZoomBy / ScrollBy で。
/// </summary>
public sealed class WaveformView : FrameworkElement
{
    private const double RulerH     = 12;   // 上の時間目盛り
    private const double MinSpanSec = 0.5;  // いちばん拡大したときの表示幅
    private const double ClickSlop  = 3;    // これ以下の動きはクリック扱い

    private static SolidColorBrush Frozen(byte r, byte g, byte b, byte a = 0xFF)
    { var br = new SolidColorBrush(Color.FromArgb(a, r, g, b)); br.Freeze(); return br; }
    private static readonly SolidColorBrush BrushBg      = Frozen(0x16, 0x16, 0x16);
    private static readonly SolidColorBrush BrushRuler   = Frozen(0x1F, 0x1F, 0x1F);
    private static readonly SolidColorBrush BrushTick    = Frozen(0x88, 0x88, 0x88);
    private static readonly SolidColorBrush BrushWave    = Frozen(0x3A, 0x7F, 0xC1);
    private static readonly SolidColorBrush BrushCenter  = Frozen(0x2A, 0x2A, 0x2A);
    private static readonly SolidColorBrush BrushClip    = Frozen(0xFF, 0x8C, 0x1A);             // 音量を上げて割れる所（オレンジ。ループ開始の赤と分ける）
    private static readonly SolidColorBrush BrushMessage = Frozen(0x77, 0x77, 0x77);
    private static readonly SolidColorBrush BrushMarker  = Frozen(0xFF, 0xD7, 0x00);             // 開始・終了（黄）
    private static readonly SolidColorBrush BrushLoop    = Frozen(0xE0, 0x40, 0x40);             // ループ開始（赤）
    private static readonly SolidColorBrush BrushShade   = Frozen(0x00, 0x00, 0x00, 0x9E);       // 一度も鳴らない所
    private static readonly SolidColorBrush BrushShade2  = Frozen(0x00, 0x00, 0x00, 0x52);       // 2 周目から鳴る所（ループ開始 < 開始）
    private static readonly Pen PenTick     = MakePen(BrushTick, 1);
    private static readonly Pen PenPlayhead = MakePen(Brushes.White, 1.5);
    private static readonly Pen PenMarker   = MakePen(BrushMarker, 1.5);
    private static readonly Pen PenLoop     = MakePen(BrushLoop, 1.5);
    private static readonly Pen PenMenu     = MakeDashPen();
    private static Pen MakeDashPen() { var p = new Pen(Frozen(0xFF, 0xFF, 0xFF, 0x80), 1) { DashStyle = new DashStyle([3, 3], 0) }; p.Freeze(); return p; }
    private static readonly Typeface LoopFace = new(new FontFamily("Segoe UI Symbol"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static Pen MakePen(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
    private static readonly Typeface TickFace = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface MsgFace  = new(new FontFamily("Segoe UI, Yu Gothic UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private WavePeaks? _peaks;
    private double _totalSec;
    private string? _message;
    private double _viewStart, _viewSpan;
    private double _playSec = double.NaN;
    private double _gain = 1;               // パッドの音量（波形の高さに掛ける。v2.6.3〜）

    private readonly DrawingVisual _playhead = new();
    private readonly TranslateTransform _playheadX = new();
    private readonly VisualCollection _children;

    // ドラッグ
    private bool _dragging, _moved;
    private Point _downPos;
    private double _anchorSec, _span0;

    // マーカー（v2.5.4〜）。終了位置なしはファイルの最後。ループ開始は「再生終了位置での挙動」がループのときだけ（それ以外は NaN）
    public enum Marker { None, Start, End, Loop }
    private const double MarkerGrab = 4;    // 線の左右何 px で掴めるか
    private const double MinGapSec  = 0.1;  // 開始と終了の最小の間（開始＝終了は動画の静止画扱いになるため作らない）
    private double _startSec, _endSec, _loopSec = double.NaN;
    private bool _editable;
    private Marker _dragMarker = Marker.None;
    private double _menuSec = double.NaN;

    /// <summary>マーカーを動かし終えたとき（離したとき）。</summary>
    public event EventHandler<(Marker marker, double sec)>? MarkerChanged;

    /// <summary>右クリックしたとき（その位置の秒）。</summary>
    public event EventHandler<double>? MarkerMenuRequested;

    /// <summary>再生中だけ true（動かさずに離したらシーク）。</summary>
    public bool CanSeek { get; set; }

    /// <summary>動かさずに離したとき（秒）。</summary>
    public event EventHandler<double>? SeekRequested;

    /// <summary>表示の範囲が変わったとき（拡大率の表示用）。</summary>
    public event EventHandler? ViewChanged;

    public bool HasData => _peaks != null && _totalSec > 0;

    /// <summary>全体に対する拡大率（全体表示 = 1）。</summary>
    public double ZoomFactor => HasData && _viewSpan > 0 ? _totalSec / _viewSpan : 1;

    public bool IsDragging => _dragging;

    public WaveformView()
    {
        _children = new VisualCollection(this) { _playhead };
        _playhead.Transform = _playheadX;
        ClipToBounds = true;
        Focusable = false;
        SnapsToDevicePixels = true;
    }

    protected override int VisualChildrenCount => _children.Count;
    protected override Visual GetVisualChild(int index) => _children[index];

    /// <summary>表示するデータを変える。peaks が null なら message（音声なし・読み込み中など）を出す。resetView で全体表示に戻す。</summary>
    public void SetData(WavePeaks? peaks, double totalSec, string? message, bool resetView)
    {
        _peaks    = peaks;
        _totalSec = peaks != null ? totalSec : 0;
        _message  = message;
        if (resetView || _viewSpan <= 0 || _viewSpan > _totalSec)
        {
            _viewStart = 0;
            _viewSpan  = _totalSec;
        }
        Cursor = HasData ? Cursors.SizeAll : null;
        InvalidateVisual();
        UpdatePlayhead();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>再生位置（秒、NaN で消す）。follow なら、線が画面の外（右端）に来たとき線が左寄りに来るよう画面を送る。ドラッグ中は送らない。</summary>
    public void SetPlayhead(double sec, bool follow)
    {
        _playSec = sec;
        if (follow && !_dragging && HasData && !double.IsNaN(sec)
            && (sec < _viewStart || sec > _viewStart + _viewSpan * 0.98))
            SetView(sec - _viewSpan * 0.1, _viewSpan);
        UpdatePlayhead();
    }

    /// <summary>拡大（factor &gt; 1）・縮小（&lt; 1）。anchorSec を画面の同じ位置に保つ（null なら画面の真ん中）。</summary>
    public void ZoomBy(double factor, double? anchorSec = null)
    {
        if (!HasData || factor <= 0) return;
        double a = anchorSec ?? _viewStart + _viewSpan / 2;
        double rel = _viewSpan > 0 ? (a - _viewStart) / _viewSpan : 0.5;
        double span = _viewSpan / factor;
        SetView(a - rel * ClampSpan(span), span);
    }

    /// <summary>表示幅の fraction 分だけ左右に動かす（負で左）。</summary>
    public void ScrollBy(double fraction)
    {
        if (!HasData) return;
        SetView(_viewStart + _viewSpan * fraction, _viewSpan);
    }

    /// <summary>マーカーを設定する（UI タイマーから毎回呼んでよい。変わったときだけ描き直す。ドラッグ中は上書きしない）。</summary>
    public void SetMarkers(double startSec, double endSec, double loopSec, bool editable)
    {
        _editable = editable;
        if (_dragMarker != Marker.None) return;
        bool same = Math.Abs(startSec - _startSec) < 1e-4 && Math.Abs(endSec - _endSec) < 1e-4
                    && (double.IsNaN(loopSec) ? double.IsNaN(_loopSec) : Math.Abs(loopSec - _loopSec) < 1e-4);
        if (same) return;
        _startSec = startSec; _endSec = endSec; _loopSec = loopSec;
        InvalidateVisual();
    }

    /// <summary>右クリックのメニューを出している位置に点線（NaN で消す）。</summary>
    /// <summary>パッドの音量（1 = 100%）。波形の高さに掛け、1 を超えて割れる所は赤く出す（v2.6.3〜）。</summary>
    public void SetGain(double gain)
    {
        if (Math.Abs(gain - _gain) < 1e-4) return;
        _gain = gain;
        InvalidateVisual();
    }

    public void SetMenuLine(double sec) { _menuSec = sec; InvalidateVisual(); }

    private Marker HitMarker(Point p)
    {
        if (!_editable || !HasData) return Marker.None;
        double ds = Math.Abs(p.X - SecToX(_startSec)), de = Math.Abs(p.X - SecToX(_endSec));
        double dl = double.IsNaN(_loopSec) ? double.MaxValue : Math.Abs(p.X - SecToX(_loopSec));
        // ループの旗は線の下端、開始・終了の旗は上端。重なっていたら下半分はループ・上半分は開始 / 終了
        bool lower = p.Y > (RulerH + ActualHeight) / 2;
        if (dl <= MarkerGrab && (lower || (ds > MarkerGrab && de > MarkerGrab))) return Marker.Loop;
        if (ds <= MarkerGrab && ds <= de) return Marker.Start;
        if (de <= MarkerGrab) return Marker.End;
        return Marker.None;
    }

    private double ClampMarker(Marker m, double sec) => m switch
    {
        Marker.Start => Math.Clamp(sec, 0, Math.Max(0, _endSec - MinGapSec)),
        Marker.End   => Math.Clamp(sec, Math.Min(_totalSec, _startSec + MinGapSec), _totalSec),
        Marker.Loop  => Math.Clamp(sec, 0, Math.Max(0, _endSec - MinGapSec)),
        _            => sec
    };

    private double ClampSpan(double span) => Math.Clamp(span, Math.Min(MinSpanSec, _totalSec), _totalSec);

    private void SetView(double start, double span)
    {
        if (!HasData) return;
        span  = ClampSpan(span);
        start = Math.Clamp(start, 0, Math.Max(0, _totalSec - span));
        if (Math.Abs(start - _viewStart) < 1e-6 && Math.Abs(span - _viewSpan) < 1e-6) return;
        _viewStart = start;
        _viewSpan  = span;
        InvalidateVisual();
        UpdatePlayhead();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    private double SecToX(double sec) => _viewSpan > 0 ? (sec - _viewStart) / _viewSpan * ActualWidth : 0;
    private double XToSec(double x) => _viewStart + (ActualWidth > 0 ? x / ActualWidth : 0) * _viewSpan;

    // ------------------------------------------------------------------
    // 描画
    // ------------------------------------------------------------------
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        using (var dc = _playhead.RenderOpen())
            dc.DrawLine(PenPlayhead, new Point(0.5, RulerH), new Point(0.5, ActualHeight));
        UpdatePlayhead();
    }

    private void UpdatePlayhead()
    {
        bool show = HasData && !double.IsNaN(_playSec) && _playSec >= _viewStart && _playSec <= _viewStart + _viewSpan;
        _playhead.Opacity = show ? 1 : 0;
        if (show) _playheadX.X = Math.Round(SecToX(_playSec));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        dc.DrawRectangle(BrushBg, null, new Rect(0, 0, w, h));
        dc.DrawRectangle(BrushRuler, null, new Rect(0, 0, w, RulerH));
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (!HasData)
        {
            if (!string.IsNullOrEmpty(_message))
            {
                var ft = new FormattedText(_message, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, MsgFace, 11, BrushMessage, dpi);
                dc.DrawText(ft, new Point((w - ft.Width) / 2, RulerH + (h - RulerH - ft.Height) / 2));
            }
            return;
        }

        // 時間目盛り（60px 前後の間隔になる刻みを選ぶ）
        double step = ChooseStep(_viewSpan * 60 / w);
        double first = Math.Ceiling(_viewStart / step) * step;
        for (double t = first; t <= _viewStart + _viewSpan + 1e-9; t += step)
        {
            double x = Math.Round(SecToX(t)) + 0.5;
            dc.DrawLine(PenTick, new Point(x, RulerH - 4), new Point(x, RulerH));
            var ft = new FormattedText(FormatTick(t, step), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, TickFace, 9, BrushTick, dpi);
            if (x + 2 + ft.Width < w) dc.DrawText(ft, new Point(x + 2, -1));
        }

        // 波形（上側の線を左から右、下側の線を右から左へたどって塗る）
        double top = RulerH + 1, mid = (top + h) / 2, amp = (h - top) / 2 - 1;
        dc.DrawRectangle(BrushCenter, null, new Rect(0, Math.Round(mid), w, 1));
        int cols = (int)Math.Ceiling(w);
        var hi = new double[cols];
        var lo = new double[cols];
        var clip = new bool[cols];
        double framesPerSec = _peaks!.Frames / _totalSec;
        for (int x = 0; x < cols; x++)
        {
            long f0 = (long)(XToSec(x) * framesPerSec);
            long f1 = (long)(XToSec(x + 1) * framesPerSec);
            _peaks.MinMax(f0, f1, out float mn, out float mx);
            double gmx = mx * _gain, gmn = mn * _gain;
            clip[x] = gmx > 1 || gmn < -1;
            hi[x] = mid - Math.Clamp(gmx, -1, 1) * amp;
            lo[x] = mid - Math.Clamp(gmn, -1, 1) * amp;
            if (lo[x] - hi[x] < 1) { double c = (lo[x] + hi[x]) / 2; hi[x] = c - 0.5; lo[x] = c + 0.5; }
        }
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(0, hi[0]), true, true);
            for (int x = 0; x < cols; x++) { g.LineTo(new Point(x, hi[x]), false, false); g.LineTo(new Point(x + 1, hi[x]), false, false); }
            for (int x = cols - 1; x >= 0; x--) { g.LineTo(new Point(x + 1, lo[x]), false, false); g.LineTo(new Point(x, lo[x]), false, false); }
        }
        geo.Freeze();
        dc.DrawGeometry(BrushWave, null, geo);
        // 割れる所（音量を上げて 100% を超える所）は、その列の波形を赤く
        for (int x = 0; x < cols; x++)
            if (clip[x]) dc.DrawRectangle(BrushClip, null, new Rect(x, hi[x], 1, lo[x] - hi[x]));

        DrawMarkers(dc, w, h, dpi);
    }

    /// <summary>一度も鳴らない所（いちばん前の位置より前・終了より後）を暗く、ループ開始〜開始（2 周目から鳴る所）を半分の暗さに。
    /// 開始・終了は黄色の線と上端の旗（◤ ◥、鳴る範囲の内側を向く）、ループ開始は赤い線と下端の ↪。</summary>
    private void DrawMarkers(DrawingContext dc, double w, double h, double dpi)
    {
        double top = RulerH;
        double xs = SecToX(_startSec), xe = SecToX(_endSec);
        bool loop = !double.IsNaN(_loopSec);
        double xl = loop ? SecToX(_loopSec) : xs;
        double first = Math.Min(xs, xl);
        if (first > 0) dc.DrawRectangle(BrushShade, null, new Rect(0, top, Math.Min(first, w), h - top));
        if (xe < w)    dc.DrawRectangle(BrushShade, null, new Rect(Math.Max(0, xe), top, w - Math.Max(0, xe), h - top));
        if (loop && xl < xs && xs > 0 && xl < w)
        {
            double a = Math.Max(0, xl), b = Math.Min(w, xs);
            dc.DrawRectangle(BrushShade2, null, new Rect(a, top, b - a, h - top));
        }

        void Line(double x, Pen pen)
        {
            if (x < -2 || x > w + 2) return;
            x = Math.Round(x) + 0.5;
            dc.DrawLine(pen, new Point(x, top), new Point(x, h));
        }
        void Flag(double x, int dir)
        {
            if (x < -10 || x > w + 10) return;
            x = Math.Round(x) + 0.5;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x, top), true, true);
                c.LineTo(new Point(x + 8 * dir, top), false, false);
                c.LineTo(new Point(x, top + 8), false, false);
            }
            g.Freeze();
            dc.DrawGeometry(BrushMarker, null, g);
        }

        Line(xs, PenMarker); Flag(xs, 1);
        Line(xe, PenMarker); Flag(xe, -1);
        if (loop && xl >= -10 && xl <= w + 10)
        {
            Line(xl, PenLoop);
            var ft = new FormattedText("↪", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LoopFace, 12, BrushLoop, dpi);
            dc.DrawText(ft, new Point(Math.Round(xl) + 2, h - ft.Height + 1));
        }
        if (!double.IsNaN(_menuSec))
        {
            double xm = Math.Round(SecToX(_menuSec)) + 0.5;
            dc.DrawLine(PenMenu, new Point(xm, top), new Point(xm, h));
        }
    }

    private static readonly double[] Steps = [0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1200];
    private static double ChooseStep(double minSec)
    {
        foreach (double s in Steps) if (s >= minSec) return s;
        return Steps[^1];
    }

    private static string FormatTick(double t, double step)
    {
        int m = (int)(t / 60);
        double sec = t - m * 60;
        return step < 1 ? $"{m}:{sec:00.0}" : $"{m}:{(int)Math.Round(sec):00}";
    }

    // ------------------------------------------------------------------
    // マウス
    // ------------------------------------------------------------------
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (!HasData) return;
        ZoomBy(Math.Pow(1.25, e.Delta / 120.0), XToSec(e.GetPosition(this).X));
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!HasData) return;
        _downPos   = e.GetPosition(this);
        _anchorSec = XToSec(_downPos.X);
        _span0     = _viewSpan;
        _dragMarker = HitMarker(_downPos); // マーカーの線の上なら、スクロールよりマーカーを動かすのを優先
        _dragging  = _dragMarker == Marker.None;
        _moved     = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (!HasData || !_editable) return;
        MarkerMenuRequested?.Invoke(this, Math.Clamp(XToSec(e.GetPosition(this).X), 0, _totalSec));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_dragMarker != Marker.None)
        {
            double sec = ClampMarker(_dragMarker, XToSec(p.X));
            if (_dragMarker == Marker.Start) _startSec = sec;
            else if (_dragMarker == Marker.End) _endSec = sec;
            else _loopSec = sec;
            _moved = true;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (!_dragging)
        {
            Cursor = !HasData ? null : HitMarker(p) != Marker.None ? Cursors.SizeWE : Cursors.SizeAll;
            return;
        }
        if (!_moved && Math.Abs(p.X - _downPos.X) + Math.Abs(p.Y - _downPos.Y) <= ClickSlop) return;
        _moved = true;
        // 上へドラッグで拡大・下へで縮小。押したところの時刻をマウスの下に保つ（左右に動かせばスクロール）
        double span = ClampSpan(_span0 * Math.Pow(2, (p.Y - _downPos.Y) / 60.0));
        SetView(_anchorSec - (ActualWidth > 0 ? p.X / ActualWidth : 0) * span, span);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_dragMarker != Marker.None)
        {
            var m = _dragMarker;
            _dragMarker = Marker.None;
            ReleaseMouseCapture();
            if (_moved)
                MarkerChanged?.Invoke(this, (m, m == Marker.Start ? _startSec : m == Marker.End ? _endSec : _loopSec));
            e.Handled = true;
            return;
        }
        if (!_dragging) return;
        bool click = !_moved;
        _dragging = false;
        ReleaseMouseCapture();
        if (click && CanSeek) SeekRequested?.Invoke(this, Math.Clamp(XToSec(e.GetPosition(this).X), 0, _totalSec));
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
        _dragMarker = Marker.None; // 途中で外れたら確定しない（次の SetMarkers で元に戻る）
    }
}
