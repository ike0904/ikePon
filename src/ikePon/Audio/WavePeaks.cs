namespace ikePon.Audio;

/// <summary>
/// 波形表示用のピーク（v2.5.3〜）。全チャンネルの平均（モノ）を <see cref="BinFrames"/> フレームごとに最小・最大でまとめる。
/// 拡大して 1 ピクセルが BinFrames より細かくなったら、元のサンプルから直接求める。
/// </summary>
public sealed class WavePeaks
{
    public const int BinFrames = 512;

    private readonly float[] _samples;
    private readonly int _channels;
    private readonly float[] _min;
    private readonly float[] _max;

    public long Frames { get; }

    private WavePeaks(float[] samples, int channels, float[] min, float[] max, long frames)
    {
        _samples  = samples;
        _channels = channels;
        _min = min;
        _max = max;
        Frames = frames;
    }

    /// <summary>サンプル（インターリーブ）からピークを作る。5 分の曲で数十 ms（呼び出し側で別スレッドに回す）。</summary>
    /// <param name="length">使うサンプル数（配列の後ろに使わない分がある場合。-1 で配列の全部、v3.0.4〜）</param>
    public static WavePeaks Build(float[] samples, int channels, int length = -1)
    {
        channels = Math.Max(1, channels);
        long frames = (length >= 0 ? Math.Min(length, samples.Length) : samples.Length) / channels;
        int bins = (int)((frames + BinFrames - 1) / BinFrames);
        var min = new float[bins];
        var max = new float[bins];
        float inv = 1f / channels;
        for (int b = 0; b < bins; b++)
        {
            long f0 = (long)b * BinFrames, f1 = Math.Min(frames, f0 + BinFrames);
            float lo = 0f, hi = 0f;
            for (long f = f0; f < f1; f++)
            {
                long i = f * channels;
                float v = 0f;
                for (int c = 0; c < channels; c++) v += samples[i + c];
                v *= inv;
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            min[b] = lo;
            max[b] = hi;
        }
        return new WavePeaks(samples, channels, min, max, frames);
    }

    /// <summary>[f0, f1) フレームの最小・最大（-1〜1）。</summary>
    public void MinMax(long f0, long f1, out float lo, out float hi)
    {
        lo = 0f; hi = 0f;
        f0 = Math.Clamp(f0, 0, Frames);
        f1 = Math.Clamp(f1, 0, Frames);
        if (f1 <= f0) { if (f0 >= Frames) return; f1 = f0 + 1; }

        if (f1 - f0 >= BinFrames * 2)
        {
            int b0 = (int)(f0 / BinFrames), b1 = (int)Math.Min(_min.Length, (f1 + BinFrames - 1) / BinFrames);
            for (int b = b0; b < b1; b++)
            {
                if (_min[b] < lo) lo = _min[b];
                if (_max[b] > hi) hi = _max[b];
            }
            return;
        }

        float inv = 1f / _channels;
        for (long f = f0; f < f1; f++)
        {
            long i = f * _channels;
            float v = 0f;
            for (int c = 0; c < _channels; c++) v += _samples[i + c];
            v *= inv;
            if (v < lo) lo = v;
            if (v > hi) hi = v;
        }
    }
}
