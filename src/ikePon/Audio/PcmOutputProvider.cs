using NAudio.Wave;

namespace ikePon.Audio;

/// <summary>
/// float のミックスを整数 PCM（24bit / 16bit）に変換して出力デバイスへ渡す。
/// 排他モードでデバイスが float を受け付けないとき、NAudio が内部で Windows の DMO リサンプラーを挟むのを避けるために使う
/// （DMO 経由だと再生位置に関係なくランダムに音が途切れることがあったため）。
/// Read() はオーディオスレッドから呼ばれる。new しない。
/// </summary>
public sealed class PcmOutputProvider : IWaveProvider
{
    private readonly ISampleProvider _source;
    private readonly int _bytesPerSample;
    private float[] _floatBuf = new float[65536];

    public WaveFormat WaveFormat { get; }

    public PcmOutputProvider(ISampleProvider source, int bitsPerSample)
    {
        if (bitsPerSample != 16 && bitsPerSample != 24)
            throw new ArgumentOutOfRangeException(nameof(bitsPerSample));
        _source = source;
        _bytesPerSample = bitsPerSample / 8;
        WaveFormat = new WaveFormatExtensible(source.WaveFormat.SampleRate, bitsPerSample, source.WaveFormat.Channels);
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        int samples = count / _bytesPerSample;
        if (samples > _floatBuf.Length) _floatBuf = new float[samples]; // 想定外に大きい要求のときだけ
        int read = _source.Read(_floatBuf, 0, samples);

        int o = offset;
        if (_bytesPerSample == 3)
        {
            for (int i = 0; i < read; i++)
            {
                float f = _floatBuf[i];
                if (f > 1f) f = 1f; else if (f < -1f) f = -1f;
                int v = (int)(f * 8388607f);
                buffer[o]     = (byte)v;
                buffer[o + 1] = (byte)(v >> 8);
                buffer[o + 2] = (byte)(v >> 16);
                o += 3;
            }
        }
        else
        {
            for (int i = 0; i < read; i++)
            {
                float f = _floatBuf[i];
                if (f > 1f) f = 1f; else if (f < -1f) f = -1f;
                short v = (short)(f * 32767f);
                buffer[o]     = (byte)v;
                buffer[o + 1] = (byte)(v >> 8);
                o += 2;
            }
        }
        return read * _bytesPerSample;
    }
}
