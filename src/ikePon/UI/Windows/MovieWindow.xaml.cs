using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ikePon.Model;
using LibVLCSharp.Shared;

namespace ikePon.UI.Windows;

// LibVLCSharp.WPF の VideoView は内部に ForegroundWindow（独立した Topmost WPF Window）を持つ。
// → リフレクションで ForegroundWindow を取得し Window.Opacity でフェードアウトを実現。
// → ダブルクリックは WH_MOUSE_LL グローバルフックで検出（VLC が別スレッドでも動作）。
public partial class MovieWindow : Window
{
    private readonly AppSettings _settings;
    private readonly LibVLC _libVLC;
    private LibVLCSharp.Shared.MediaPlayer _mediaPlayer;
    private readonly Func<int, LibVLC> _libVLCFor; // 回転ごとの VLC（v3.0.2〜）
    private int _playerRotation;                   // 今の再生役の回転

    // 映像フェードアウトタイマー（_fgStandbyLayer を Opacity 0→1 でフェードイン）
    private DispatcherTimer? _fadeTimer;
    private long   _fadeStartTick;
    private double _fadeDurationSec;
    private double _fadeStartOpacity; // フェードイン途中からフェードアウトする場合の開始値（映像: レイヤー / 静止画: 画像）

    // パッドのフェードイン（映像: 黒レイヤーを 1→0 / 静止画: 画像を 0→1）
    private DispatcherTimer? _contentFadeInTimer;
    private long   _contentFadeInStartTick;
    private double _contentFadeInSec;
    private bool   _contentFadeInIsImage;
    private double _pendingFadeInSec; // PlayVideo で指定され、映像の初回フレーム表示時に開始する

    // 開始位置＝終了位置の動画（最終フレームで止める）: :stop-time を使わず、初回フレーム表示時に一時停止して静止画にする
    // （start-time と stop-time が同じだと VLC がフレームを出さずに即終了し、黒画面になるため）
    private bool   _stillFrame;
    private double _stillFrameSec;
    // 静止画を、裏で撮っておいた画像（StillFrameCache）で出している（VLC は使っていない、v3.2.14〜）
    private bool   _stillSnapshot;
    private int    _stillRotation;

    // 最後まで再生した後「フェードアウト」: 終了位置（未指定なら末尾）から逆算した位置で映像フェードアウトを開始済みか
    private volatile bool _endFadeStarted;

    // スタンバイ画像フェードインタイマー
    private DispatcherTimer? _standbyFadeInTimer;
    private long _standbyFadeInStartTick;

    private bool   _isFullScreen;
    private bool   _isFullScreenTransitioning; // 高速連打による状態破損防止

    // WM_SIZING による 16:9 アスペクト比強制
    private int _ncWidthPx  = -1; // 非クライアント幅（ピクセル）。Loaded 後に計算
    private int _ncHeightPx = -1;
    private double _savedLeft, _savedTop, _savedWidth, _savedHeight;

    private string? _currentFilePath;
    private AfterPlaybackBehavior _afterPlayback = AfterPlaybackBehavior.Stop;
    private bool            _videoVisible;
    private volatile int    _playSession; // volatile: VLC スレッドから EndReached 時に読む

    // PositionChanged によるループ検出 & 初回フレーム検知
    private float          _lastPosition;
    private volatile bool  _loopEndHandled;
    private double         _videoEndSec = -1; // PlayVideo に渡された endSec（:stop-time の基準）

    // PositionChanged で VLC の初回フレームデコードを検知して VideoView を表示する
    private volatile bool _waitingFirstFrame;
    private volatile int  _firstFrameSession;
    private DispatcherTimer? _firstFrameFallbackTimer; // UI スレッドのみ使用
    // ForegroundWindow の背景を黒に保ち続けるポーリングタイマー（Playing〜映像表示まで）
    private DispatcherTimer? _bgFixTimer;

    // レターボックス黒帯オーバーレイ（ForegroundWindow._grid への WPF Rectangle 追加）
    private static readonly System.Reflection.BindingFlags _reflFlags =
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
    private Window? _fgWin;
    private Grid?   _fgGrid;
    private readonly List<UIElement> _letterboxElements = new();
    // ForegroundWindow 内スタンバイレイヤー（VideoView 常時 Visible 化に伴い WPF StandbyLayer の代替）
    private Grid?  _fgStandbyLayer;
    private Image? _fgStandbyImage;

    public bool IsBuffering { get; private set; }

    /// <summary>
    /// DISPが点灯中にスタンバイ画像なし・映像なし・バッファ中でもない = 黒画面状態
    /// </summary>
    public bool IsBlackScreen =>
        !IsBuffering && !_videoVisible && (_fgStandbyImage?.Source ?? StandbyImage.Source) == null && _slide == null
        && !StandbyVideoShown && StandbyEnabled; // STANDBY PIC OFF でわざと黒にしているときは警告しない

    // WH_MOUSE_LL フック（ダブルクリック検出）
    private IntPtr _mouseHook = IntPtr.Zero;
    private LowLevelMouseProc? _mouseProcDelegate;
    private long _lastLBtnDownTick;
    private int  _lastLBtnDownX, _lastLBtnDownY;

    private static readonly HashSet<string> VideoExts =
        new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".mkv", ".avi", ".wmv" };
    private static readonly HashSet<string> ImageExts =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

    // ───────────────────────── Win32 P/Invoke ─────────────────────────

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern int  GetDoubleClickTime();
    [DllImport("user32.dll")] private static extern int  GetSystemMetrics(int nIndex);

    private const int WM_SIZING       = 0x0214;
    private const int WMSZ_LEFT       = 1;
    private const int WMSZ_RIGHT      = 2;
    private const int WMSZ_TOP        = 3;
    private const int WMSZ_TOPLEFT    = 4;
    private const int WMSZ_TOPRIGHT   = 5;
    private const int WMSZ_BOTTOM     = 6;
    private const int WMSZ_BOTTOMLEFT = 7;

    // グローバルマウスフック（ダブルクリック検出）
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] private static extern bool   UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandle(string? lpModuleName);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT pt);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
    private const uint GA_ROOT = 2, GW_OWNER = 4;
    private const int WH_MOUSE_LL    = 14;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const double DefaultWindowWidth  = 1280;
    private const double MinClientWidth      = 320; // 映る部分の最小幅（高さは 16:9 で 180）
    private const int SM_CXDOUBLECLK = 36;
    private const int SM_CYDOUBLECLK = 37;

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)] private struct RECT  { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData, flags, time;
        public IntPtr dwExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }

    // ───────────────────────── Public API ─────────────────────────

    public bool IsFullScreen => _isFullScreen;
    public bool IsFading     => _fadeTimer != null;

    // 静止画を表示中（静止画は _fgStandbyImage に載せているため、フェードは画像の Opacity で行う）
    private bool _imageShown;
    private bool _fadingImage;
    public event Action<bool>? FullScreenChanged;
    // 動画がループ終端に達したとき（AfterPlayback=Loop）に発火。再起動はMainWindowが担う。
    public event Action? LoopEndReached;
    // 映像が画面に表示された瞬間に発火。パラメータは VLC の現在再生位置（ms）。音声同期補正用。
    public event Action<long>? VideoShown;
    // 動画が最終フレームで静止したとき（AfterPlayback=FreezeLastFrame + EndReached）に発火。
    public event Action? VideoFreezeAtEnd;
    // フェード中に動画が終端に達したとき（AfterPlayback=Stop/Loop + EndReached + _fadeTimer!=null）に発火。
    public event Action? VideoEndedWhileFading;

    // VLC の現在再生位置をミリ秒で返す。再生中でなければ -1。
    public long GetCurrentTimeMs() =>
        _mediaPlayer.State == VLCState.Playing ? _mediaPlayer.Time : -1L;

    public MovieWindow(AppSettings settings, LibVLC libVLC, Func<int, LibVLC> libVLCFor)
    {
        _settings    = settings;
        _libVLC      = libVLC;
        _libVLCFor   = libVLCFor;
        _mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);

        InitializeComponent();

        Loaded += (_, _) =>
        {
            VideoView.MediaPlayer = _mediaPlayer;
            // ForegroundWindow は OnApplyTemplate() で生成される。Loaded 後にキャッシュしておく。
            CacheFgWin();
            // ウィンドウリサイズ時にレターボックス黒帯を再計算する
            VideoView.SizeChanged += (_, _) => { if (_videoVisible) ApplyLetterboxBlackOverlay(); };
            Debug.WriteLine("[MW] Loaded: MediaPlayer assigned");
        };

        WirePlayer(_mediaPlayer);

        if (_settings.MovieWindowX.HasValue)
        {
            Left = _settings.MovieWindowX.Value;
            Top  = _settings.MovieWindowY ?? 0;
        }
        // 大きさは OnSourceInitialized で映る部分（題名の帯を除く）を基準に決める
        // 初期表示は黒（スタンバイ画像は ShowStandby() 呼び出し時にロード）
    }

    // ───────────────────────── VLC の再生役 ─────────────────────────

    private void WirePlayer(LibVLCSharp.Shared.MediaPlayer mp)
    {
        mp.Playing          += Vlc_Playing;
        mp.EndReached       += Vlc_EndReached;
        mp.EncounteredError += Vlc_Error;
        mp.PositionChanged  += Vlc_PositionChanged;
    }

    private void UnwirePlayer(LibVLCSharp.Shared.MediaPlayer mp)
    {
        mp.Playing          -= Vlc_Playing;
        mp.EndReached       -= Vlc_EndReached;
        mp.EncounteredError -= Vlc_Error;
        mp.PositionChanged  -= Vlc_PositionChanged;
    }

    private void Vlc_Playing(object? sender, EventArgs e) => Dispatcher.BeginInvoke(OnMediaPlaying);

    private void Vlc_EndReached(object? sender, EventArgs e)
    {
        int sess = _playSession; // volatile read: PrepareForPlay が先に走っていた場合にずれを検出
        Logger.Log($"[MW] EndReached fired (VLC thread, session={sess})");
        Dispatcher.BeginInvoke(() => OnMediaEnded(sess));
    }

    private void Vlc_Error(object? sender, EventArgs e) => Dispatcher.BeginInvoke(OnMediaError);

    // EndReached が来ない .mov 対策：位置の後半→前半ジャンプでループ終端を検出する
    private void Vlc_PositionChanged(object? sender, MediaPlayerPositionChangedEventArgs e) => CheckLoopFromPosition(e.Position);

    /// <summary>
    /// 再生役を、回転 rot の VLC のものに差し替える（v3.0.2〜。VLC の回転は VLC 全体の設定でしか効かないため）。
    /// 前の再生役は裏で止めて片付ける
    /// </summary>
    private void UsePlayerForRotation(int rot)
    {
        if (rot == _playerRotation) return;
        var old = _mediaPlayer;
        var mp  = new LibVLCSharp.Shared.MediaPlayer(_libVLCFor(rot));
        IntPtr hwnd = old.Hwnd; // 映像の面（ForegroundWindow 内の窓）
        UnwirePlayer(old);
        // 前の再生役が映像の面を手放してから渡す（止めきる前に渡すと、前の後片付けで面が消えて白くなる）
        try { old.Stop(); } catch { }
        WirePlayer(mp);
        _mediaPlayer = mp;
        _playerRotation = rot;
        VideoView.MediaPlayer = mp;
        // 面を受け取れていないと VLC が自分の窓を作ってそこへ映してしまうので、必ず同じ面を渡す
        if (mp.Hwnd == IntPtr.Zero && hwnd != IntPtr.Zero) mp.Hwnd = hwnd;
        Task.Run(() => { try { old.Dispose(); } catch { } });
        Logger.Log($"[MW] VLC player switched: rotation={rot} hwnd={mp.Hwnd} (old {hwnd})");
    }

    // ───────────────────────── グローバルマウスフック ─────────────────────────

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        (PresentationSource.FromVisual(this) as HwndSource)?.AddHook(WndProc);
        InstallGlobalMouseHook();

        // 枠と題名の帯の大きさ（ピクセル）を測っておく（WM_SIZING での 16:9 強制と、映る部分の大きさの計算に使う）
        var hwnd = new WindowInteropHelper(this).Handle;
        if (GetWindowRect(hwnd, out var wr) && GetClientRect(hwnd, out var cr))
        {
            _ncWidthPx  = (wr.right - wr.left) - (cr.right - cr.left);
            _ncHeightPx = (wr.bottom - wr.top) - (cr.bottom - cr.top);
        }
        // 最小は映る部分で 320×180
        var (nw, nh) = NcSizeDip();
        MinWidth  = MinClientWidth + nw;
        MinHeight = Math.Round(MinClientWidth * 9.0 / 16.0) + nh;
        // 映る部分（題名の帯を除く）を 16:9 に。設定は映る部分の幅（なければ 1280×720）
        SetClientWidth(Math.Max(_settings.MovieWindowWidth ?? DefaultWindowWidth, MinClientWidth));
    }

    // 枠と題名の帯の大きさ（DIP）
    private (double w, double h) NcSizeDip()
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        return (Math.Max(_ncWidthPx, 0) / dpi.DpiScaleX, Math.Max(_ncHeightPx, 0) / dpi.DpiScaleY);
    }

    /// <summary>
    /// 映る部分を 1280×720 にして、指定の窓と同じモニターの作業領域の真ん中に置く（v3.3.5〜。表示メニューの「DISPLAY を初期サイズに戻す」）。
    /// 先にそのモニターへ動かしてから（DPI が変わるため）大きさを決める。作業領域の 9 割に入らないときは 9 割に
    /// </summary>
    public void ResetPlacement(IntPtr nearHwnd)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(nearHwnd, 2 /*DEFAULTTONEAREST*/), ref mi)) return;
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        GetWindowRect(hwnd, out var r);
        int w = r.right - r.left, h = r.bottom - r.top;
        int workW = mi.rcWork.right - mi.rcWork.left, workH = mi.rcWork.bottom - mi.rcWork.top;
        SetWindowPos(hwnd, IntPtr.Zero, mi.rcWork.left + (workW - w) / 2, mi.rcWork.top + (workH - h) / 2, 0, 0,
                     0x0001 /*NOSIZE*/ | 0x0004 /*NOZORDER*/ | 0x0010 /*NOACTIVATE*/);
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            var m  = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
            var tl = m.Transform(new Point(mi.rcWork.left,  mi.rcWork.top));
            var br = m.Transform(new Point(mi.rcWork.right, mi.rcWork.bottom));
            double ww = br.X - tl.X, wh = br.Y - tl.Y;
            var (nw, nh) = NcSizeDip();
            double cw = Math.Min(DefaultWindowWidth, Math.Min((ww - nw) * 0.9, (wh - nh) * 0.9 * 16.0 / 9.0));
            SetClientWidth(Math.Max(MinClientWidth, Math.Floor(cw)));
            Left = tl.X + Math.Max(0, (ww - Width)  / 2);
            Top  = tl.Y + Math.Max(0, (wh - Height) / 2);
        }));
    }

    // 映る部分の幅を指定して、16:9 の大きさにする
    private void SetClientWidth(double clientW)
    {
        var (nw, nh) = NcSizeDip();
        Width  = clientW + nw;
        Height = Math.Round(clientW * 9.0 / 16.0) + nh;
    }

    // 映る部分は常に 16:9。窓の中（全画面・最大化・スナップなどで 16:9 でないとき）では真ん中に置き、周りは黒
    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (Content is not FrameworkElement root || root.Parent == null) return;
        // 題名の帯を除いた中身の大きさは Windows から直接取る（最大化では題名の帯が残り、枠が画面外にはみ出すため、窓の大きさからは引き算できない）
        double aw, ah;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out var cr))
        {
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
            aw = Math.Max((cr.right - cr.left) / dpi.DpiScaleX, 1);
            ah = Math.Max((cr.bottom - cr.top) / dpi.DpiScaleY, 1);
        }
        else
        {
            var (nw, nh) = WindowStyle == WindowStyle.None ? (0.0, 0.0) : NcSizeDip();
            aw = Math.Max(ActualWidth - nw, 1); ah = Math.Max(ActualHeight - nh, 1);
        }
        if (aw * 9.0 > ah * 16.0) { RootGrid.Height = ah; RootGrid.Width = Math.Round(ah * 16.0 / 9.0); }
        else                      { RootGrid.Width = aw; RootGrid.Height = Math.Round(aw * 9.0 / 16.0); }
    }

    // ─── WM_SIZING: 16:9 アスペクト比強制 ────────────────────────────────────

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_SIZING && !_isFullScreen && _ncWidthPx >= 0)
        {
            const double ratio = 16.0 / 9.0;
            var rc   = Marshal.PtrToStructure<RECT>(lParam);
            int edge = (int)wParam;

            int clientW = rc.right  - rc.left - _ncWidthPx;
            int clientH = rc.bottom - rc.top  - _ncHeightPx;

            switch (edge)
            {
                case WMSZ_TOP:
                case WMSZ_BOTTOM:
                    // 高さが基準 → 幅（右端）を調整
                    rc.right = rc.left + (int)Math.Round(clientH * ratio) + _ncWidthPx;
                    break;
                case WMSZ_LEFT:
                case WMSZ_RIGHT:
                    // 幅が基準 → 高さ（下端）を調整
                    rc.bottom = rc.top + (int)Math.Round(clientW / ratio) + _ncHeightPx;
                    break;
                case WMSZ_TOPLEFT:
                case WMSZ_TOPRIGHT:
                    // 幅が基準 → 上端を調整
                    rc.top = rc.bottom - (int)Math.Round(clientW / ratio) - _ncHeightPx;
                    break;
                default: // WMSZ_BOTTOMLEFT, WMSZ_BOTTOMRIGHT
                    // 幅が基準 → 下端を調整
                    rc.bottom = rc.top + (int)Math.Round(clientW / ratio) + _ncHeightPx;
                    break;
            }

            Marshal.StructureToPtr(rc, lParam, false);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void InstallGlobalMouseHook()
    {
        _mouseProcDelegate = GlobalMouseProc;
        using var proc = System.Diagnostics.Process.GetCurrentProcess();
        using var mod  = proc.MainModule!;
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProcDelegate, GetModuleHandle(mod.ModuleName), 0);
        Debug.WriteLine($"[MW] WH_MOUSE_LL hook installed: {_mouseHook}");
    }

    private void UninstallGlobalMouseHook()
    {
        if (_mouseHook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_mouseHook);
        _mouseHook         = IntPtr.Zero;
        _mouseProcDelegate = null;
    }

    /// <summary>その場所の一番手前の窓がこの窓か（映像を描く LibVLCSharp の窓はこの窓が持ち主の別の窓なので、持ち主をたどる）</summary>
    private static bool IsMineAt(POINT pt, IntPtr myHwnd)
    {
        for (var h = GetAncestor(WindowFromPoint(pt), GA_ROOT); h != IntPtr.Zero; h = GetWindow(h, GW_OWNER))
            if (h == myHwnd) return true;
        return false;
    }

    // WH_MOUSE_LL コールバック：左クリックでダブルクリック検出、右クリックでウィンドウサイズリセット。
    private IntPtr GlobalMouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsVisible)
        {
            int msg    = (int)wParam;
            var hook   = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var myHwnd = new WindowInteropHelper(this).Handle;
            if (myHwnd != IntPtr.Zero && GetWindowRect(myHwnd, out var rc) &&
                hook.pt.x >= rc.left && hook.pt.x <= rc.right &&
                hook.pt.y >= rc.top  && hook.pt.y <= rc.bottom &&
                IsMineAt(hook.pt, myHwnd)) // 手前にほかの窓（メイン画面など）が重なっているときは反応しない（v3.3.2〜）
            {
                if (msg == WM_LBUTTONDOWN)
                {
                    long now = Environment.TickCount64;
                    if (_lastLBtnDownTick > 0 &&
                        now - _lastLBtnDownTick <= GetDoubleClickTime() &&
                        Math.Abs(hook.pt.x - _lastLBtnDownX) <= GetSystemMetrics(SM_CXDOUBLECLK) &&
                        Math.Abs(hook.pt.y - _lastLBtnDownY) <= GetSystemMetrics(SM_CYDOUBLECLK))
                    {
                        _lastLBtnDownTick = 0;
                        Dispatcher.BeginInvoke(() =>
                        {
                            Debug.WriteLine("[MW] GlobalMouseHook: DoubleClick → toggle fullscreen");
                            SetFullScreen(!_isFullScreen);
                        });
                    }
                    else
                    {
                        _lastLBtnDownTick = now;
                        _lastLBtnDownX    = hook.pt.x;
                        _lastLBtnDownY    = hook.pt.y;
                    }
                }
                else if (msg == WM_RBUTTONDOWN && !_isFullScreen)
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        Debug.WriteLine("[MW] GlobalMouseHook: RightClick → reset window size");
                        SetClientWidth(DefaultWindowWidth);
                    });
                }
            }
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    // ───────────────────────── 映像制御 ─────────────────────────

    // ───────────────────────── STANDBY PIC（v2.9.3〜） ─────────────────────────
    // OFF のあいだはスタンバイ画像（スライドショーを含む）を出さず黒にする。パッドの映像・静止画は関係なく出る

    /// <summary>スタンバイ画像を出すか（STANDBY PIC ボタン）</summary>
    public bool StandbyEnabled { get; private set; } = true;

    private DispatcherTimer? _standbyFadeOutTimer;
    private long   _standbyFadeOutStartTick;
    private double _standbyFadeOutFrom;

    /// <summary>窓を作った直後に、MovieController が覚えている ON/OFF を反映する（フェードなし）</summary>
    public void InitStandbyEnabled(bool on) => StandbyEnabled = on;

    /// <summary>
    /// STANDBY PIC の ON/OFF。スタンバイ表示中ならその場で反映し、全体設定のスタンバイ画像の
    /// フェードイン／フェードアウトの設定に従う（fade を指定したら設定にかかわらずフェード／カット、v3.0.1〜）。
    /// 映像・静止画を出しているときは、スタンバイに戻るときから反映（そのときは全体設定に従う）
    /// </summary>
    public void SetStandbyEnabled(bool on, bool? fade = null)
    {
        if (StandbyEnabled == on) return;
        StandbyEnabled = on;
        bool showingStandby = !_videoVisible && !_imageShown && !IsBuffering && _fadeTimer == null && _contentFadeInTimer == null;
        Logger.Log($"[MW] SetStandbyEnabled: {on} showingStandby={showingStandby}");
        if (!showingStandby) return;

        // 途中のフェードは今の見え方から続ける
        double cur = _fgStandbyImage?.Opacity ?? StandbyImage.Opacity;
        StopStandbyFadeOut();
        if (_standbyFadeInTimer != null)
        {
            _standbyFadeInTimer.Stop();
            _standbyFadeInTimer.Tick -= StandbyFadeIn_Tick;
            _standbyFadeInTimer = null;
        }
        ShowFgStandby(1.0);

        if (on)
        {
            LoadStandbyImage(_settings.MovieStandbyImagePath);
            SetStandbyImageOpacity(0.0);
            StartStandbyFadeIn(fade);
        }
        else if ((fade ?? _settings.StandbyFadeOut) && _settings.LongFadeDuration > 0.02f && cur > 0.01)
        {
            _standbyFadeOutFrom      = cur;
            _standbyFadeOutStartTick = Environment.TickCount64;
            _standbyFadeOutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _standbyFadeOutTimer.Tick += StandbyFadeOut_Tick;
            _standbyFadeOutTimer.Start();
        }
        else
        {
            ClearStandbyContent();
        }
    }

    private void StandbyFadeOut_Tick(object? sender, EventArgs e)
    {
        double p = (Environment.TickCount64 - _standbyFadeOutStartTick) / 1000.0 / Math.Max(_settings.LongFadeDuration, 0.01f);
        SetStandbyImageOpacity(_standbyFadeOutFrom * (1.0 - Math.Min(p, 1.0)));
        if (p < 1.0) return;
        StopStandbyFadeOut();
        ClearStandbyContent();
    }

    private void StopStandbyFadeOut()
    {
        if (_standbyFadeOutTimer == null) return;
        _standbyFadeOutTimer.Stop();
        _standbyFadeOutTimer.Tick -= StandbyFadeOut_Tick;
        _standbyFadeOutTimer = null;
    }

    /// <summary>スタンバイ画像・スライドショーを外して黒にする（不透明度は次に出すものに備えて 1 に戻す）</summary>
    private void ClearStandbyContent()
    {
        StandbyImage.Source = null;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = null;
        HideSlideShow();
        HideStandbyVideo();
        SetStandbyImageOpacity(1.0);
    }

    public void LoadStandbyImage(string? path)
    {
        if (!StandbyEnabled) path = null; // STANDBY PIC が OFF なら黒（v2.9.3〜）
        // フォルダならスライドショー（v2.9.2〜）
        if (IsSlideShowFolder(path))
        {
            StopStandbyVideo();
            ShowSlideShow(path!);
            return;
        }
        HideSlideShow();
        // 動画ならスタンバイ動画（音なし・ループ、v3.2.12〜）
        if (!string.IsNullOrEmpty(path) && VideoExts.Contains(System.IO.Path.GetExtension(path)))
        {
            ShowStandbyVideo(path);
            return;
        }
        if (path == null) HideStandbyVideo(); // STANDBY PIC OFF: 次に ON にしたら続きから
        else StopStandbyVideo();
        // 写真の向き（EXIF）に従う（v3.0.2〜）。そのうえで全体設定の回転をかける（v3.2.11〜）
        var bmp = OrientedImage.Load(path, PadSettings.NormalizeRotation(_settings.StandbyRotationDeg));
        StandbyImage.Source = bmp;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = bmp;
    }

    // 動画再生開始前の準備：スタンバイ画像は表示せず黒のみ（フラッシュ防止）
    private void PrepareForPlay()
    {
        _playSession++;       // セッション更新（VLC thread の EndReached が古いセッションを持つか判定に使う）
        _waitingFirstFrame   = false;  // 旧セッションの初回フレーム待ちをキャンセル
        _firstFrameFallbackTimer?.Stop();
        _firstFrameFallbackTimer = null;
        _loopEndHandled      = false;
        _endFadeStarted      = false;
        _stillFrame          = false;
        _stillSnapshot       = false;
        StopContentFadeIn();
        _lastPosition        = 0f;
        _videoEndSec         = -1;
        IsBuffering          = true;
        _videoVisible        = false;
        RemoveLetterboxBlackOverlay();
        // VideoView は常に Visible（Collapsed にすると D3D11 スワップチェーンが再作成され白フラッシュが発生）
        // Stop() は呼ばない。直後の _mediaPlayer.Play(newMedia) が内部で旧メディアを停止する。
        // Task.Run(Stop) + Play() の並列実行による VLC 内部デッドロックを回避。
        _imageShown          = false;
        StandbyImage.Source = null;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = null;
        HideSlideShow();
        HideStandbyVideo();
        ShowFgStandby(1.0); // 黒画面で即時覆う（スタンバイ画像なし）
        Logger.Log($"[MW] PrepareForPlay: session={_playSession}");
    }

    /// <param name="fadeInSec">フェードイン時間（0 = なし）。ループ再開・DISPLAY 復帰では 0 を渡す</param>
    // 出している静止画（パッドの回転ボタンで、その場で向きを変えるため。v3.0.2〜）
    private string? _shownImagePath;

    /// <summary>出している静止画パッドの回転を変える（その場で表示し直す）。動画は次の再生から</summary>
    public void SetImageRotation(string path, int rotationDeg)
    {
        if (!_imageShown || !string.Equals(_shownImagePath, path, StringComparison.OrdinalIgnoreCase)) return;
        var bmp = OrientedImage.Load(path, rotationDeg);
        StandbyImage.Source = bmp;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = bmp;
    }

    // 回転を変えるために出し直した映像が、一時停止中だった（出し直したら止める）
    private bool _pauseAfterShow;

    /// <summary>
    /// 再生中の動画の回転を変える（v3.0.2〜）。VLC は再生中に回せないので、今の再生位置から新しい回転で映像だけを出し直す
    /// （一瞬黒くなる。音声は止めない。一時停止中なら出し直したあとも一時停止）
    /// </summary>
    public void SetVideoRotation(string path, int rotationDeg)
    {
        // 撮っておいた画像で出している静止画: 新しい回転で出し直す（撮ってあればその画像、なければ VLC）
        if (_stillSnapshot && _currentFilePath != null && string.Equals(_currentFilePath, path, StringComparison.OrdinalIgnoreCase))
        {
            Logger.Log($"[MW] SetVideoRotation (snapshot): {rotationDeg}");
            PlayVideo(_currentFilePath, _stillFrameSec, _videoEndSec, AfterPlaybackBehavior.FreezeLastFrame, 0, rotationDeg);
            return;
        }
        // 今出している動画のパッドのときだけ（どのパッドかはファイルで見る）
        if (!_videoVisible || _imageShown || _currentFilePath == null
            || !string.Equals(_currentFilePath, path, StringComparison.OrdinalIgnoreCase))
        {
            Logger.Log($"[MW] SetVideoRotation: skip (videoVisible={_videoVisible} imageShown={_imageShown} file={_currentFilePath != null})");
            return;
        }
        bool   paused = _mediaPlayer.State == VLCState.Paused;
        double sec    = Math.Max(0, _mediaPlayer.Time / 1000.0);
        Logger.Log($"[MW] SetVideoRotation: {rotationDeg} at {sec:F2}s paused={paused}");
        PlayVideo(_currentFilePath, sec, _videoEndSec, _afterPlayback, 0, rotationDeg);
        _pauseAfterShow = paused;
    }

    public void PlayVideo(string filePath, double startSec, double endSec = -1,
        AfterPlaybackBehavior afterPlayback = AfterPlaybackBehavior.Stop, double fadeInSec = 0, int rotationDeg = 0)
    {
        _pauseAfterShow = false;
        StopFadeTimer();
        StopStandbyFadeIn();
        PrepareForPlay(); // ShowStandby の代わりに黒画面で待機（スタンバイ画像フラッシュ防止）
        _pendingFadeInSec = fadeInSec;

        string ext      = System.IO.Path.GetExtension(filePath);
        bool   isFolder = IsSlideShowFolder(filePath); // フォルダのパッド＝スライドショー（v2.9.2〜）
        bool   isVideo  = !isFolder && VideoExts.Contains(ext);
        bool   isImage  = isFolder || ImageExts.Contains(ext);
        Logger.Log($"[MW] PlayVideo ext={ext} video={isVideo} image={isImage} folder={isFolder} start={startSec:F2} end={endSec:F2}");

        if (isImage)
        {
            if (isFolder)
            {
                ShowSlideShow(filePath, loop: afterPlayback == AfterPlaybackBehavior.Loop); // ループ以外は 1 周で終わる（v2.9.5〜）
            }
            else
            {
                // 写真の向き（EXIF）に従い、パッドの回転を足す。HEIC も可（Windows の拡張機能が必要、v3.0.2〜）
                var bmp = OrientedImage.Load(filePath, rotationDeg);
                StandbyImage.Source = bmp;
                if (_fgStandbyImage != null) _fgStandbyImage.Source = bmp;
                _shownImagePath = filePath;
            }
            ShowFgStandby(1.0);
            _afterPlayback = afterPlayback;
            _videoVisible  = true;
            _imageShown    = true;
            IsBuffering    = false; // 静止画・スライドショーは読み込み待ちなし（残ると MOV のパッドが押せなくなっていた。v3.4.1〜）
            if (fadeInSec > 0.01) StartContentFadeIn(fadeInSec, isImage: true);
            else SetStandbyImageOpacity(1.0);
            Debug.WriteLine("[MW]   static image displayed");
            return;
        }

        if (!isVideo)
        {
            // 映像/静止画でないファイル（音声のみ等）→ スタンバイ画面を維持
            LoadStandbyImage(_settings.MovieStandbyImagePath);
            ShowFgStandby(1.0);
            SetStandbyImageOpacity(1.0);
            IsBuffering = false;
            Debug.WriteLine("[MW]   skipped: not video/image ext → show standby");
            return;
        }

        _videoEndSec      = endSec;
        _afterPlayback    = afterPlayback;
        _currentFilePath  = filePath;
        _stillFrame       = afterPlayback == AfterPlaybackBehavior.FreezeLastFrame
                            && endSec > 0 && Math.Abs(endSec - startSec) < 0.05;
        _stillFrameSec    = startSec;

        // パッドの映像の回転（v3.0.2〜）。回転に合った VLC の再生役で出す（動画のデータも同じ VLC で作る）
        int rot = PadSettings.NormalizeRotation(rotationDeg);

        // 動画を静止画にしたパッドは、裏で撮っておいた画像があればそれを出す（VLC で開くより速い、v3.2.14〜）
        if (_stillFrame && StillFrameCache.TryGet(filePath, startSec, rot) is { } snap)
        {
            ShowStillSnapshot(snap, rot, fadeInSec, startSec);
            return;
        }
        UsePlayerForRotation(rot);
        if (rot != 0) Logger.Log($"[MW]   VLC rotation={rot}");
        using var media = new Media(_libVLCFor(rot), new Uri(filePath));
        // :start-time で VLC を指定位置から直接再生（PositionChanged で初回フレームを検知）
        if (startSec > 0)
        {
            media.AddOption($":start-time={startSec:F3}");
            Logger.Log($"[MW]   VLC :start-time={startSec:F3}");
        }
        if (endSec > 0 && !_stillFrame)
        {
            media.AddOption($":stop-time={endSec:F3}");
            Logger.Log($"[MW]   VLC :stop-time={endSec:F3}");
        }
        _mediaPlayer.Play(media);
        Debug.WriteLine("[MW]   MediaPlayer.Play() called");
    }

    public void StopVideo()
    {
        Debug.WriteLine("[MW] StopVideo");
        StopFadeTimer();
        StopStandbyFadeIn();
        ShowStandby(immediate: false); // レイヤーは即時不透明（白地フラッシュ防止）、画像はフェードイン
    }

    // フェードアウト：_fgStandbyLayer を Opacity 0→1 でフェードインして映像を覆う。
    // 旧実装（別 Topmost Window）は VLC ForegroundWindow より前に出て他 Window を隠す問題があったため廃止。
    public void FadeVideo(double durationSec)
    {
        if (!_videoVisible)
        {
            Debug.WriteLine("[MW] FadeVideo: skip (_videoVisible=false)");
            return;
        }
        Logger.Log($"[MW] FadeVideo: {durationSec:F2}s session={_playSession}");

        // フェードイン中・フェードアウト中なら現在の見え方から続けてフェードアウトする（映像が一瞬戻らないように）
        bool fadingNow = _fadeTimer != null || _contentFadeInTimer != null;
        double curLayer = _fgStandbyLayer?.Opacity ?? StandbyLayer.Opacity;
        double curImage = _fgStandbyImage?.Opacity ?? StandbyImage.Opacity;
        StopContentFadeIn();
        StopFadeTimer();
        StopStandbyFadeIn();

        _fadeDurationSec = Math.Max(durationSec, 0.01);
        _fadeStartTick   = Environment.TickCount64;

        _fadingImage = _imageShown;
        if (_fadingImage)
        {
            // 静止画: 画像自体が _fgStandbyLayer 上にあるため、レイヤー（黒）は不透明のまま画像を 1→0 で消す
            // （旧処理は画像を即消去してから黒を重ねていたため、背後の映像面が一瞬見えていた）
            _fadeStartOpacity = fadingNow ? curImage : 1.0;
            ShowFgStandby(1.0);
            SetStandbyImageOpacity(_fadeStartOpacity);
        }
        else
        {
            // _fgStandbyLayer を黒のみ（画像なし）で Opacity=0 から表示してフェードイン
            _fadeStartOpacity = fadingNow ? curLayer : 0.0;
            if (_fgStandbyImage != null) _fgStandbyImage.Source = null;
            ShowFgStandby(_fadeStartOpacity);
        }

        _fadeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _fadeTimer.Tick += FadeTimer_Tick;
        _fadeTimer.Start();
    }

    private void FadeTimer_Tick(object? sender, EventArgs e)
    {
        double elapsed  = (Environment.TickCount64 - _fadeStartTick) / 1000.0;
        double progress = elapsed / _fadeDurationSec;
        double p = Math.Clamp(progress, 0.0, 1.0);
        if (_fadingImage)
            SetStandbyImageOpacity(_fadeStartOpacity * (1.0 - p));
        else
            SetFgStandbyOpacity(_fadeStartOpacity + (1.0 - _fadeStartOpacity) * p);

        if (progress < 1.0) return;

        // フェードアウト完了
        _fadeTimer!.Stop();
        _fadeTimer.Tick -= FadeTimer_Tick;
        _fadeTimer = null;

        _videoVisible = false;
        _imageShown   = false;
        _fadingImage  = false;
        _stillSnapshot = false;

        // スタンバイ画像をセット（_fgStandbyLayer は黒で不透明。画像はフェードイン ON なら黒からフェードイン）
        LoadStandbyImage(_settings.MovieStandbyImagePath);
        ShowFgStandby(1.0);
        SetStandbyImageOpacity(0.0);
        StartStandbyFadeIn();

        // VLC停止（非同期）
        var mpStop = _mediaPlayer;
        Task.Run(() => { try { mpStop.Stop(); } catch (Exception ex) { Debug.WriteLine($"[MW] Stop error: {ex.Message}"); } });

        Logger.Log("[MW] FadeOut complete");
    }

    /// <summary>映像フェードアウト中なら、残りを飛ばして即座にフェード完了状態（スタンバイ表示）にする。</summary>
    public void CompleteFade()
    {
        if (_fadeTimer == null) return;
        Logger.Log("[MW] CompleteFade: finishing fade immediately");
        _fadeStartTick = Environment.TickCount64 - (long)(_fadeDurationSec * 1000) - 1;
        FadeTimer_Tick(null, EventArgs.Empty);
    }

    private void StopFadeTimer()
    {
        if (_fadeTimer == null) return;
        _fadeTimer.Stop();
        _fadeTimer.Tick -= FadeTimer_Tick;
        _fadeTimer = null;
        _fadingImage = false;
        SetFgStandbyOpacity(1.0);
        Debug.WriteLine("[MW] StopFadeTimer: interrupted");
    }

    /// <summary>スタンバイ画像をフェードインする。fade が null なら全体設定の「フェードイン」に従う</summary>
    private void StartStandbyFadeIn(bool? fade = null)
    {
        float duration = _settings.FadeInDuration;
        if (!(fade ?? _settings.StandbyFadeIn) || duration <= 0.02f)
        {
            SetStandbyImageOpacity(1.0);
            return;
        }
        _standbyFadeInStartTick = Environment.TickCount64;
        _standbyFadeInTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _standbyFadeInTimer.Tick += StandbyFadeIn_Tick;
        _standbyFadeInTimer.Start();
    }

    private void StandbyFadeIn_Tick(object? sender, EventArgs e)
    {
        double duration = Math.Max(_settings.FadeInDuration, 0.01f);
        double progress = (Environment.TickCount64 - _standbyFadeInStartTick) / 1000.0 / duration;
        SetStandbyImageOpacity(Math.Min(progress, 1.0));
        if (progress >= 1.0)
        {
            SetStandbyImageOpacity(1.0);
            StopStandbyFadeIn();
            Debug.WriteLine("[MW] StandbyFadeIn: complete");
        }
    }

    private void StopStandbyFadeIn()
    {
        StopStandbyFadeOut(); // STANDBY PIC OFF のフェードアウト中に別の表示が始まったら打ち切る
        if (_standbyFadeInTimer == null) return;
        _standbyFadeInTimer.Stop();
        _standbyFadeInTimer.Tick -= StandbyFadeIn_Tick;
        _standbyFadeInTimer = null;
        SetStandbyImageOpacity(1.0); // フェードイン中断時は即時全表示
    }

    // ─── パッドのフェードイン（映像・静止画） ─────────────────────────────
    private void StartContentFadeIn(double sec, bool isImage)
    {
        StopContentFadeIn();
        _contentFadeInSec       = Math.Max(sec, 0.01);
        _contentFadeInIsImage   = isImage;
        _contentFadeInStartTick = Environment.TickCount64;
        if (isImage) SetStandbyImageOpacity(0.0);
        else         ShowFgStandby(1.0); // 黒（画像なし）から映像が見えてくる
        _contentFadeInTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _contentFadeInTimer.Tick += ContentFadeIn_Tick;
        _contentFadeInTimer.Start();
        Logger.Log($"[MW] ContentFadeIn start: {sec:F2}s image={isImage}");
    }

    private void ContentFadeIn_Tick(object? sender, EventArgs e)
    {
        double p = Math.Clamp((Environment.TickCount64 - _contentFadeInStartTick) / 1000.0 / _contentFadeInSec, 0.0, 1.0);
        if (_contentFadeInIsImage) SetStandbyImageOpacity(p);
        else                       SetFgStandbyOpacity(1.0 - p);
        if (p >= 1.0) FinishContentFadeIn();
    }

    /// <summary>フェードインを打ち切って表示し終わった状態にする。</summary>
    private void FinishContentFadeIn()
    {
        if (_contentFadeInTimer == null) return;
        bool isImage = _contentFadeInIsImage;
        StopContentFadeIn();
        if (isImage) SetStandbyImageOpacity(1.0);
        else         HideFgStandby();
    }

    /// <summary>フェードインのタイマーだけ止める（不透明度はそのまま。呼び出し側で次の表示を決める）。</summary>
    private void StopContentFadeIn()
    {
        if (_contentFadeInTimer == null) return;
        _contentFadeInTimer.Stop();
        _contentFadeInTimer.Tick -= ContentFadeIn_Tick;
        _contentFadeInTimer = null;
    }

    private void SetStandbyImageOpacity(double opacity)
    {
        if (_fgStandbyImage != null) _fgStandbyImage.Opacity = opacity;
        else StandbyImage.Opacity = opacity;
        if (_slide != null) _slide.Opacity = opacity; // スライドショーも静止画と同じくフェードする
        if (_standbyVideo != null) _standbyVideo.Opacity = opacity; // スタンバイ動画も（v3.2.12〜）
    }

    // 映像を停止してスタンバイ画像を表示する（MovieController からも呼び出し可）
    // immediate=true: 画像も即時表示（DISP ON 直後など）
    // immediate=false: レイヤーは即時不透明（VLC白地フラッシュ防止）、画像はフェードイン
    public void ShowStandby(bool immediate = false)
    {
        Logger.Log($"[MW] ShowStandby (videoVisible={_videoVisible} immediate={immediate})");
        _waitingFirstFrame = false;
        _firstFrameFallbackTimer?.Stop();
        _firstFrameFallbackTimer = null;
        _bgFixTimer?.Stop();
        _bgFixTimer = null;
        IsBuffering = false;
        StopFadeTimer();
        StopStandbyFadeIn();
        StopContentFadeIn();
        _playSession++;
        _videoVisible = false;
        _imageShown   = false;
        _stillSnapshot = false;
        // VideoView は常に Visible（スワップチェーン維持）
        var mpStop = _mediaPlayer;
        Task.Run(() => { try { mpStop.Stop(); } catch { } });

        LoadStandbyImage(_settings.MovieStandbyImagePath);
        ShowFgStandby(1.0); // レイヤーは常に即時不透明（VLC白地フラッシュ防止）
        if (immediate)
        {
            SetStandbyImageOpacity(1.0); // 画像も即時全表示
        }
        else
        {
            SetStandbyImageOpacity(0.0); // 画像は 0 からフェードイン（レイヤーは不透明で白地防止）
            StartStandbyFadeIn();
        }
    }

    /// <summary>動画を静止画にしたパッドを、撮っておいた画像で出す（静止画パッドと同じく _fgStandbyImage に載せる、v3.2.14〜）</summary>
    private void ShowStillSnapshot(BitmapSource snap, int rot, double fadeInSec, double startSec)
    {
        // 前に出していた動画は止める（黒いレイヤーの下で回り続けないように）
        var mpStop = _mediaPlayer;
        Task.Run(() => { try { mpStop.Stop(); } catch { } });
        StandbyImage.Source = snap;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = snap;
        ShowFgStandby(1.0);
        _stillSnapshot   = true;
        _stillRotation   = rot;
        _videoVisible    = true;
        _imageShown      = true; // フェードアウトは静止画と同じく画像を消す
        _pendingFadeInSec = 0;
        IsBuffering      = false;
        if (fadeInSec > 0.01) StartContentFadeIn(fadeInSec, isImage: true);
        else SetStandbyImageOpacity(1.0);
        Logger.Log($"[MW] Still frame from snapshot: {System.IO.Path.GetFileName(_currentFilePath)} at {startSec:F2}s rot={rot}");
        // 映像が出たことを知らせる（MainWindow が保留している音声＝PIC は無音、を始める。VLC のときと同じ）
        long ms = (long)(startSec * 1000);
        int session = _playSession;
        Dispatcher.BeginInvoke(() => { if (session == _playSession && _stillSnapshot) VideoShown?.Invoke(ms); });
    }

    public void PauseVideo()
    {
        if (_videoVisible) _mediaPlayer.SetPause(true);
    }

    public void ResumeVideo()
    {
        if (_videoVisible) _mediaPlayer.SetPause(false);
    }

    public void SeekVideo(float fraction)
    {
        _mediaPlayer.Position = Math.Clamp(fraction, 0f, 1f);
    }

    /// <summary>静止画の動画で止めているフレームを変える（波形の欄で止める位置を変えたとき、v3.0.12〜）</summary>
    public void SeekStillFrame(double sec)
    {
        if (!_stillFrame) return;
        _stillFrameSec = sec;
        if (_stillSnapshot && _currentFilePath != null)
        {
            // 撮っておいた画像で出している: その位置の画像があれば差し替え、なければ VLC で出し直す
            if (StillFrameCache.TryGet(_currentFilePath, sec, _stillRotation) is { } snap)
            {
                StandbyImage.Source = snap;
                if (_fgStandbyImage != null) _fgStandbyImage.Source = snap;
            }
            else
            {
                PlayVideo(_currentFilePath, sec, sec < 0.005 ? PadSettings.StillFrameAtZeroEndSec : sec,
                          AfterPlaybackBehavior.FreezeLastFrame, 0, _stillRotation);
            }
            return;
        }
        _mediaPlayer.Time = (long)(sec * 1000);
    }

    public void UpdateAfterPlayback(AfterPlaybackBehavior afterPlayback)
    {
        _afterPlayback = afterPlayback;
    }

    private void OnMediaPlaying()
    {
        Logger.Log($"[MW] OnMediaPlaying: videoVisible={_videoVisible} session={_playSession}");

        // Pause→Resume からの Playing イベント（映像表示済み）→ 不要
        if (_videoVisible)
        {
            Logger.Log("[MW] OnMediaPlaying: already visible → skip");
            return;
        }

        // Playing 発火直後に ForegroundWindow を黒に確保し、映像表示まで 50ms ごとに維持する
        EnsureVideoViewBlackBackground();
        _bgFixTimer?.Stop();
        _bgFixTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _bgFixTimer.Tick += (_, _) =>
        {
            EnsureVideoViewBlackBackground();
            if (_videoVisible) { _bgFixTimer!.Stop(); _bgFixTimer = null; }
        };
        _bgFixTimer.Start();

        int capturedSession = _playSession;
        _firstFrameSession = capturedSession;
        _waitingFirstFrame = true;

        // フォールバックタイマー：PositionChanged が 1000ms 来なければ強制表示
        _firstFrameFallbackTimer?.Stop();
        _firstFrameFallbackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _firstFrameFallbackTimer.Tick += (_, _) =>
        {
            _firstFrameFallbackTimer!.Stop();
            _firstFrameFallbackTimer = null;
            if (!_waitingFirstFrame) return;
            _waitingFirstFrame = false;
            Logger.Log("[MW] FirstFrame fallback: forced show");
            ShowVideoView(capturedSession);
        };
        _firstFrameFallbackTimer.Start();
        Logger.Log("[MW] OnMediaPlaying: waiting for first PositionChanged");
    }

    // VLC が最初のフレームをデコードしたとき（または fallback）に映像を表示する
    private void ShowVideoView(int session)
    {
        _bgFixTimer?.Stop();
        _bgFixTimer = null;
        IsBuffering = false;
        if (_playSession != session)
        {
            Logger.Log($"[MW] ShowVideoView: stale session ({session}!={_playSession}), skip");
            return;
        }
        if (_mediaPlayer.VideoTrack < 0)
        {
            LoadStandbyImage(_settings.MovieStandbyImagePath);
            ShowFgStandby(1.0);
            SetStandbyImageOpacity(1.0);
            Logger.Log("[MW] ShowVideoView: no video track → standby");
            return;
        }
        // スタンバイレイヤーを隠す前に黒帯をセット → 映像の最初の描画で周囲が黒になる
        ApplyLetterboxBlackOverlay(((Grid)Content).ActualWidth, ((Grid)Content).ActualHeight);
        if (_pendingFadeInSec > 0.01)
            StartContentFadeIn(_pendingFadeInSec, isImage: false); // 黒レイヤーを 1→0 にして映像をフェードイン
        else
            HideFgStandby(); // VideoView は常に Visible のまま → _fgStandbyLayer を外すだけで映像が見える
        _pendingFadeInSec = 0;
        _videoVisible = true;
        if (_stillFrame)
        {
            // 開始位置＝終了位置: そのフレームで一時停止して静止画にする（開始位置へ戻して表示フレームを合わせる）
            _mediaPlayer.SetPause(true);
            _mediaPlayer.Time = (long)(_stillFrameSec * 1000);
            Logger.Log($"[MW] Still frame: paused at {_stillFrameSec:F2}s");
        }
        else if (_pauseAfterShow)
        {
            _pauseAfterShow = false;
            _mediaPlayer.SetPause(true);
            Logger.Log("[MW] ShowVideoView: paused again after rotation change");
        }
        Logger.Log("[MW] ShowVideoView: _fgStandbyLayer=Collapsed → video visible");
        long vlcMs = _mediaPlayer.Time;
        if (vlcMs >= 0) VideoShown?.Invoke(vlcMs);
    }

    private void OnMediaEnded(int sessionAtFire = -1)
    {
        if (sessionAtFire >= 0 && sessionAtFire != _playSession)
        {
            Logger.Log($"[MW] EndReached STALE: session {sessionAtFire} != {_playSession} → skip");
            return;
        }
        Logger.Log($"[MW] OnMediaEnded: AfterPlayback={_afterPlayback} handled={_loopEndHandled} fadeTimer={_fadeTimer != null}");
        switch (_afterPlayback)
        {
            case AfterPlaybackBehavior.FreezeLastFrame:
                _mediaPlayer.Pause(); // 最終フレームで映像を静止
                VideoFreezeAtEnd?.Invoke(); // 音声カットアウト通知
                break;
            case AfterPlaybackBehavior.Loop:
                // FireLoopEnd が先に処理済みの場合はスキップ。フェードアウト中も無視。
                if (_currentFilePath != null && _fadeTimer == null && !_loopEndHandled)
                {
                    _loopEndHandled = true;
                    StopFadeTimer();
                    StopStandbyFadeIn();
                    StopContentFadeIn();
                    _videoVisible = false;
                    // VideoView は常に Visible（スワップチェーン維持）
                    StandbyImage.Source = null;
                    if (_fgStandbyImage != null) _fgStandbyImage.Source = null;
                    ShowFgStandby(1.0);
                    // Stop() は呼ばない（PrepareForPlay の Play(newMedia) に任せる）。
                    // Task.Run(Stop)+Play() 並列実行による VLC レンダラー破損防止。
                    Logger.Log("[MW] Loop end via EndReached → LoopEndReached");
                    LoopEndReached?.Invoke();
                }
                else
                {
                    Logger.Log($"[MW] EndReached SKIPPED (handled={_loopEndHandled} fade={_fadeTimer != null})");
                }
                break;
            default:
                if (_fadeTimer != null) VideoEndedWhileFading?.Invoke(); // フェード中終端: 音声カットアウト通知
                ShowStandby();
                break;
        }
    }

    // PositionChanged から LoopEndReached を直接発火するハンドラ（UI スレッドで実行）。
    // OnMediaEnded を経由しないため _loopEndHandled チェックに引っかからない。
    private void FireLoopEnd()
    {
        if (_currentFilePath == null || _fadeTimer != null) return;
        StopFadeTimer();
        StopStandbyFadeIn();
        StopContentFadeIn();
        _videoVisible = false;
        // VideoView は常に Visible（スワップチェーン維持）→ _fgStandbyLayer で黒画面を被せる
        StandbyImage.Source = null;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = null;
        ShowFgStandby(1.0);
        Logger.Log("[MW] FireLoopEnd → black screen (fgStandby), LoopEndReached");
        LoopEndReached?.Invoke();
        // VLC 停止は PrepareForPlay（次の PlayVideo 内）で行う（レース防止）
    }

    // VLC が EndReached を発火しない場合の代替検出（PositionChanged から呼ばれる、VLC スレッド）。
    // 初回フレームデコード検知も兼ねる。
    private void CheckLoopFromPosition(float pos)
    {
        float prev = _lastPosition;
        _lastPosition = pos;

        // 初回フレームデコード検知：VLC が pos > 0.01 に達した＝最初の映像フレーム準備完了
        if (_waitingFirstFrame && pos > 0.01f)
        {
            _waitingFirstFrame = false;
            int sess = _firstFrameSession;
            Dispatcher.BeginInvoke(() =>
            {
                _firstFrameFallbackTimer?.Stop();
                _firstFrameFallbackTimer = null;
                ShowVideoView(sess);
            });
        }

        // 最後まで再生した後「フェードアウト」: 終了位置（未指定なら末尾）からフェードアウト時間だけ手前で映像フェードアウト開始
        if (_afterPlayback == AfterPlaybackBehavior.FadeOut)
        {
            if (!_videoVisible || _fadeTimer != null || _endFadeStarted) return;
            double fadeSec = Math.Max(_settings.LongFadeDuration, 0.01);
            long   lenMs   = _mediaPlayer.Length;
            double endAt   = _videoEndSec > 0 ? _videoEndSec : (lenMs > 0 ? lenMs / 1000.0 : double.MaxValue);
            double startAt = endAt - fadeSec;
            long   timeMs  = _mediaPlayer.Time;
            if (timeMs > 0 && timeMs / 1000.0 >= startAt)
            {
                _endFadeStarted = true;
                // 再生中に ＞ を ON にして、すでにフェード開始位置を過ぎていた場合は残り時間でフェードする（v2.1.5〜）
                fadeSec = Math.Clamp(endAt - timeMs / 1000.0, 0.01, fadeSec);
                int sess = _playSession;
                Logger.Log($"[MW] End fade: {timeMs / 1000.0:F2}s >= {startAt:F2}s → FadeVideo({fadeSec:F2})");
                Dispatcher.BeginInvoke(() => { if (sess == _playSession) FadeVideo(fadeSec); });
            }
            return;
        }

        if (_afterPlayback != AfterPlaybackBehavior.Loop) return;
        if (!_videoVisible || _fadeTimer != null || _loopEndHandled) return;

        // パターン1: 位置が後半→前半にジャンプ（VLC 内部自動ループ）
        if (prev > 0.80f && pos < 0.15f)
        {
            _loopEndHandled = true;
            Logger.Log($"[MW] Position jump: {prev:F3}→{pos:F3} → FireLoopEnd");
            // Stop() は呼ばない。Task.Run(Stop)+Play() の並列実行が VLC レンダラーを壊す原因のため。
            Dispatcher.BeginInvoke(FireLoopEnd);
            return;
        }

        // パターン2: endSec の 300ms 前に先手で VideoView を隠す
        if (_videoEndSec > 0)
        {
            long   timeMs  = _mediaPlayer.Time;
            double timeSec = timeMs / 1000.0;
            if (timeMs > 0 && timeSec >= _videoEndSec - 0.30)
            {
                _loopEndHandled = true;
                Logger.Log($"[MW] Time-based: {timeSec:F2}s >= endSec-0.30={_videoEndSec - 0.30:F2}s → FireLoopEnd");
                Dispatcher.BeginInvoke(FireLoopEnd);
            }
        }
    }

    // ─── レターボックス黒帯オーバーレイ ───────────────────────────────────
    // VLC D3D11 レンダラーはレターボックス領域を描画しない。
    // VideoHwndHost は Win32 'static' クラス HWND でその背景色が白 (COLOR_WINDOW)。
    // ForegroundWindow（VLC HWND の前面に位置する透明 WPF Window）の _grid に
    // 黒い Rectangle を追加してレターボックス部分だけを覆う。
    // 映像領域には WPF 要素を置かず透明のまま → VLC 映像が透けて見える。

    // ForegroundWindow と _grid への参照をキャッシュする（OnApplyTemplate() 後に生成される）
    private void CacheFgWin()
    {
        try
        {
            var prop = VideoView.GetType().GetProperty("ForegroundWindow", _reflFlags);
            _fgWin  = prop?.GetValue(VideoView) as Window;
            if (_fgWin == null) return;
            // FG ウィンドウ自体を黒にする。_fgStandbyLayer 追加前の 1 フレーム白フラッシュを防ぐ
            // （動画再生開始時は EnsureVideoViewBlackBackground/HideFgStandby で Transparent に戻す）
            _fgWin.Background = System.Windows.Media.Brushes.Black;
            var f   = _fgWin.GetType().GetField("_grid", _reflFlags);
            _fgGrid = f?.GetValue(_fgWin) as Grid;
            if (_fgGrid == null) return;

            // ForegroundWindow 内にスタンバイレイヤーを作成（VideoView 常時 Visible 化の代替表示手段）
            _fgStandbyImage = new Image
            {
                Stretch             = System.Windows.Media.Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center,
                Source              = StandbyImage.Source,
                Opacity             = StandbyImage.Opacity,
            };
            _fgStandbyLayer = new Grid { Background = System.Windows.Media.Brushes.Black };
            Panel.SetZIndex(_fgStandbyLayer, 100); // letterbox 要素より必ず前面に配置
            _fgStandbyLayer.Children.Add(_fgStandbyImage);
            _fgGrid.Children.Add(_fgStandbyLayer);

            // Loaded 前の ShowStandby/PrepareForPlay 結果に合わせて初期状態を同期
            if (_videoVisible)
            {
                _fgStandbyLayer.Visibility = Visibility.Collapsed;
            }
            else
            {
                _fgStandbyLayer.Opacity    = StandbyLayer.Opacity;
                _fgStandbyLayer.Visibility = StandbyLayer.Visibility;
            }
            // WPF 側 StandbyLayer は _fgStandbyLayer が引き継ぐため非表示にする
            StandbyLayer.Visibility = Visibility.Collapsed;
            MoveSlideShowToFgLayer();
            MoveStandbyVideoToFgLayer();
        }
        catch (Exception ex) { Logger.Log($"[BG] CacheFgWin: {ex.Message}"); }
    }

    // レターボックス/ピラーボックス領域へ黒い Canvas を追加する
    // viewW/viewH を省略すると VideoView.ActualWidth/Height を使用（SizeChanged 用）
    // 省略しない場合は指定値を使用（ShowVideoView からの事前適用用）
    private void ApplyLetterboxBlackOverlay(double viewW = 0, double viewH = 0)
    {
        if (viewW <= 0) viewW = VideoView.ActualWidth;
        if (viewH <= 0) viewH = VideoView.ActualHeight;

        RemoveLetterboxBlackOverlay();
        if (_fgGrid == null || viewW <= 0 || viewH <= 0) return;

        uint vw = 0, vh = 0;
        if (!_mediaPlayer.Size(0, ref vw, ref vh) || vw == 0 || vh == 0) return;

        double videoAspect = (double)vw / vh;
        double viewAspect  = viewW / viewH;
        double diff        = videoAspect - viewAspect;

        if (Math.Abs(diff) < 0.005) return;

        var black = System.Windows.Media.Brushes.Black;
        // Canvas + Canvas.SetLeft/Top で絶対座標配置（HorizontalAlignment.Right 等はコンテナ幅依存で不安定）
        var canvas = new Canvas { IsHitTestVisible = false };

        if (diff > 0)
        {
            // VIDEO が VIEW より横長 → 幅に合わせてスケール → Letterbox（上下に黒帯）
            double bh = Math.Ceiling((viewH - viewW / videoAspect) / 2) + 1;
            if (bh > 1)
            {
                var top = new Rectangle { Fill = black, Width = viewW, Height = bh };
                Canvas.SetLeft(top, 0); Canvas.SetTop(top, 0);
                canvas.Children.Add(top);
                var bot = new Rectangle { Fill = black, Width = viewW, Height = bh };
                Canvas.SetLeft(bot, 0); Canvas.SetTop(bot, viewH - bh);
                canvas.Children.Add(bot);
            }
        }
        else
        {
            // VIDEO が VIEW より縦長 → 高さに合わせてスケール → Pillarbox（左右に黒帯）
            double bw = Math.Ceiling((viewW - viewH * videoAspect) / 2) + 1;
            if (bw > 1)
            {
                var lft = new Rectangle { Fill = black, Width = bw, Height = viewH };
                Canvas.SetLeft(lft, 0); Canvas.SetTop(lft, 0);
                canvas.Children.Add(lft);
                var rgt = new Rectangle { Fill = black, Width = bw, Height = viewH };
                Canvas.SetLeft(rgt, viewW - bw); Canvas.SetTop(rgt, 0); // 絶対X座標で右端を指定
                canvas.Children.Add(rgt);
            }
        }

        if (canvas.Children.Count > 0)
        {
            _fgGrid.Children.Add(canvas);
            _letterboxElements.Add(canvas);
        }
        Logger.Log($"[BG] Letterbox overlay: video={vw}x{vh} view={viewW:F0}x{viewH:F0} bars={canvas.Children.Count}");
    }

    private void RemoveLetterboxBlackOverlay()
    {
        if (_fgGrid == null || _letterboxElements.Count == 0) return;
        foreach (var el in _letterboxElements)
            _fgGrid.Children.Remove(el);
        _letterboxElements.Clear();
    }

    // ─── _fgStandbyLayer ヘルパー ─────────────────────────────────────────
    // _fgStandbyLayer が未生成の場合は WPF StandbyLayer にフォールバックする（Loaded 前の短期間のみ）

    private void ShowFgStandby(double opacity)
    {
        if (_fgStandbyLayer != null)
        {
            _fgStandbyLayer.Opacity    = opacity;
            _fgStandbyLayer.Visibility = Visibility.Visible;
        }
        else
        {
            StandbyLayer.Opacity    = opacity;
            StandbyLayer.Visibility = Visibility.Visible;
        }
    }

    private void HideFgStandby()
    {
        if (_fgStandbyLayer != null) _fgStandbyLayer.Visibility = Visibility.Collapsed;
        else StandbyLayer.Visibility = Visibility.Collapsed;
        // 動画表示時は FG ウィンドウを透明に戻す（Black のままだと VLC 映像が隠れる）
        if (_fgWin != null) _fgWin.Background = System.Windows.Media.Brushes.Transparent;
    }

    private void SetFgStandbyOpacity(double opacity)
    {
        if (_fgStandbyLayer != null) _fgStandbyLayer.Opacity = opacity;
        else StandbyLayer.Opacity = opacity;
    }

    // ForegroundWindow は透明であることを保証する（デフォルトで Transparent だが念のため）
    private void EnsureVideoViewBlackBackground()
    {
        if (_fgWin != null)
            _fgWin.Background = System.Windows.Media.Brushes.Transparent;
    }

    private void OnMediaError()
    {
        Debug.WriteLine("[MW] EncounteredError → standby");
        ShowStandby();
    }

    // ───────────────────────── フルスクリーン ─────────────────────────

    public void SetFullScreen(bool full)
    {
        if (full == _isFullScreen) return;
        if (_isFullScreenTransitioning) { Debug.WriteLine("[MW] SetFullScreen: transition in progress, skip"); return; }
        _isFullScreenTransitioning = true;
        Debug.WriteLine($"[MW] SetFullScreen: {_isFullScreen}→{full}");

        StopFadeTimer();
        StopStandbyFadeIn();
        FinishContentFadeIn();
        // 遷移中のフラッシュ防止: スタンバイレイヤーの状態を保存してカバー閉鎖後に復元する
        bool fgStandbyWasVisible = (_fgStandbyLayer?.Visibility ?? StandbyLayer.Visibility) == Visibility.Visible;
        double savedFgOpacity   = _fgStandbyLayer?.Opacity ?? StandbyLayer.Opacity;
        if (_fgStandbyLayer != null) _fgStandbyLayer.Visibility = Visibility.Collapsed;
        StandbyLayer.Visibility = Visibility.Collapsed;
        // VideoView は Hidden にして ForegroundWindow サイズを保持しつつ非表示にする
        VideoView.Visibility = Visibility.Hidden;

        Window cover;
        if (full)
        {
            _savedLeft   = Left;
            _savedTop    = Top;
            _savedWidth  = Width;
            _savedHeight = Height;

            cover = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = System.Windows.ResizeMode.NoResize,
                Background = System.Windows.Media.Brushes.Black,
                ShowInTaskbar = false, ShowActivated = false, Topmost = true,
                Left = _savedLeft, Top = _savedTop, Width = 1, Height = 1
            };
            cover.Show();
            cover.WindowState = WindowState.Maximized;

            _isFullScreen = true;
            WindowStyle   = WindowStyle.None;
            ResizeMode    = System.Windows.ResizeMode.NoResize;
            WindowState   = WindowState.Maximized;
        }
        else
        {
            cover = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = System.Windows.ResizeMode.NoResize,
                Background = System.Windows.Media.Brushes.Black,
                ShowInTaskbar = false, ShowActivated = false, Topmost = true,
                Left = Left, Top = Top, Width = 1, Height = 1
            };
            cover.Show();
            cover.WindowState = WindowState.Maximized;

            _isFullScreen = false;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode  = System.Windows.ResizeMode.CanResize;
            Left   = _savedLeft;
            Top    = _savedTop;
            Width  = _savedWidth;
            Height = _savedHeight;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
        {
            cover.Close();
            VideoView.Visibility = Visibility.Visible; // 常に Visible に戻す
            if (fgStandbyWasVisible)
            {
                if (_fgStandbyLayer != null)
                {
                    _fgStandbyLayer.Opacity    = savedFgOpacity;
                    _fgStandbyLayer.Visibility = Visibility.Visible;
                }
                else
                {
                    StandbyLayer.Opacity    = savedFgOpacity;
                    StandbyLayer.Visibility = Visibility.Visible;
                }
            }
            _isFullScreenTransitioning = false;
            Debug.WriteLine($"[MW] SetFullScreen: cover closed, VideoView=Visible fgStandby={fgStandbyWasVisible}");
        }));

        FullScreenChanged?.Invoke(_isFullScreen);
    }

    // ───────────────────────── ウィンドウイベント ─────────────────────────

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        _waitingFirstFrame = false;
        _firstFrameFallbackTimer?.Stop();
        _firstFrameFallbackTimer = null;
        _bgFixTimer?.Stop();
        _bgFixTimer = null;
        UninstallGlobalMouseHook();
        StopFadeTimer();
        StopStandbyFadeIn();
        StopContentFadeIn();
        ResetSlideShows(reshow: false);
        StopStandbyVideo();

        StoreWindowBounds();

        try { _mediaPlayer.Stop(); } catch { }
        _mediaPlayer.Dispose();
    }

    // 窓の位置と大きさを設定に書き込む（保存するのは映る部分＝題名の帯を除く大きさ）
    // アプリ終了時は Close が遅れて設定の保存に間に合わないため、MovieController.CloseDisplay からも呼ぶ
    public void StoreWindowBounds()
    {
        double saveLeft   = _isFullScreen ? _savedLeft   : Left;
        double saveTop    = _isFullScreen ? _savedTop    : Top;
        double saveWidth  = _isFullScreen ? _savedWidth  : Width;
        double saveHeight = _isFullScreen ? _savedHeight : Height;

        _settings.MovieWindowX      = saveLeft;
        _settings.MovieWindowY      = saveTop;
        var (ncW, ncH) = NcSizeDip();
        _settings.MovieWindowWidth  = Math.Round(saveWidth  - ncW);
        _settings.MovieWindowHeight = Math.Round(saveHeight - ncH);
    }
}
