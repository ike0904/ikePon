using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ikePon.Model;
using ikePon.UI.Dialogs;
using ikePon.UI.Windows;

namespace ikePon;

// 中身の小窓（v3.2.16〜）。手元の画面だけに出す（DISPLAY には出さない）。全体設定の「パッドのプレビュー」で OFF にできる
//  - MOV・PIC のパッドにマウスを乗せて少し待つと、KEYPAD を田の字に分けた「同じ上下で反対の左右」の 2×2 パッドの真ん中に出す
//    （v3.2.17〜。例: パッド 1 なら 3・4・7・8 の真ん中。乗せたパッドに重ならず、ウィンドウの大きさに合わせて大きくなる）（押す前に中身がわかる）。
//    動画は最初の 1 分でいちばん派手なコマを大きく、隅に開始位置のコマと時間。静止画にした動画は止める位置のコマ、静止画はその画像。離す・押すと消える
//  - パッド詳細設定を開いているあいだは、別の小さなウィンドウに出したままにする（マウスを動かしても消えない）。入力中の開始位置（静止画は止める位置）・
//    回転・ファイルに付いてくる。v3.2.18〜 つかんで動かせて、場所を覚える（初めてのときはダイアログに重ならない横）
public partial class MainWindow
{
    private const int HoverDelayMs = 350;
    private const double DialogPreviewW = 384, DialogPreviewH = 216; // 大きさを決められないとき（パッドがまだ並んでいないなど）

    private Popup? _previewPopup;
    private PreviewPane? _hoverPane;

    private int  _hoverPadIdx = -1;    // マウスが乗っているパッド（0〜15。-1 = なし）
    private long _hoverEnterTick;
    private bool _hoverOnBadge;        // パッドの小ボタンの上（小窓は出さない）
    private bool _hoverSuppressed;     // 押したので、いったん離れるまで出さない
    private PadDetailDialog? _previewDialog; // 開いているパッド詳細設定（出したままにする）
    private Window? _dialogPreviewWin;       // パッド詳細設定の横の小窓（つかんで動かせる）
    private PreviewPane? _dialogPane;

    /// <summary>小窓の中身（大きい画像・右下の開始位置のコマ・左下の時間）。マウスを乗せたとき用と詳細設定用で 1 つずつ</summary>
    private sealed class PreviewPane
    {
        public readonly Grid Root;
        public readonly Image Main, Inset;
        public readonly Border InsetBorder;
        public readonly TextBlock Label;
        public string MainKey = "", InsetKey = "";

        public PreviewPane(double w, double h)
        {
            Main = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(Main, BitmapScalingMode.HighQuality);
            Inset = new Image { Stretch = Stretch.Uniform };
            InsetBorder = new Border
            {
                Background = Brushes.Black,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 6, 6), Child = Inset,
            };
            Label = new TextBlock
            {
                Foreground = Brushes.White, FontSize = 12, Padding = new Thickness(5, 1, 5, 2),
                Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(6, 0, 0, 6),
            };
            // 画素にそろえて描く（1px の枠の内側にぴったり 16:9 を置く。にじみ・すき間の黒い線を出さない）
            Root = new Grid { Background = Brushes.Black, UseLayoutRounding = true, SnapsToDevicePixels = true };
            Root.Children.Add(Main);
            Root.Children.Add(InsetBorder);
            Root.Children.Add(Label);
            Resize(w, h);
        }

        public void Resize(double w, double h)
        {
            if (Root.Width == w && Root.Height == h) return;
            Root.Width = w; Root.Height = h;
            // 右下の開始位置のコマは 3 割の大きさ（最小 96×54）
            InsetBorder.Width  = Math.Max(96, Math.Round(w * 0.3));
            InsetBorder.Height = Math.Round(InsetBorder.Width * 9 / 16);
        }
    }

    private void WireHoverPreview(UI.Controls.PadButton pad, int padIdx)
    {
        pad.MouseEnter += (_, _) => { _hoverPadIdx = padIdx; _hoverEnterTick = Environment.TickCount64; _hoverSuppressed = false; };
        pad.MouseLeave += (_, _) => { if (_hoverPadIdx == padIdx) _hoverPadIdx = -1; };
        pad.PreviewMouseDown += (_, _) => { _hoverSuppressed = true; HidePreviewPopup(); };
        pad.HintChanged += (_, hint) => { _hoverOnBadge = hint != null; if (hint == null) _hoverEnterTick = Environment.TickCount64; };
    }

    private void HidePreviewPopup()
    {
        if (_previewPopup is { IsOpen: true }) _previewPopup.IsOpen = false;
    }

    /// <summary>パッド詳細設定を開いたときに呼ぶ（ダイアログが出てから小窓のウィンドウを作る。モーダルの外のウィンドウは押せなくなるため）</summary>
    private void BeginDialogPreview(PadDetailDialog dlg)
    {
        _previewDialog = dlg;
        HidePreviewPopup();
        dlg.ContentRendered += (_, _) =>
        {
            if (_previewDialog != dlg) return;
            var (pw, ph) = PreviewSize();
            _dialogPane = new PreviewPane(pw, ph);
            var win = new Window
            {
                Owner = dlg, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, Background = Brushes.Black,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), BorderThickness = new Thickness(1),
                Content = _dialogPane.Root, Cursor = Cursors.SizeAll, Title = "Preview",
            };
            // どこをつかんでも動かせる
            win.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { win.DragMove(); } catch { } } };
            // 場所を覚える（いつもメインのモニターに。初めてのときはダイアログに重ならない横）
            UI.DialogPlacement.Attach(win, _settings, "PadPreview", w => UI.DialogPlacement.PlaceBeside(w, dlg));
            _dialogPreviewWin = win;
            UpdatePreviewPopup();
        };
        // 小窓はダイアログといっしょに閉じる（そのときは小窓の Closing が来ない）ので、ダイアログが閉じる前に場所を覚える
        dlg.Closing += (_, _) => { if (_dialogPreviewWin != null) UI.DialogPlacement.Save(_dialogPreviewWin, _settings, "PadPreview"); };
    }

    /// <summary>パッド詳細設定を閉じたときに呼ぶ</summary>
    private void EndDialogPreview()
    {
        _previewDialog = null;
        if (_dialogPreviewWin != null)
        {
            // 場所は閉じるときに覚える（DialogPlacement）。ダイアログといっしょにもう閉じていることもある
            try { _dialogPreviewWin.Close(); } catch (InvalidOperationException) { }
            _dialogPreviewWin = null;
            _dialogPane = null;
        }
        HidePreviewPopup();
    }

    /// <summary>UI タイマーから呼ぶ。出すもの・中身・場所を決める</summary>
    private void UpdatePreviewPopup()
    {
        if (_previewDialog != null)
        {
            HidePreviewPopup();
            UpdateDialogPreview();
            return;
        }
        if (!_settings.PadHoverPreview) { HidePreviewPopup(); return; }

        var padBtn = _hoverPadIdx >= 0 && _hoverPadIdx < _padButtons.Length ? _padButtons[_hoverPadIdx] : null;
        var pad = _hoverPadIdx >= 0 ? PadAt(ViewKey(_hoverPadIdx)) : null;
        bool ready = padBtn != null && padBtn.IsMouseOver && !_hoverSuppressed && !_hoverOnBadge
                     && Mouse.LeftButton == MouseButtonState.Released && Mouse.RightButton == MouseButtonState.Released
                     && Environment.TickCount64 - _hoverEnterTick >= HoverDelayMs && IsActive;
        if (!ready || pad == null || !PreviewTargetOf(pad, out var path, out bool isImage, out bool isStill)) { HidePreviewPopup(); return; }
        double sec = pad.StartPositionSec;
        int rot = PadSettings.NormalizeRotation(pad.RotationDeg);

        // 田の字の反対側（同じ上下・反対の左右）の 2×2 パッドの真ん中に
        int row = _hoverPadIdx / 4, col = _hoverPadIdx % 4;
        int r0 = row < 2 ? 0 : 2, c0 = col < 2 ? 2 : 0;
        var tl = _padButtons[r0 * 4 + c0];
        var br = _padButtons[(r0 + 1) * 4 + c0 + 1];
        Point q = br.TranslatePoint(new Point(br.ActualWidth, br.ActualHeight), tl);
        var (w, h) = PreviewSize();
        double offX = Math.Round((q.X - w) / 2) - 1, offY = Math.Round((q.Y - h) / 2) - 1; // 枠の 1px

        if (_previewPopup == null)
        {
            _hoverPane = new PreviewPane(w, h);
            _previewPopup = new Popup
            {
                Child = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), BorderThickness = new Thickness(1), Child = _hoverPane.Root },
                Placement = PlacementMode.Relative, StaysOpen = true, IsHitTestVisible = false, Focusable = false, AllowsTransparency = false,
            };
        }
        FillPane(_hoverPane!, path!, sec, rot, isImage, isStill, highlight: !isImage && !isStill);
        _hoverPane!.Resize(w, h);
        if (!ReferenceEquals(_previewPopup.PlacementTarget, tl))
        {
            _previewPopup.IsOpen = false;
            _previewPopup.PlacementTarget = tl;
        }
        if (_previewPopup.HorizontalOffset != offX) _previewPopup.HorizontalOffset = offX;
        if (_previewPopup.VerticalOffset   != offY) _previewPopup.VerticalOffset   = offY;
        if (!_previewPopup.IsOpen) _previewPopup.IsOpen = true;
    }

    /// <summary>
    /// 小窓の中（枠の内側）の大きさ: 2×2 パッドに 16:9 で入る大きさの 9 割（v3.2.19〜。v3.2.17〜v3.2.18 は 4px ずつあけただけで大きすぎた）。
    /// 幅を 16 の倍数にして、高さがちょうど 9/16 になるようにする（端数で左右に黒い線が出ないように）。パッド詳細設定の小窓も同じ大きさ
    /// </summary>
    private (double w, double h) PreviewSize()
    {
        var tl = _padButtons[0];
        var br = _padButtons[5];
        if (tl == null || br == null || tl.ActualWidth <= 0) return (DialogPreviewW, DialogPreviewH);
        Point q = br.TranslatePoint(new Point(br.ActualWidth, br.ActualHeight), tl);
        double fit = Math.Min(q.X, q.Y * 16 / 9) * 0.9;
        double w = Math.Max(160, Math.Floor(fit / 16) * 16);
        return (w, w * 9 / 16);
    }

    /// <summary>パッド詳細設定の横の小窓: 入力中の値で（マウスがどこにあっても出したまま）。出すものがなければ隠す</summary>
    private void UpdateDialogPreview()
    {
        if (_dialogPreviewWin == null || _dialogPane == null) return;
        var t = _previewDialog!.PreviewTarget;
        if (!_settings.PadHoverPreview || t.path == null)
        {
            if (_dialogPreviewWin.IsVisible) _dialogPreviewWin.Hide();
            return;
        }
        FillPane(_dialogPane, t.path, t.sec, t.rot, t.isImage, t.isStill, highlight: false);
        var (w, h) = PreviewSize(); // パッドのプレビューと同じ大きさ（v3.2.19〜）
        _dialogPane.Resize(w, h);
        if (!_dialogPreviewWin.IsVisible) _dialogPreviewWin.Show();
    }

    /// <summary>小窓の中身を入れる（動画は派手なコマ＋右下に開始位置、静止画にした動画は止める位置、静止画はその画像）</summary>
    private static void FillPane(PreviewPane pane, string path, double sec, int rot, bool isImage, bool isStill, bool highlight)
    {
        string label = "";
        string mainKey, insetKey = "";
        if (isImage) mainKey = "i|" + path + "|" + rot;
        else
        {
            label = L.F(isStill ? "Str_Preview_Still" : "Str_Preview_Start", FormatPreviewSec(sec));
            string startKey = "s|" + StillFrameCache.KeyOf(path, sec, rot);
            if (highlight)
            {
                // 派手なコマを選び終えるまでは開始位置のコマを大きく出す
                bool hasHi = pane.MainKey == "h|" + path + "|" + rot || StillFrameCache.HasHover(path, rot);
                mainKey  = hasHi ? "h|" + path + "|" + rot : startKey;
                insetKey = hasHi ? startKey : "";
                if (!hasHi) StillFrameCache.RequestHover(path, rot, isImage: false);
            }
            else mainKey = startKey;
        }
        SetPreviewImage(pane.Main, ref pane.MainKey, mainKey, path, sec, rot);
        SetPreviewImage(pane.Inset, ref pane.InsetKey, insetKey, path, sec, rot);
        pane.InsetBorder.Visibility = insetKey.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (pane.Label.Text != label) pane.Label.Text = label;
        pane.Label.Visibility = label.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 小窓の画像を入れる。key が出し終えたものと同じなら何もしない（撮ってある画像は取り出すたびに作り直すため）。
    /// key: "i|" 静止画 / "h|" 派手なコマ / "s|" 開始位置（止める位置）のコマ / "" なし
    /// </summary>
    private static void SetPreviewImage(Image img, ref string curKey, string key, string path, double sec, int rot)
    {
        if (key == curKey) return; // curKey = 出し終えたもの
        BitmapSource? bmp = null;
        if (key.StartsWith("i|"))
        {
            bmp = StillFrameCache.TryGetHover(path, rot);
            if (bmp == null) StillFrameCache.RequestHover(path, rot, isImage: true);
        }
        else if (key.StartsWith("h|")) bmp = StillFrameCache.TryGetHover(path, rot);
        else if (key.StartsWith("s|"))
        {
            bmp = StillFrameCache.TryGetPreview(path, sec, rot);
            if (bmp == null && !StillFrameCache.PreviewFailed(path, sec, rot)) StillFrameCache.RequestPreview(path, sec, rot);
        }
        if (bmp != null)
        {
            // ほぼ 16:9 の画像（ほとんどの動画）は枠いっぱいに（縮めたときの端数で左右・上下に細い黒い線が出ないように）。それ以外は全体が入るように
            double aspect = (double)bmp.PixelWidth / Math.Max(1, bmp.PixelHeight);
            img.Stretch = Math.Abs(aspect - 16.0 / 9.0) < 0.02 ? Stretch.UniformToFill : Stretch.Uniform;
            img.Source = bmp; curKey = key; return;
        }
        // 撮れるまでは前の画像を残す（同じファイルで位置を動かしている途中）。別のファイル・なしなら消す。次のタイマーでまた取りに来る
        if (key.Length == 0 || !SamePath(curKey, key)) { img.Source = null; curKey = key.Length == 0 ? "" : "-"; }
    }

    private static bool SamePath(string a, string b)
    {
        int ia = a.IndexOf('|'), ib = b.IndexOf('|');
        if (ia < 0 || ib < 0) return false;
        string pa = a[(ia + 1)..], pb = b[(ib + 1)..];
        int ja = pa.IndexOf('|'), jb = pb.IndexOf('|');
        return string.Equals(ja < 0 ? pa : pa[..ja], jb < 0 ? pb : pb[..jb], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>小窓を出せるパッドか（MOV・PIC の動画、静止画にした動画、静止画。スライドショーと音声は出さない）</summary>
    private static bool PreviewTargetOf(PadSettings pad, out string? path, out bool isImage, out bool isStill)
    {
        path = pad.FilePath; isImage = false; isStill = false;
        if (string.IsNullOrEmpty(path) || PadSettings.IsSlideShowPath(path) || !System.IO.File.Exists(path)) return false;
        if (PadSettings.IsImagePath(path)) { isImage = true; return true; }
        if (!pad.IsVideo) return false;
        isStill = pad.IsStillFrame;
        return true;
    }

    private static string FormatPreviewSec(double sec)
    {
        int m = (int)(sec / 60);
        return $"{m}:{sec - m * 60:00.00}";
    }
}
