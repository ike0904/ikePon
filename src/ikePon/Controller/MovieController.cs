using System;
using System.Threading.Tasks;
using System.Windows;
using ikePon.Model;
using ikePon.UI.Windows;
using ikePon;
using LibVLCSharp.Shared;

namespace ikePon.Controller;

public sealed class MovieController : IDisposable
{
    private readonly AppSettings _settings;
    private MovieWindow? _window;

    private LibVLC? _libVLC;

    // 映像の回転ごとの VLC（v3.0.2〜）。VLC の回転フィルターは動画ごとの設定では効かず、VLC 全体の設定でしか効かないため、
    // 90° / 180° / 270° それぞれの VLC を持つ（DISPLAY の窓は回転のある動画のときだけ、その VLC の再生役に差し替える）
    private readonly Dictionary<int, LibVLC> _rotLibVLC = new();
    private readonly object _rotLock = new();

    /// <summary>回転 rot（0 / 90 / 180 / 270）の動画を出す VLC。0 はふだんの VLC</summary>
    public LibVLC LibVLCFor(int rot)
    {
        if (rot == 0) return _libVLC!;
        lock (_rotLock)
        {
            if (!_rotLibVLC.TryGetValue(rot, out var lib))
            {
                // ハードウェアデコードの映像（iPhone の HDR・HEVC 10bit など）には回転フィルターが掛からないので、CPU でデコードする
                lib = new LibVLC("--no-audio", "--aout=none", "--no-video-title-show", "--avcodec-hw=none",
                                 "--video-filter=transform", $"--transform-type={rot}");
                _rotLibVLC[rot] = lib;
            }
            return lib;
        }
    }
    private volatile bool _vlcReady;
    private volatile bool _pendingOpen;

    public bool DisplayActive  { get; private set; }

    /// <summary>STANDBY PIC（スタンバイ画像を出すか）。起動時は ON。DISPLAY を閉じても覚えておく（v2.9.3〜）</summary>
    public bool StandbyEnabled { get; private set; } = true;
    public event Action<bool>? StandbyEnabledChanged;

    public void ToggleStandby() => SetStandby(!StandbyEnabled);

    /// <summary>
    /// STANDBY PIC を ON/OFF する。fade が null なら全体設定のスタンバイ画像のフェードイン／フェードアウトに従う。
    /// true / false なら設定にかかわらずフェード／カット（ボタンの右クリックのメニュー、v3.0.1〜）
    /// </summary>
    public void SetStandby(bool on, bool? fade = null)
    {
        if (StandbyEnabled == on) return;
        StandbyEnabled = on;
        _window?.SetStandbyEnabled(on, fade);
        StandbyEnabledChanged?.Invoke(on);
    }
    public bool IsFullScreen   => _settings.MovieMode == MovieDisplayMode.FullScreen;
    public bool IsBuffering    => _window?.IsBuffering ?? false;
    /// <summary>ふだんの VLC（裏で作り終えていれば。まだなら null）。中身の小窓・静止画の撮影で、Media Foundation で開けない動画に使う（v3.4.2〜）</summary>
    public LibVLC? ReadyLibVLC => _vlcReady ? _libVLC : null;
    public bool IsFading       => _window?.IsFading    ?? false;

    /// <summary>DISPが点灯中で映像もスタンバイ画像も表示されていない（黒画面）場合に true</summary>
    public bool IsBlackScreen  => DisplayActive && (_window?.IsBlackScreen ?? false);

    public event Action<bool>? DisplayActiveChanged;
    public event Action<bool>? FullScreenChanged;
    public event Action<string>? StatusMessage;
    public event Action? VideoLoopEndReached;
    public event Action<long>? VideoShown;
    public event Action? VideoFreezeAtEnd;
    public event Action? VideoEndedWhileFading;
    /// <summary>表示中のスライドショーの番目が変わった（フォルダ, 番目, 枚数）。表示をやめたときは (null, 0, 0)（v2.9.2〜）</summary>
    public event Action<string?, int, int>? SlideShowPositionChanged;

    /// <summary>ループしないスライドショーのパッドが 1 周した（フォルダ）。v2.9.5〜</summary>
    public event Action<string>? SlideShowLapEnded;

    public MovieController(AppSettings settings)
    {
        _settings     = settings;
        DisplayActive = false; // 起動時は常にOFF
        _pendingOpen  = false;

        // バックグラウンドでVLC初期化（初回DISP押下の待ち時間を解消）
        Task.Run(() =>
        {
            try
            {
                Core.Initialize();
                _libVLC = new LibVLC("--no-audio", "--aout=none", "--no-video-title-show");
                _vlcReady = true;
                // 回転用の VLC も裏で作っておく（初めて回転のある動画を出すときに待たないよう）
                foreach (int r in new[] { 90, 180, 270 }) LibVLCFor(r);

                if (_pendingOpen)
                {
                    _pendingOpen = false;
                    Application.Current?.Dispatcher.BeginInvoke(new Action(OpenDisplay));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MovieController] VLC init error: {ex}");
            }
        });
    }

    public void OpenDisplay()
    {
        if (!_vlcReady)
        {
            StatusMessage?.Invoke(L.S("Str_Ctrl_MovieInit"));
            _pendingOpen = true;
            // VLC がちょうど初期化完了した場合のダブルチェック（競合状態対策）
            if (!_vlcReady) return;
            _pendingOpen = false;
        }

        if (DisplayActive && _window != null && _window.IsVisible) return;
        DisplayActive = true;
        _settings.DisplayOutputActive = true;

        if (_window == null || !_window.IsVisible)
        {
            _window = new MovieWindow(_settings, _libVLC!, LibVLCFor);
            _window.InitStandbyEnabled(StandbyEnabled);
            _window.FullScreenChanged     += OnWindowFullScreenChanged;
            _window.LoopEndReached        += OnWindowLoopEndReached;
            _window.VideoShown            += OnWindowVideoShown;
            _window.VideoFreezeAtEnd      += OnWindowVideoFreezeAtEnd;
            _window.VideoEndedWhileFading += OnWindowVideoEndedWhileFading;
            _window.SlideShowPositionChanged += OnWindowSlideShowPositionChanged;
            _window.SlideShowLapEnded        += OnWindowSlideShowLapEnded;
            _window.Closed += OnWindowClosed;
            _window.Show();
            _window.ShowStandby(immediate: true); // 初期スタンバイを即時表示（フェードインさせるとVLC初期化中の白が透けて見える）

            if (_settings.MovieMode == MovieDisplayMode.FullScreen)
                _window.SetFullScreen(true);
        }

        DisplayActiveChanged?.Invoke(true);
    }

    public void CloseDisplay()
    {
        _pendingOpen = false;
        DisplayActive = false;
        _settings.DisplayOutputActive = false;

        if (_window != null)
        {
            var w = _window;
            _window = null; // 先に null 化して二重クローズを防ぐ
            w.FullScreenChanged     -= OnWindowFullScreenChanged;
            w.LoopEndReached        -= OnWindowLoopEndReached;
            w.VideoShown            -= OnWindowVideoShown;
            w.VideoFreezeAtEnd      -= OnWindowVideoFreezeAtEnd;
            w.VideoEndedWhileFading -= OnWindowVideoEndedWhileFading;
            w.SlideShowPositionChanged -= OnWindowSlideShowPositionChanged;
            w.SlideShowLapEnded        -= OnWindowSlideShowLapEnded;
            w.Closed -= OnWindowClosed;
            SlideShowPositionChanged?.Invoke(null, 0, 0);
            w.StoreWindowBounds(); // Close は遅れるので、アプリ終了時の設定保存に間に合うよう先に書き込む
            w.StopVideo(); // VLC を非同期停止 + スタンバイ表示
            Logger.Log("[MC] CloseDisplay: scheduling window.Close() in 150ms");
            // VLC 描画スレッド（D3D11）が停止するまで待ってから Window を Close
            // 即時 Close すると VLC render thread が解放済み D3D11 surface にアクセスしクラッシュする
            Task.Delay(150).ContinueWith(_ => w.Dispatcher.InvokeAsync(() =>
            {
                try { w.Close(); } catch { }
                Logger.Log("[MC] CloseDisplay: window closed");
            }));
        }

        DisplayActiveChanged?.Invoke(false);
        FullScreenChanged?.Invoke(IsFullScreen);
    }

    public void ToggleDisplay()
    {
        if (DisplayActive) CloseDisplay();
        else OpenDisplay();
    }

    public void ToggleFullScreen()
    {
        bool newState = _settings.MovieMode != MovieDisplayMode.FullScreen;
        _settings.MovieMode = newState ? MovieDisplayMode.FullScreen : MovieDisplayMode.Window;
        // フェード中はオーバーレイが旧サイズのまま残るため、先に映像を即停止する
        if (_window?.IsFading == true) _window.StopVideo();
        _window?.SetFullScreen(newState);
        FullScreenChanged?.Invoke(newState);
    }

    /// <summary>全画面を解除して、映る部分を 1280×720 にし、指定の窓と同じモニターの真ん中に出す（v3.3.5〜。表示メニュー）</summary>
    public void ResetWindow(IntPtr nearHwnd)
    {
        if (_window == null) return;
        if (IsFullScreen) ToggleFullScreen();
        _window.ResetPlacement(nearHwnd);
    }

    public void PlayVideo(string filePath, double startSec, double endSec = -1,
        AfterPlaybackBehavior afterPlayback = AfterPlaybackBehavior.Stop, double fadeInSec = 0, int rotationDeg = 0)
    {
        if (!DisplayActive || _window == null) return;
        _window.PlayVideo(filePath, startSec, endSec, afterPlayback, fadeInSec, rotationDeg);
    }

    /// <summary>出している静止画パッドの回転をその場で変える（v3.0.2〜）</summary>
    public void SetImageRotation(string path, int rotationDeg) => _window?.SetImageRotation(path, rotationDeg);

    /// <summary>再生中の動画の回転を変える（今の位置から出し直す、v3.0.2〜）</summary>
    public void SetVideoRotation(string path, int rotationDeg) => _window?.SetVideoRotation(path, rotationDeg);

    public void StopVideo()
    {
        _window?.StopVideo();
    }

    public void FadeVideo(double durationSec)
    {
        _window?.FadeVideo(durationSec);
    }

    /// <summary>出しているスライドショー（パッド）をループする / 1 周で終わる に切り替える（v2.9.5〜）</summary>
    public void SetSlideShowLoop(bool loop) => _window?.SetSlideShowLoop(loop);

    public void CompleteFade()
    {
        _window?.CompleteFade();
    }

    public void PanicFade(double durationSec)
    {
        _window?.FadeVideo(durationSec);
    }

    public void PanicStop()
    {
        CloseDisplay();
    }

    public void PauseVideo()
    {
        _window?.PauseVideo();
    }

    public void ResumeVideo()
    {
        _window?.ResumeVideo();
    }

    public void SeekVideo(float fraction)
    {
        _window?.SeekVideo(fraction);
    }

    /// <summary>静止画の動画で止めているフレームを変える（v3.0.12〜）</summary>
    public void SeekStillFrame(double sec) => _window?.SeekStillFrame(sec);

    public long GetCurrentVideoTimeMs() => _window?.GetCurrentTimeMs() ?? -1L;

    public void UpdateAfterPlayback(AfterPlaybackBehavior afterPlayback)
    {
        _window?.UpdateAfterPlayback(afterPlayback);
    }

    public void ReloadStandbyImage()
    {
        _window?.LoadStandbyImage(_settings.MovieStandbyImagePath);
    }

    /// <summary>スライドショーの設定を変えたとき: 取っておいたスライドショーを捨て、表示中なら新しい設定で出し直す</summary>
    public void ResetSlideShows() => _window?.ResetSlideShows();

    /// <summary>表示中のスライドショーを index 番目（1〜）から再生する</summary>
    public void SlideShowJumpTo(int index) => _window?.SlideShowJumpTo(index);

    /// <summary>表示中のスライドショーのフォルダ（DISPLAY OFF・表示していなければ null）</summary>
    public string? CurrentSlideShowFolder => _window?.CurrentSlideShowFolder;

    public void Dispose()
    {
        CloseDisplay();
        _libVLC?.Dispose();
        _libVLC = null;
        lock (_rotLock)
        {
            foreach (var lib in _rotLibVLC.Values) lib.Dispose();
            _rotLibVLC.Clear();
        }
    }

    private void OnWindowFullScreenChanged(bool isFullScreen)
    {
        _settings.MovieMode = isFullScreen ? MovieDisplayMode.FullScreen : MovieDisplayMode.Window;
        FullScreenChanged?.Invoke(isFullScreen);
    }

    private void OnWindowLoopEndReached() => VideoLoopEndReached?.Invoke();
    private void OnWindowVideoShown(long ms) => VideoShown?.Invoke(ms);
    private void OnWindowVideoFreezeAtEnd() => VideoFreezeAtEnd?.Invoke();
    private void OnWindowVideoEndedWhileFading() => VideoEndedWhileFading?.Invoke();
    private void OnWindowSlideShowPositionChanged(string? folder, int pos, int count) => SlideShowPositionChanged?.Invoke(folder, pos, count);
    private void OnWindowSlideShowLapEnded(string folder) => SlideShowLapEnded?.Invoke(folder);

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _window = null;
        DisplayActive = false;
        _settings.DisplayOutputActive = false;
        DisplayActiveChanged?.Invoke(false);
        FullScreenChanged?.Invoke(IsFullScreen);
    }
}
