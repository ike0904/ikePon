using System;
using System.IO;
using System.Threading;
using NAudio.Wave;

namespace ikePon.Audio;

/// <summary>検証用: ASIO に渡すデータを WAV に記録し、Read の呼ばれ方をログに出す。</summary>
public sealed class AsioTap : ISampleProvider
{
    private readonly ISampleProvider _src;
    private WaveFileWriter? _w;
    private long _written;
    private readonly long _limit;
    private int _lastCount = -1, _lastTid = -1; private long _acc; private float _peak;
    public static Func<string>? StateFn;
    public WaveFormat WaveFormat => _src.WaveFormat;

    public AsioTap(ISampleProvider src, double seconds = 60)
    {
        _src = src;
        _limit = (long)(seconds * src.WaveFormat.SampleRate * src.WaveFormat.Channels);
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ikePon", "asio_tap.wav");
        _w = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(src.WaveFormat.SampleRate, src.WaveFormat.Channels));
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int n = _src.Read(buffer, offset, count);
        int tid = Environment.CurrentManagedThreadId;
        if (count != _lastCount || tid != _lastTid)
        {
            Logger.Log($"[AsioTap] count={count} ret={n} tid={tid} offset={offset} bufLen={buffer.Length}");
            _lastCount = count; _lastTid = tid;
        }
        for (int i = offset; i < offset + n; i++) { float a = Math.Abs(buffer[i]); if (a > _peak) _peak = a; }
        _acc += n;
        if (_acc >= WaveFormat.SampleRate * WaveFormat.Channels) { Logger.Log($"[AsioTap] peak={_peak:F4} {StateFn?.Invoke()}"); _acc = 0; _peak = 0; }
        var w = _w;
        if (w != null)
        {
            w.WriteSamples(buffer, offset, n);
            _written += n;
            if (_written >= _limit) { _w = null; w.Dispose(); Logger.Log("[AsioTap] wav closed"); }
        }
        return n;
    }

    private static long _macc; private static float _mpeak;
    public static void Measure(float[] buffer, int offset, int n, int rate)
    {
        for (int i = offset; i < offset + n; i++) { float a = Math.Abs(buffer[i]); if (a > _mpeak) _mpeak = a; }
        _macc += n;
        if (_macc >= rate * 2) { Logger.Log($"[EngineOut] peak={_mpeak:F4} {StateFn?.Invoke()}"); _macc = 0; _mpeak = 0; }
    }

    public void Close() { var w = Interlocked.Exchange(ref _w, null); w?.Dispose(); }
}
