using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace ikePon.UI.Windows;

/// <summary>
/// VLC で動画を開き、コマを画像（WriteableBitmap）で受け取る（v3.4.2〜）。中身の小窓で、Media Foundation（MediaElement）で開けない動画に使う。
/// 窓（VideoView）を使わないので、Popup やほかの WPF の部品の中にそのまま置ける。音は出さない。
/// 操作は UI スレッドから。VLC への命令（開く・位置・止める）は専用のスレッドで 1 つずつ順に行う（v3.4.4〜。裏で止めるのと次の再生が
/// 同時に動くと、新しい再生が止められたり VLC の中で固まったりするため。UI スレッドも待たせない）。
/// VLC の呼び戻し（別スレッド）では画素を写すだけで、画面への反映は UI スレッドで最新の 1 枚だけ（追いつかなければ捨てる。溜まらない）。
/// 小窓は間引いてよいので軽くする（v3.4.4〜）: 参照されないコマは読み解かない・ブロックのぼかしを省く・スレッドは 2 本まで・描くのは 15 コマ/秒まで
/// </summary>
public sealed class VlcFramePlayer : IDisposable
{
    private readonly LibVLC _lib;
    private readonly MediaPlayer _mp;
    private readonly Dispatcher _ui;
    private readonly int _maxWidth;

    // 呼び戻しの delegate は GC に回収されないよう持っておく
    private readonly MediaPlayer.LibVLCVideoFormatCb  _formatCb;
    private readonly MediaPlayer.LibVLCVideoCleanupCb _cleanupCb;
    private readonly MediaPlayer.LibVLCVideoLockCb    _lockCb;
    private readonly MediaPlayer.LibVLCVideoUnlockCb  _unlockCb;
    private readonly MediaPlayer.LibVLCVideoDisplayCb _displayCb;

    private readonly object _bufLock = new();
    private IntPtr _buf;          // VLC が書き込む先
    private byte[]? _frame;       // 最新のコマ（UI スレッドへ渡す）
    private int _w, _h;
    private bool _framePending;   // UI スレッドへの反映を頼んである
    private int _session;         // 開き直したら増やす（古いコマ・合図を捨てる）

    private string? _path;
    private bool _ended;

    // VLC への命令を順に行うスレッド
    private readonly BlockingCollection<Action> _cmds = new();
    private readonly Thread _worker;

    // 描くのは 15 コマ/秒まで
    private const long MinPresentMs = 66;
    private long _lastPresentTick;

    // 小窓を軽くする VLC の設定（動画ごと）
    private static readonly string[] LightOptions =
    {
        ":no-audio",
        ":avcodec-skip-frame=1",       // 参照されないコマ（B フレームなど）は読み解かない
        ":avcodec-skiploopfilter=4",   // ブロックのぼかし（デブロック）を省く
        ":avcodec-threads=2",          // DISPLAY・音の処理のぶんを残す
    };

    /// <summary>コマを描く先（大きさが変わると作り直す）</summary>
    public WriteableBitmap? Bitmap { get; private set; }
    /// <summary>Bitmap を作り直した（Image.Source に付け直す）</summary>
    public event Action<WriteableBitmap>? BitmapChanged;
    /// <summary>開いて最初のコマが描けた</summary>
    public event Action? FirstFrame;
    /// <summary>開けなかった</summary>
    public event Action<string>? Failed;
    /// <summary>最後まで来た（UI スレッド）</summary>
    public event Action? Ended;

    private bool _gotFirst;

    public VlcFramePlayer(LibVLC lib, Dispatcher ui, int maxWidth = 640)
    {
        _lib = lib;
        _ui = ui;
        _maxWidth = maxWidth;
        _mp = new MediaPlayer(lib) { Mute = true };
        _formatCb  = OnFormat;
        _cleanupCb = OnCleanup;
        _lockCb    = OnLock;
        _unlockCb  = (_, _, _) => { };
        _displayCb = OnDisplay;
        _mp.SetVideoFormatCallbacks(_formatCb, _cleanupCb);
        _mp.SetVideoCallbacks(_lockCb, _unlockCb, _displayCb);
        _mp.EndReached += (_, _) =>
        {
            int s = _session;
            _ui.BeginInvoke(() => { if (s != _session) return; _ended = true; Ended?.Invoke(); });
        };
        _mp.EncounteredError += (_, _) =>
        {
            int s = _session;
            _ui.BeginInvoke(() => { if (s == _session) Failed?.Invoke("VLC error"); });
        };
        _worker = new Thread(() =>
        {
            foreach (var cmd in _cmds.GetConsumingEnumerable())
            {
                try { cmd(); } catch (Exception ex) { Logger.Log($"[VlcFrame] command failed: {ex.Message}"); }
            }
        }) { IsBackground = true, Name = "VlcFramePlayer" };
        _worker.Start();
    }

    private void Post(Action cmd) { if (!_cmds.IsAddingCompleted) _cmds.Add(cmd); }

    /// <summary>開いて sec から流す</summary>
    public void Open(string path, double sec)
    {
        _session++;
        _path = path;
        _gotFirst = false;
        PlayFrom(sec);
    }

    private void PlayFrom(double sec)
    {
        _ended = false;
        if (_path == null) return;
        string path = _path;
        Post(() =>
        {
            using var media = new Media(_lib, new Uri(path));
            foreach (var o in LightOptions) media.AddOption(o);
            if (sec > 0.001) media.AddOption($":start-time={sec.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}");
            _mp.Play(media);
        });
    }

    /// <summary>今の位置（秒）</summary>
    public double Position => Math.Max(0, _mp.Time / 1000.0);

    /// <summary>長さ（秒。わからなければ 0）</summary>
    public double Duration => Math.Max(0, _mp.Length / 1000.0);

    public void Seek(double sec)
    {
        if (_path == null) return;
        // 最後まで来て止まったあとは位置を変えても動かないので、開き直す
        if (_ended || _mp.State is VLCState.Ended or VLCState.Stopped or VLCState.Error) { PlayFrom(sec); return; }
        long ms = (long)(sec * 1000);
        Post(() =>
        {
            _mp.Time = ms;
            if (_mp.State == VLCState.Paused) _mp.Play();
        });
    }

    public void Pause() => Post(() => { if (_mp.State == VLCState.Playing) _mp.SetPause(true); });

    public void Stop()
    {
        _session++;
        _path = null;
        _ended = false;
        // Stop は VLC の中で待つことがあるので、UI を止めないよう命令のスレッドで（次の Open より先に必ず終わる）
        Post(() => _mp.Stop());
    }

    // ------------------------------------------------------------------
    // VLC の呼び戻し（VLC のスレッド）
    // ------------------------------------------------------------------
    private uint OnFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        // RV32（BGRA の並び）で、幅 _maxWidth までに縮めてもらう
        Marshal.Copy(new[] { (byte)'R', (byte)'V', (byte)'3', (byte)'2' }, 0, chroma, 4);
        uint w = width, h = height;
        if (w > _maxWidth && w > 0) { h = (uint)Math.Max(2, Math.Round(h * (double)_maxWidth / w)); w = (uint)_maxWidth; }
        width = w; height = h;
        pitches = w * 4;
        lines = h;
        lock (_bufLock)
        {
            if (_buf != IntPtr.Zero) Marshal.FreeHGlobal(_buf);
            _buf = Marshal.AllocHGlobal((int)(w * 4 * h));
            _w = (int)w; _h = (int)h;
            _frame = new byte[w * 4 * h];
        }
        return 1;
    }

    private void OnCleanup(ref IntPtr opaque) { }

    private IntPtr OnLock(IntPtr opaque, IntPtr planes)
    {
        Marshal.WriteIntPtr(planes, _buf);
        return IntPtr.Zero;
    }

    private void OnDisplay(IntPtr opaque, IntPtr picture)
    {
        int s = _session;
        long now = Environment.TickCount64;
        lock (_bufLock)
        {
            if (_buf == IntPtr.Zero || _frame == null) return;
            if (_gotFirst && now - _lastPresentTick < MinPresentMs) return; // 間引く（最初のコマは必ず）
            Marshal.Copy(_buf, _frame, 0, _frame.Length);
            if (_framePending) return;
            _framePending = true;
            _lastPresentTick = now;
        }
        _ui.BeginInvoke(DispatcherPriority.Render, () => Present(s));
    }

    private void Present(int session)
    {
        byte[]? frame; int w, h;
        lock (_bufLock)
        {
            _framePending = false;
            frame = _frame; w = _w; h = _h;
            if (frame == null || session != _session) return;
            if (Bitmap == null || Bitmap.PixelWidth != w || Bitmap.PixelHeight != h)
            {
                Bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null);
                BitmapChanged?.Invoke(Bitmap);
            }
            Bitmap.WritePixels(new System.Windows.Int32Rect(0, 0, w, h), frame, w * 4, 0);
        }
        if (!_gotFirst) { _gotFirst = true; FirstFrame?.Invoke(); }
    }

    public void Dispose()
    {
        if (_cmds.IsAddingCompleted) return;
        _session++;
        _path = null;
        // 止めてから片付ける（命令のスレッドで、ほかの命令のあとに）
        Post(() =>
        {
            try { _mp.Stop(); _mp.Dispose(); } catch { }
            lock (_bufLock) { if (_buf != IntPtr.Zero) { Marshal.FreeHGlobal(_buf); _buf = IntPtr.Zero; } }
        });
        _cmds.CompleteAdding();
    }

    // ------------------------------------------------------------------
    // 1 コマだけ撮る（裏のスレッドから。StillFrameCache で Media Foundation が撮れなかったとき）
    // ------------------------------------------------------------------

    /// <summary>sec のコマを BGR32 で取り出す（幅 maxWidth まで。0 なら縮めない）。撮れなければ null</summary>
    public static BitmapSource? Grab(LibVLC lib, string path, double sec, int maxWidth, out string? error, int timeoutMs = 8000)
    {
        error = null;
        IntPtr buf = IntPtr.Zero;
        int w = 0, h = 0;
        byte[]? got = null;
        var done = new ManualResetEventSlim(false);
        var gate = new object();
        using var mp = new MediaPlayer(lib) { Mute = true };
        MediaPlayer.LibVLCVideoFormatCb format = (ref IntPtr o, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines) =>
        {
            Marshal.Copy(new[] { (byte)'R', (byte)'V', (byte)'3', (byte)'2' }, 0, chroma, 4);
            uint ww = width, hh = height;
            if (maxWidth > 0 && ww > maxWidth) { hh = (uint)Math.Max(2, Math.Round(hh * (double)maxWidth / ww)); ww = (uint)maxWidth; }
            width = ww; height = hh; pitches = ww * 4; lines = hh;
            lock (gate)
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                buf = Marshal.AllocHGlobal((int)(ww * 4 * hh));
                w = (int)ww; h = (int)hh;
            }
            return 1;
        };
        MediaPlayer.LibVLCVideoCleanupCb cleanup = (ref IntPtr o) => { };
        MediaPlayer.LibVLCVideoLockCb lck = (o, planes) => { Marshal.WriteIntPtr(planes, buf); return IntPtr.Zero; };
        MediaPlayer.LibVLCVideoUnlockCb unl = (o, p, planes) => { };
        MediaPlayer.LibVLCVideoDisplayCb disp = (o, p) =>
        {
            lock (gate)
            {
                if (got != null || buf == IntPtr.Zero) return;
                got = new byte[w * 4 * h];
                Marshal.Copy(buf, got, 0, got.Length);
            }
            done.Set();
        };
        mp.SetVideoFormatCallbacks(format, cleanup);
        mp.SetVideoCallbacks(lck, unl, disp);
        mp.EncounteredError += (_, _) => done.Set();
        mp.EndReached += (_, _) => done.Set();
        try
        {
            using (var media = new Media(lib, new Uri(path)))
            {
                media.AddOption(":no-audio");
                media.AddOption(":avcodec-threads=2");
                if (sec > 0.001) media.AddOption($":start-time={sec.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}");
                mp.Play(media);
            }
            if (!done.Wait(timeoutMs)) error = "VLC timeout";
            mp.Stop();
            lock (gate)
            {
                if (got == null) { error ??= "VLC no frame"; return null; }
                var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, got, w * 4);
                bmp.Freeze();
                return bmp;
            }
        }
        catch (Exception ex) { error = ex.Message; return null; }
        finally
        {
            GC.KeepAlive(format); GC.KeepAlive(cleanup); GC.KeepAlive(lck); GC.KeepAlive(unl); GC.KeepAlive(disp);
            lock (gate) { if (buf != IntPtr.Zero) { Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; } }
        }
    }
}
