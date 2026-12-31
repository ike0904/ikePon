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
//    （v3.2.17〜。例: パッド 1 なら 3・4・7・8 の真ん中。乗せたパッドに重ならず、ウィンドウの大きさに合わせて大きくなる）（押す前に中身がわかる）。動画は最初の 1 分でいちばん派手なコマを大きく、
//    隅に開始位置のコマと時間。静止画にした動画は止める位置のコマ、静止画はその画像。離す・押すと消える
//  - パッド詳細設定を開いているあいだは、ダイアログの横に出したままにする（マウスを動かしても消えない）。入力中の開始位置（静止画は止める位置）・
//    回転・ファイルに付いてくる
public partial class MainWindow
{
    private const int HoverDelayMs = 350;
    private const double PreviewW = 320, PreviewH = 180;

    private Popup? _previewPopup;
    private Image _previewMain = null!, _previewInset = null!;
    private Border _previewInsetBorder = null!;
    private Grid _previewGrid = null!;
    private TextBlock _previewLabel = null!;

    private int  _hoverPadIdx = -1;    // マウスが乗っているパッド（0〜15。-1 = なし）
    private long _hoverEnterTick;
    private bool _hoverOnBadge;        // パッドの小ボタンの上（小窓は出さない）
    private bool _hoverSuppressed;     // 押したので、いったん離れるまで出さない
    private PadDetailDialog? _previewDialog; // 開いているパッド詳細設定（出したままにする）

    private void WireHoverPreview(UI.Controls.PadButton pad, int padIdx)
    {
        pad.MouseEnter += (_, _) => { _hoverPadIdx = padIdx; _hoverEnterTick = Environment.TickCount64; _hoverSuppressed = false; };
        pad.MouseLeave += (_, _) => { if (_hoverPadIdx == padIdx) _hoverPadIdx = -1; };
        pad.PreviewMouseDown += (_, _) => { _hoverSuppressed = true; HidePreviewPopup(); };
        pad.HintChanged += (_, hint) => { _hoverOnBadge = hint != null; if (hint == null) _hoverEnterTick = Environment.TickCount64; };
    }

    private void EnsurePreviewPopup()
    {
        if (_previewPopup != null) return;
        _previewMain = new Image { Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(_previewMain, BitmapScalingMode.HighQuality);
        _previewInset = new Image { Stretch = Stretch.Uniform };
        _previewInsetBorder = new Border
        {
            Width = 96, Height = 54, Background = Brushes.Black,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 6, 6), Child = _previewInset,
        };
        _previewLabel = new TextBlock
        {
            Foreground = Brushes.White, FontSize = 12, Padding = new Thickness(5, 1, 5, 2),
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(6, 0, 0, 6),
        };
        var grid = _previewGrid = new Grid { Width = PreviewW, Height = PreviewH, Background = Brushes.Black };
        grid.Children.Add(_previewMain);
        grid.Children.Add(_previewInsetBorder);
        grid.Children.Add(_previewLabel);
        _previewPopup = new Popup
        {
            Child = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), BorderThickness = new Thickness(1), Child = grid },
            Placement = PlacementMode.Custom, StaysOpen = true, IsHitTestVisible = false, Focusable = false,
            AllowsTransparency = false,
        };
        // パッド詳細設定のとき: ダイアログの右に入らなければ左（どちらも 6px あけて、ダイアログに重ねない）。入らなければ WPF が画面内に寄せる
        _previewPopup.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
        [
            new CustomPopupPlacement(new Point(targetSize.Width + 6, 0), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(-popupSize.Width - 6, 0), PopupPrimaryAxis.Horizontal),
        ];
    }

    private void HidePreviewPopup()
    {
        if (_previewPopup is { IsOpen: true }) _previewPopup.IsOpen = false;
    }

    /// <summary>UI タイマーから呼ぶ。出すもの・中身・場所を決める</summary>
    private void UpdatePreviewPopup()
    {
        if (!_settings.PadHoverPreview) { HidePreviewPopup(); return; }

        UIElement? anchor;
        string? path; double sec; int rot; bool isImage, isStill, highlight;
        PlacementMode mode; double offX = 0, offY = 0, w = PreviewW, h = PreviewH;
        if (_previewDialog != null)
        {
            // パッド詳細設定: 入力中の値で（マウスがどこにあっても出したまま）
            var t = _previewDialog.PreviewTarget;
            if (t.path == null || _previewDialog.Content is not UIElement root) { HidePreviewPopup(); return; }
            anchor = root; path = t.path; sec = t.sec; rot = t.rot; isImage = t.isImage; isStill = t.isStill; highlight = false;
            mode = PlacementMode.Custom;
        }
        else
        {
            var padBtn = _hoverPadIdx >= 0 && _hoverPadIdx < _padButtons.Length ? _padButtons[_hoverPadIdx] : null;
            var pad = _hoverPadIdx >= 0 ? PadAt(ViewKey(_hoverPadIdx)) : null;
            bool ready = padBtn != null && padBtn.IsMouseOver && !_hoverSuppressed && !_hoverOnBadge
                         && Mouse.LeftButton == MouseButtonState.Released && Mouse.RightButton == MouseButtonState.Released
                         && Environment.TickCount64 - _hoverEnterTick >= HoverDelayMs && IsActive;
            if (!ready || pad == null || !PreviewTargetOf(pad, out path, out isImage, out isStill)) { HidePreviewPopup(); return; }
            sec = pad.StartPositionSec; rot = PadSettings.NormalizeRotation(pad.RotationDeg); highlight = !isImage && !isStill;
            // 田の字の反対側（同じ上下・反対の左右）の 2×2 パッドの真ん中に、16:9 で入るだけ大きく
            int row = _hoverPadIdx / 4, col = _hoverPadIdx % 4;
            int r0 = row < 2 ? 0 : 2, c0 = col < 2 ? 2 : 0;
            var tl = _padButtons[r0 * 4 + c0];
            var br = _padButtons[(r0 + 1) * 4 + c0 + 1];
            Point q = br.TranslatePoint(new Point(br.ActualWidth, br.ActualHeight), tl);
            w = Math.Max(160, Math.Min(q.X - 8, (q.Y - 8) * 16 / 9));
            h = Math.Round(w * 9 / 16);
            offX = (q.X - w) / 2 - 1; offY = (q.Y - h) / 2 - 1; // 枠の 1px
            anchor = tl; mode = PlacementMode.Relative;
        }

        EnsurePreviewPopup();
        string label = "";
        string mainKey, insetKey = "";
        if (isImage) mainKey = "i|" + path + "|" + rot;
        else
        {
            label = L.F(isStill ? "Str_Preview_Still" : "Str_Preview_Start", FormatPreviewSec(sec));
            string startKey = "s|" + StillFrameCache.KeyOf(path!, sec, rot);
            if (highlight)
            {
                // 派手なコマを選び終えるまでは開始位置のコマを大きく出す
                bool hasHi = _previewMainKey == "h|" + path + "|" + rot || StillFrameCache.HasHover(path!, rot);
                mainKey  = hasHi ? "h|" + path + "|" + rot : startKey;
                insetKey = hasHi ? startKey : "";
                if (!hasHi) StillFrameCache.RequestHover(path!, rot, isImage: false);
            }
            else mainKey = startKey;
        }
        SetPreviewImage(_previewMain, ref _previewMainKey, mainKey, path!, sec, rot);
        SetPreviewImage(_previewInset, ref _previewInsetKey, insetKey, path!, sec, rot);
        _previewInsetBorder.Visibility = insetKey.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_previewLabel.Text != label) _previewLabel.Text = label;
        _previewLabel.Visibility = label.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_previewGrid.Width != w || _previewGrid.Height != h)
        {
            _previewGrid.Width = w; _previewGrid.Height = h;
            // 右下の開始位置のコマは 3 割の大きさ（最小 96×54）
            _previewInsetBorder.Width  = Math.Max(96, Math.Round(w * 0.3));
            _previewInsetBorder.Height = Math.Round(_previewInsetBorder.Width * 9 / 16);
        }
        if (!ReferenceEquals(_previewPopup!.PlacementTarget, anchor) || _previewPopup.Placement != mode)
        {
            _previewPopup.IsOpen = false;
            _previewPopup.PlacementTarget = anchor;
            _previewPopup.Placement = mode;
        }
        if (_previewPopup.HorizontalOffset != offX) _previewPopup.HorizontalOffset = offX;
        if (_previewPopup.VerticalOffset   != offY) _previewPopup.VerticalOffset   = offY;
        if (!_previewPopup.IsOpen) _previewPopup.IsOpen = true;
    }

    private string _previewMainKey = "", _previewInsetKey = "";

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
        if (bmp != null) { img.Source = bmp; curKey = key; return; }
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
