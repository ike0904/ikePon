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
        // Media Foundation で開けない動画は VLC で流す（v3.4.2〜。HEVC の拡張機能がない PC など。DISPLAY で出せるものは小窓にも出る）
        private readonly Image _vlcImage;
        private readonly RotateTransform _vlcRotate = new();
        private readonly Func<LibVLCSharp.Shared.LibVLC?> _vlcLib;
        private VlcFramePlayer? _vlc;
        private bool _useVlc;      // 今の動画は VLC で流している
        private int _padRot;       // パッドの回転（VLC は動画に入っている回転に自分で従うので、これだけ足す）
        private static readonly HashSet<string> MfFailed = new(StringComparer.OrdinalIgnoreCase); // Media Foundation で開けなかったファイル
        private readonly System.Windows.Threading.DispatcherTimer _tick;
        private string? _videoPath;
        private int _videoRot;
        private bool _videoReady;
        public readonly Border InsetBorder;
        public readonly TextBlock Label;
        public string MainKey = "", InsetKey = "";

        // 流し方（v3.2.21〜）: Loop = from から 10 秒をくり返す / Audition = 試聴（終了位置での挙動・フェードを再現）/ AfterEnd = 試聴が終わったあとの 5 秒
        private enum Mode { None, Loop, Audition, AfterEnd }
        private Mode _mode;
        private double _loopFrom;
        private AuditionSpec _au;
        private long _auStartTick, _afterEndTick;
        private bool _ended; // 試聴中にファイルの最後まで来た
        /// <summary>試聴の再現が終わった（そのまま終了・最終フレームで止めるの 5 秒後）。10 秒のくり返しに戻してよい</summary>
        public event Action? AuditionFinished;

        public PreviewPane(double w, double h, Func<LibVLCSharp.Shared.LibVLC?> vlcLib)
        {
            _vlcLib = vlcLib;
            _vlcImage = new Image { Stretch = Stretch.Uniform, LayoutTransform = _vlcRotate, Visibility = Visibility.Hidden };
            RenderOptions.SetBitmapScalingMode(_vlcImage, BitmapScalingMode.HighQuality);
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
                if (_useVlc) return;
                // 試聴は音が先に鳴り始めているので、開くまでにかかった分を足して合わせる
                double pos = _mode == Mode.Audition ? _au.From + (Environment.TickCount64 - _auStartTick) / 1000.0 : _loopFrom;
                Video.Position = TimeSpan.FromSeconds(pos);
                Video.Play();
                _videoReady = true;
                // 1 コマ目が出るまで少し待ってから画像と入れ替える（黒が一瞬見えないように）
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                t.Tick += (_, _) => { t.Stop(); if (_videoReady && _mode != Mode.AfterEnd) Video.Visibility = Visibility.Visible; };
                t.Start();
            };
            // 小窓が出る前に開こうとした Play は効かないので、出たときにもう一度（v3.2.20〜）
            Video.Loaded += (_, _) => { if (_videoPath != null && _mode is Mode.Loop or Mode.Audition) Video.Play(); };
            Video.MediaEnded  += (_, _) => { if (_mode == Mode.Loop) Seek(_loopFrom); else if (_mode == Mode.Audition) _ended = true; };
            Video.MediaFailed += (_, e) =>
            {
                Logger.Log($"[Preview] video failed: {_videoPath} ({e.ErrorException?.Message})");
                if (_videoPath != null) MfFailed.Add(_videoPath);
                // VLC で開き直す（用意できていなければあきらめて画像のまま）
                if (_videoPath != null && !_useVlc && _vlcLib() != null) OpenVlc(_videoPath, _padRot, _mode == Mode.Audition ? AuditionPos() : _loopFrom);
                else StopVideo();
            };
            _tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _tick.Tick += (_, _) => OnTick();
            Root.Children.Add(Main);
            Root.Children.Add(Video);
            Root.Children.Add(_vlcImage);
            Root.Children.Add(InsetBorder);
            Root.Children.Add(Label);
            Resize(w, h);
        }

        /// <summary>from 秒から 10 秒をくり返し流す（同じものならそのまま。試聴の再現中は何もしない）</summary>
        public void PlayLoop(string path, double from, int rot)
        {
            if (_mode is Mode.Audition or Mode.AfterEnd) return;
            int angle = Angle(path, rot);
            if (_mode == Mode.Loop && SameVideo(path, angle) && Math.Abs(_loopFrom - from) < 0.005) return;
            _mode = Mode.Loop;
            _loopFrom = from;
            SetVideoOpacity(1);
            Main.Visibility = Visibility.Visible;
            Open(path, angle, from);
        }

        /// <summary>試聴を再現する（音といっしょに。終了位置での挙動・フェードイン・フェードアウトも）</summary>
        public void PlayAudition(string path, AuditionSpec spec, int rot)
        {
            _mode = Mode.Audition;
            _au = spec;
            _auStartTick = Environment.TickCount64;
            _ended = false;
            Main.Visibility = Visibility.Visible;
            SetVideoOpacity(spec.FadeIn > 0.01 ? 0 : 1);
            Open(path, Angle(path, rot), spec.From);
        }

        /// <summary>試聴をやめて 10 秒のくり返しに戻せる状態にする（■ 停止）</summary>
        public void CancelAudition()
        {
            if (_mode is not (Mode.Audition or Mode.AfterEnd)) return;
            _mode = Mode.None;
            SetVideoOpacity(1);
            Main.Visibility = Visibility.Visible;
        }

        private int Angle(string path, int rot) { _padRot = rot; return (IkeSlideShow.VideoRotation.Read(path) + rot) % 360; }

        /// <summary>試聴の今の位置（音が先に鳴っているので、始めてからの時間で）</summary>
        private double AuditionPos() => _au.From + (Environment.TickCount64 - _auStartTick) / 1000.0;

        // 流しているほう（MediaElement か VLC）
        private UIElement VideoElem => _useVlc ? _vlcImage : Video;
        private double VideoPos => _useVlc ? _vlc?.Position ?? 0 : Video.Position.TotalSeconds;
        private double? VideoLength => _useVlc ? (_vlc is { Duration: > 0 } v ? v.Duration : null)
                                     : Video.NaturalDuration.HasTimeSpan ? Video.NaturalDuration.TimeSpan.TotalSeconds : null;
        private void SetVideoOpacity(double op) { Video.Opacity = op; _vlcImage.Opacity = op; }
        private void PauseVideo() { if (_useVlc) _vlc?.Pause(); else Video.Pause(); }

        /// <summary>VLC で開く（Media Foundation で開けなかった動画）</summary>
        private void OpenVlc(string path, int padRot, double pos)
        {
            var lib = _vlcLib();
            if (lib == null) return;
            if (!_useVlc) { Video.Visibility = Visibility.Hidden; Video.Stop(); Video.Close(); Video.Source = null; }
            _useVlc = true;
            _videoPath = path;
            _videoReady = false;
            _vlcRotate.Angle = padRot;
            _vlcImage.Visibility = Visibility.Hidden;
            if (_vlc == null)
            {
                _vlc = new VlcFramePlayer(lib, Root.Dispatcher);
                _vlc.BitmapChanged += bmp => _vlcImage.Source = bmp;
                _vlc.FirstFrame += () =>
                {
                    if (_videoPath == null || !_useVlc) return;
                    _videoReady = true;
                    if (_mode != Mode.AfterEnd) _vlcImage.Visibility = Visibility.Visible;
                    // 試聴は音が先に鳴り始めているので、開くまでにかかった分ずれていたら合わせる
                    if (_mode == Mode.Audition && Math.Abs(_vlc!.Position - AuditionPos()) > 0.3) _vlc.Seek(AuditionPos());
                };
                _vlc.Ended += () => { if (_mode == Mode.Loop) Seek(_loopFrom); else if (_mode == Mode.Audition) _ended = true; };
                _vlc.Failed += err => { Logger.Log($"[Preview] VLC failed: {_videoPath} ({err})"); StopVideo(); };
            }
            Logger.Log($"[Preview] VLC: {System.IO.Path.GetFileName(path)} at {pos:F2}s");
            _vlc.Open(path, pos);
            _tick.Start();
        }

        private bool SameVideo(string path, int angle) =>
            _videoPath != null && string.Equals(_videoPath, path, StringComparison.OrdinalIgnoreCase) && _videoRot == angle;

        private void Open(string path, int angle, double pos)
        {
            // Media Foundation で開けなかったファイルは、はじめから VLC で
            if (MfFailed.Contains(path) && _vlcLib() != null)
            {
                // 向きも覚える（覚えないと SameVideo が毎回「別の動画」になり、タイマーのたびに頭へ戻ってちらついていた）
                _videoRot = angle;
                bool same = _useVlc && _videoReady && _videoPath != null && string.Equals(_videoPath, path, StringComparison.OrdinalIgnoreCase);
                if (same)
                {
                    _vlcRotate.Angle = _padRot;
                    Seek(pos);
                    if (_mode != Mode.AfterEnd) _vlcImage.Visibility = Visibility.Visible;
                    _tick.Start();
                }
                else OpenVlc(path, _padRot, pos);
                return;
            }
            if (_useVlc) StopVlc();
            bool samePath = _videoPath != null && string.Equals(_videoPath, path, StringComparison.OrdinalIgnoreCase);
            if (samePath && _videoReady)
            {
                // 同じファイル: 位置と向きだけ変える（v3.2.26〜。回転を変えたときに開き直すと、同じファイルでは開き終わりの合図が来ず止まっていた）
                _videoRot = angle;
                _videoRotate.Angle = angle;
                Seek(pos);
                if (_mode != Mode.AfterEnd) Video.Visibility = Visibility.Visible;
            }
            else
            {
                _videoPath = path;
                _videoRot = angle;
                _videoRotate.Angle = angle;
                _videoReady = false;
                Video.Visibility = Visibility.Hidden;
                Video.Source = new Uri(path);
                Video.Play(); // 開く（MediaOpened で位置を合わせる）
            }
            _tick.Start();
        }

        private void Seek(double sec)
        {
            if (_useVlc) { _vlc?.Seek(sec); return; }
            Video.Position = TimeSpan.FromSeconds(sec);
            Video.Play();
        }

        private void StopVlc()
        {
            if (!_useVlc) return;
            _useVlc = false;
            _vlcImage.Visibility = Visibility.Hidden;
            _vlc?.Stop();
        }

        private void OnTick()
        {
            if (!_videoReady && _mode != Mode.AfterEnd) return;
            switch (_mode)
            {
                case Mode.Loop:
                    if (VideoPos >= _loopFrom + PreviewLoopSec) Seek(_loopFrom);
                    break;

                case Mode.Audition:
                {
                    double pos = VideoPos;
                    double end = _au.End > 0 ? _au.End : VideoLength ?? double.MaxValue;
                    // フェードイン（試聴を始めてから）・フェードアウト（終了位置の手前）。音と同じ時間
                    double op = 1;
                    double el = (Environment.TickCount64 - _auStartTick) / 1000.0;
                    if (_au.FadeIn > 0.01 && el < _au.FadeIn) op = el / _au.FadeIn;
                    if (_au.FadeOut > 0.01 && pos > end - _au.FadeOut) op = Math.Min(op, (end - pos) / _au.FadeOut);
                    SetVideoOpacity(Math.Clamp(op, 0, 1));
                    if (!_ended && pos < end - 0.03) break;
                    _ended = false;
                    switch (_au.After)
                    {
                        case AfterPlaybackBehavior.Loop:
                            // ループ: ループ再生開始位置（なければ再生開始位置）へ。折り返しではフェードしない
                            SetVideoOpacity(1);
                            Seek(_au.LoopStart);
                            break;
                        case AfterPlaybackBehavior.FreezeLastFrame:
                            // 最終フレームで止める: 止めたまま 5 秒
                            PauseVideo();
                            SetVideoOpacity(1);
                            _mode = Mode.AfterEnd; _afterEndTick = Environment.TickCount64;
                            break;
                        default:
                            // そのまま終了（次を再生も、この小窓ではここで終わり）: 黒にして 5 秒
                            PauseVideo();
                            VideoElem.Visibility = Visibility.Hidden;
                            Main.Visibility = Visibility.Hidden;
                            _mode = Mode.AfterEnd; _afterEndTick = Environment.TickCount64;
                            break;
                    }
                    break;
                }

                case Mode.AfterEnd:
                    if (Environment.TickCount64 - _afterEndTick < AfterEndWaitMs) break;
                    // 5 秒たったら 10 秒のくり返しへ（呼び出し側が PlayLoop する）
                    _mode = Mode.None;
                    SetVideoOpacity(1);
                    Main.Visibility = Visibility.Visible;
                    AuditionFinished?.Invoke();
                    break;
            }
        }

        public void StopVideo()
        {
            _tick.Stop();
            _mode = Mode.None;
            Main.Visibility = Visibility.Visible;
            SetVideoOpacity(1);
            if (_videoPath == null) return;
            _videoPath = null;
            _videoReady = false;
            StopVlc();
            Video.Visibility = Visibility.Hidden;
            Video.Stop();
            Video.Close();
            Video.Source = null;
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
    /// <summary>試聴が「そのまま終了」「最終フレームで止める」で終わったあと、10 秒のくり返しに戻るまで（v3.2.21〜）</summary>
    private const int AfterEndWaitMs = 5000;

    /// <summary>試聴の再現に使う値（v3.2.21〜）。End &lt;= 0 はファイルの最後。LoopStart はループで戻る位置</summary>
    private readonly record struct AuditionSpec(double From, double End, AfterPlaybackBehavior After, double LoopStart, double FadeIn, double FadeOut);

    // 試聴（v3.2.20〜。詳細設定の小窓で、試聴の位置から音といっしょに流す。v3.2.21〜 終了位置での挙動・フェードも再現）
    private AuditionSpec? _auditionToStart; // 次のタイマーで小窓の試聴を始める

    /// <summary>パッド詳細設定を開いたときに呼ぶ（ダイアログが出てから小窓のウィンドウを作る。モーダルの外のウィンドウは押せなくなるため）</summary>
    private void BeginDialogPreview(PadDetailDialog dlg)
    {
        _previewDialog = dlg;
        HidePreviewPopup();
        dlg.ContentRendered += (_, _) =>
        {
            if (_previewDialog != dlg) return;
            var (pw, ph) = PreviewSize();
            // 小窓の中身は 1 つを使い回す（v3.4.4〜。開くたびに作ると、VLC の再生役を作っては片付けるたびにハンドルが少しずつ残っていた）
            _dialogPane ??= new PreviewPane(pw, ph, () => _movieCtrl.ReadyLibVLC);
            _dialogPane.Resize(pw, ph);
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

    /// <summary>詳細設定の試聴が始まった（pad は入力中の値を入れたもの）・止まった（pad = null）とき（v3.2.20〜）</summary>
    private void NoteAudition(PadSettings? pad, double fromSec)
    {
        if (pad == null) { _auditionToStart = null; _dialogPane?.CancelAudition(); return; }
        _auditionToStart = new AuditionSpec(
            From: fromSec,
            End: pad.EndPositionSec,
            After: pad.AfterPlayback,
            LoopStart: pad.LoopStartSec >= 0 ? pad.LoopStartSec : pad.StartPositionSec,
            FadeIn: _playback.FadeInSecOf(pad),
            FadeOut: _playback.EndFadeSecOf(pad));
    }

    /// <summary>パッド詳細設定を閉じたときに呼ぶ</summary>
    private void EndDialogPreview()
    {
        _auditionToStart = null;
        _dialogPane?.StopVideo();
        _previewDialog = null;
        if (_dialogPreviewWin != null)
        {
            // 場所は閉じるときに覚える（DialogPlacement）。ダイアログといっしょにもう閉じていることもある
            try { _dialogPreviewWin.Close(); } catch (InvalidOperationException) { }
            _dialogPreviewWin.Content = null; // 中身は次のダイアログの小窓で使い回すので外しておく
            _dialogPreviewWin = null;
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
            _hoverPane = new PreviewPane(w, h, () => _movieCtrl.ReadyLibVLC);
            _previewPopup = new Popup
            {
                // 画面全体を縮めているときは小窓も同じだけ縮める（Popup は場所だけ縮めた座標に合わせ、中身は縮まないため。v3.3.1〜）
                Child = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), BorderThickness = new Thickness(1), Child = _hoverPane.Root,
                                     LayoutTransform = _rootScale },
                Placement = PlacementMode.Relative, StaysOpen = true, IsHitTestVisible = false, Focusable = false, AllowsTransparency = false,
            };
        }
        FillPane(_hoverPane!, path!, sec, rot, isImage, isStill);
        // 動画は再生開始位置から 10 秒をくり返し流す（音なし。開くまでは開始位置のコマ）
        if (!isImage && !isStill) _hoverPane!.PlayLoop(path!, sec, rot);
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
        if (t.isImage || t.isStill) { _auditionToStart = null; _dialogPane.StopVideo(); }
        else if (_auditionToStart is { } au)
        {
            // 試聴: その位置から音といっしょに。終了位置での挙動（ループ・最終フレーム・そのまま終了）とフェードも再現し、
            // 終わったら 5 秒おいて 10 秒のくり返しへ（PreviewPane が戻す）
            _auditionToStart = null;
            _dialogPane.PlayAudition(t.path, au, t.rot);
        }
        else _dialogPane.PlayLoop(t.path, t.sec, t.rot); // 再生開始位置から 10 秒をくり返す（試聴の再現中は何もしない）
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
