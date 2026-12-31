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
//    動画は再生開始位置から 10 秒を音なしでくり返し流す（v3.2.20〜。開くまでは開始位置のコマ。v3.2.16〜v3.2.19 は最初の 1 分でいちばん派手なコマ）。
//    静止画にした動画は止める位置のコマ、静止画はその画像。離す・押すと消える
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
        // 動画を流す（v3.2.20〜。音なし。DISPLAY の VLC とは別。開くまでは Main の画像を見せておく）
        public readonly MediaElement Video;
        private readonly RotateTransform _videoRotate = new();
        private readonly System.Windows.Threading.DispatcherTimer _loopTimer;
        private string? _videoPath;
        private int _videoRot;
        private double _videoFrom, _videoLen; // _videoLen <= 0 なら流しっぱなし（試聴）
        private bool _videoReady;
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
            Video = new MediaElement
            {
                LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true,
                Stretch = Stretch.Uniform, LayoutTransform = _videoRotate, Visibility = Visibility.Hidden, ScrubbingEnabled = false,
            };
            Video.MediaOpened += (_, _) =>
            {
                Video.Position = TimeSpan.FromSeconds(_videoFrom);
                Video.Play();
                _videoReady = true;
                // 1 コマ目が出るまで少し待ってから画像と入れ替える（黒が一瞬見えないように）
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                t.Tick += (_, _) => { t.Stop(); if (_videoReady) Video.Visibility = Visibility.Visible; };
                t.Start();
            };
            // 小窓が出る前に開こうとした Play は効かないので、出たときにもう一度（v3.2.20〜）
            Video.Loaded += (_, _) => { if (_videoPath != null) Video.Play(); };
            Video.MediaEnded  += (_, _) => Restart();
            Video.MediaFailed += (_, e) => { Logger.Log($"[Preview] video failed: {_videoPath} ({e.ErrorException?.Message})"); StopVideo(); };
            _loopTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _loopTimer.Tick += (_, _) =>
            {
                if (_videoReady && _videoLen > 0 && Video.Position.TotalSeconds >= _videoFrom + _videoLen) Restart();
            };
            Root.Children.Add(Main);
            Root.Children.Add(Video);
            Root.Children.Add(InsetBorder);
            Root.Children.Add(Label);
            Resize(w, h);
        }

        /// <summary>from 秒から len 秒をくり返し流す（len &lt;= 0 なら最後まで流す）。同じものならそのまま</summary>
        public void PlayVideo(string path, double from, double len, int rot)
        {
            int angle = (IkeSlideShow.VideoRotation.Read(path) + rot) % 360;
            if (_videoPath != null && string.Equals(_videoPath, path, StringComparison.OrdinalIgnoreCase)
                && Math.Abs(_videoFrom - from) < 0.005 && _videoLen == len && _videoRot == angle) return;
            bool samePath = _videoPath != null && string.Equals(_videoPath, path, StringComparison.OrdinalIgnoreCase) && _videoRot == angle;
            _videoFrom = from; _videoLen = len; _videoRot = angle;
            _videoRotate.Angle = angle;
            if (samePath && _videoReady)
            {
                Video.Position = TimeSpan.FromSeconds(from); // 同じファイルで位置だけ変わった
                Video.Play();
            }
            else
            {
                _videoPath = path;
                _videoReady = false;
                Video.Visibility = Visibility.Hidden;
                Video.Source = new Uri(path);
                Video.Play(); // 開く（MediaOpened で位置を合わせる）
            }
            _loopTimer.Start();
        }

        public void StopVideo()
        {
            _loopTimer.Stop();
            if (_videoPath == null) return;
            _videoPath = null;
            _videoReady = false;
            Video.Visibility = Visibility.Hidden;
            Video.Stop();
            Video.Close();
            Video.Source = null;
        }

        private void Restart()
        {
            if (_videoPath == null) return;
            if (_videoLen <= 0) { Video.Pause(); return; } // 試聴: 最後まで来たら止めておく
            Video.Position = TimeSpan.FromSeconds(_videoFrom);
            Video.Play();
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
        _hoverPane?.StopVideo();
    }

    /// <summary>流す長さ（再生開始位置から 10 秒をくり返す、v3.2.20〜）</summary>
    private const double PreviewLoopSec = 10;

    // 試聴中（v3.2.20〜。詳細設定の小窓で、試聴の位置から音といっしょに流す）
    private double _auditionFromSec = -1;
    private int _auditionKey = -1;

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

    /// <summary>詳細設定の試聴が始まった・止まったとき（v3.2.20〜。fromSec &lt; 0 = 止まった）</summary>
    private void NoteAudition(int key, double fromSec)
    {
        _auditionKey = fromSec >= 0 ? key : -1;
        _auditionFromSec = fromSec;
        if (_dialogPane != null && fromSec >= 0) _dialogPane.StopVideo(); // 頭から開き直して音と合わせる
    }

    /// <summary>パッド詳細設定を閉じたときに呼ぶ</summary>
    private void EndDialogPreview()
    {
        _auditionKey = -1; _auditionFromSec = -1;
        _dialogPane?.StopVideo();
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
                     && Environment.TickCount64 - _hoverEnterTick >= HoverDelayMs && AppIsActive();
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
        FillPane(_hoverPane!, path!, sec, rot, isImage, isStill);
        // 動画は再生開始位置から 10 秒をくり返し流す（音なし。開くまでは開始位置のコマ）
        if (!isImage && !isStill) _hoverPane!.PlayVideo(path!, sec, PreviewLoopSec, rot);
        else _hoverPane!.StopVideo();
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

    /// <summary>
    /// ikePon のどれかの窓が前面か（v3.2.21〜。メインの窓だけ見ていたので、DISPLAY を ON にして動画の窓が前面になると小窓が出なかった）。
    /// ほかのアプリを使っているときは出さない
    /// </summary>
    private static bool AppIsActive()
    {
        foreach (Window w in Application.Current.Windows)
            if (w.IsActive) return true;
        return false;
    }

    /// <summary>パッド詳細設定の横の小窓: 入力中の値で（マウスがどこにあっても出したまま）。出すものがなければ隠す</summary>
    private void UpdateDialogPreview()
    {
        if (_dialogPreviewWin == null || _dialogPane == null) return;
        var t = _previewDialog!.PreviewTarget;
        if (!_settings.PadHoverPreview || t.path == null)
        {
            _dialogPane.StopVideo();
            if (_dialogPreviewWin.IsVisible) _dialogPreviewWin.Hide();
            return;
        }
        FillPane(_dialogPane, t.path, t.sec, t.rot, t.isImage, t.isStill);
        // 試聴が終わったら（パッドが止まったら）10 秒のくり返しに戻す
        if (_auditionKey >= 0 && StateAt(_auditionKey) == ikePon.Audio.PadPlayState.Idle && _pendingAudioKey != _auditionKey)
        { _auditionKey = -1; _auditionFromSec = -1; }
        if (t.isImage || t.isStill) _dialogPane.StopVideo();
        else if (_auditionKey >= 0) _dialogPane.PlayVideo(t.path, _auditionFromSec, 0, t.rot); // 試聴: その位置から音といっしょに
        else _dialogPane.PlayVideo(t.path, t.sec, PreviewLoopSec, t.rot);                     // 再生開始位置から 10 秒をくり返す
        var (w, h) = PreviewSize(); // パッドのプレビューと同じ大きさ（v3.2.19〜）
        _dialogPane.Resize(w, h);
        if (!_dialogPreviewWin.IsVisible) _dialogPreviewWin.Show();
    }

    /// <summary>小窓の画像を入れる（動画は開始位置のコマ＝動画が開くまで、静止画にした動画は止める位置のコマ、静止画はその画像）</summary>
    private static void FillPane(PreviewPane pane, string path, double sec, int rot, bool isImage, bool isStill)
    {
        string label = "";
        string mainKey, insetKey = ""; // 右下の小さいコマは v3.2.20 で使わなくなった（動画を開始位置から流すため）
        if (isImage) mainKey = "i|" + path + "|" + rot;
        else
        {
            label = L.F(isStill ? "Str_Preview_Still" : "Str_Preview_Start", FormatPreviewSec(sec));
            mainKey = "s|" + StillFrameCache.KeyOf(path, sec, rot);
        }
        SetPreviewImage(pane.Main, ref pane.MainKey, mainKey, path, sec, rot);
        SetPreviewImage(pane.Inset, ref pane.InsetKey, insetKey, path, sec, rot);
        pane.InsetBorder.Visibility = insetKey.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (pane.Label.Text != label) pane.Label.Text = label;
        pane.Label.Visibility = label.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 小窓の画像を入れる。key が出し終えたものと同じなら何もしない（撮ってある画像は取り出すたびに作り直すため）。
    /// key: "i|" 静止画 / "s|" 開始位置（止める位置）のコマ / "" なし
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
