using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using ikePon.Model;

namespace ikePon.Audio;

/// <summary>
/// 1パッド分の音声ソース。全ファイルを完全プリロード（メモリ再生）に一本化。
/// Read() はオーディオスレッドから、Trigger/Stop は UI スレッドから呼ばれる。
/// </summary>
public sealed class PadAudioSource : ISampleProvider, IDisposable
{

    private readonly WaveFormat _format;
    private readonly object _lock = new();

    // 全ファイル完全プリロード（ストリーミング廃止）
    private float[]? _preloaded;
    private int _preloadTotal;
    private int _readPos;

    // State
    private volatile int _stateInt; // PadPlayState
    private FadeProcessor _fade;

    // Gain
    private float _fileGain = 1f;
    private float _padGain  = 1f;

    // Playback range
    private float _startSec     = 0f;
    private float _endSec       = -1f; // -1 = end of file
    private float _loopStartSec = -1f; // -1 = loop from _startSec
    private float _shortFadeSec = 0.5f;
    private bool  _shouldLoop   = false;

    // フェードイン（再生開始時。ループ再開・一時停止からの再開では行わない）
    private int _fadeInSamples; // 0 = フェードインなし
    private int _fadeInDone;

    // 最後まで再生した後「フェードアウト」: 終了位置（未指定ならファイル末尾）から逆算してフェードアウトする。0 = 無効
    private float _endFadeSec;

    // ループクロスフェード（0.2秒×2 = 0.4秒）
    private bool _canCrossfade;   // 条件を満たすか（Trigger時に評価）
    private bool _inCrossfade;    // クロスフェード実行中
    private int  _xfadeReadPos;   // ループ側の読み取り位置
    private int  _xfadeSamples;   // クロスフェード総サンプル数（0.4秒）
    private int  _xfadeDone;      // 完了済みサンプル数

    public WaveFormat WaveFormat => _format;
    public PadPlayState State    => (PadPlayState)_stateInt;
    public float PlaybackPosition { get; private set; }
    public string? FilePath { get; private set; }
    public float FileTotalSec { get; private set; }
    /// <summary>読み込んだサンプル（出力形式・インターリーブ）。波形表示用に読むだけ（v2.5.3〜）。未読み込みなら null。</summary>
    public float[]? Samples => _preloaded;
    public bool WasTruncated { get; private set; }
    /// <summary>音声トラックのない動画（無音で代用している）なら true。</summary>
    public bool IsSilentVideo { get; private set; }

    private const float MaxDurationSec = 5999f; // 99:59上限

    /// <summary>フェードアウト中の現在ゲイン係数（1.0=開始, 0.0=無音）。再生中は 1.0。</summary>
    public float FadeGain =>
        (PadPlayState)_stateInt == PadPlayState.FadingOut ? _fade.Gain : 1f;

    public PadAudioSource(WaveFormat format) { _format = format; }

    // ------------------------------------------------------------------
    // Load / Unload
    // ------------------------------------------------------------------
    public bool Load(string filePath, int thresholdSecs, float fileGain, float padGain)
    {
        Unload();
        _fileGain = fileGain;
        _padGain  = padGain;

        float[] samples;
        bool wasTruncated;
        bool silentVideo = false;
        try
        {
            using var reader = new AudioFileReader(filePath);
            samples = ConvertToFormat(reader, _format, out wasTruncated);
        }
        catch
        {
            // 音声トラックのない動画: 動画の長さ分の無音を入れる。
            // 動画パッドは音声ソースの再生状態で黄色枠・ALL CUT・終了検知・ループを管理しているため、無音でも再生状態を持たせる
            if (!PadSettings.IsVideoPath(filePath)) return false;
            double durSec = GetVideoDurationSec(filePath);
            if (durSec <= 0) return false;
            wasTruncated = durSec > MaxDurationSec;
            samples      = new float[(long)(Math.Min(durSec, MaxDurationSec) * _format.SampleRate) * _format.Channels];
            silentVideo  = true;
        }

        lock (_lock)
        {
            _preloaded    = samples;
            _preloadTotal = samples.Length;
            FilePath      = filePath;
            WasTruncated  = wasTruncated;
            IsSilentVideo = silentVideo;
            FileTotalSec  = wasTruncated
                ? MaxDurationSec
                : (_format.SampleRate > 0 && _format.Channels > 0
                    ? (float)_preloadTotal / (_format.SampleRate * _format.Channels)
                    : 0f);
        }
        return true;
    }

    // ------------------------------------------------------------------
    // 動画の長さ取得（音声トラックがなくても取れるよう Media Foundation のソースリーダーで直接読む）
    // ------------------------------------------------------------------
    [System.Runtime.InteropServices.DllImport("mfreadwrite.dll", ExactSpelling = true, PreserveSig = false)]
    private static extern void MFCreateSourceReaderFromURL(
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string url,
        IntPtr attributes,
        out NAudio.MediaFoundation.IMFSourceReader reader);

    [System.Runtime.InteropServices.DllImport("ole32.dll")]
    private static extern int PropVariantClear(IntPtr pvar);

    private const int MF_SOURCE_READER_MEDIASOURCE = unchecked((int)0xFFFFFFFF);
    private static readonly Guid MF_PD_DURATION = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
    private const ushort VT_UI8 = 21;

    /// <summary>動画ファイルの長さ（秒）。取得できなければ 0。</summary>
    private static double GetVideoDurationSec(string filePath)
    {
        NAudio.MediaFoundation.MediaFoundationApi.Startup();
        IntPtr pv = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(24); // PROPVARIANT
        NAudio.MediaFoundation.IMFSourceReader? reader = null;
        try
        {
            for (int i = 0; i < 24; i++) System.Runtime.InteropServices.Marshal.WriteByte(pv, i, 0);
            MFCreateSourceReaderFromURL(filePath, IntPtr.Zero, out reader);
            if (reader.GetPresentationAttribute(MF_SOURCE_READER_MEDIASOURCE, MF_PD_DURATION, pv) < 0) return 0;
            if ((ushort)System.Runtime.InteropServices.Marshal.ReadInt16(pv) != VT_UI8) return 0;
            long hns = System.Runtime.InteropServices.Marshal.ReadInt64(pv, 8); // 100ns 単位
            return hns / 10_000_000.0;
        }
        catch
        {
            return 0;
        }
        finally
        {
            PropVariantClear(pv);
            System.Runtime.InteropServices.Marshal.FreeCoTaskMem(pv);
            if (reader != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(reader);
        }
    }

    public void UpdateGain(float fileGain, float padGain)
    {
        _fileGain = fileGain;
        _padGain  = padGain;
    }

    public void Unload()
    {
        lock (_lock)
        {
            _stateInt        = (int)PadPlayState.Idle;
            _fade.Reset();
            _preloaded       = null;
            _preloadTotal    = 0;
            _readPos         = 0;
            FilePath         = null;
            FileTotalSec     = 0f;
            WasTruncated     = false;
            IsSilentVideo    = false;
            PlaybackPosition = 0f;
            _inCrossfade     = false;
            _canCrossfade    = false;
        }
    }

    // ------------------------------------------------------------------
    // Trigger / Stop
    // ------------------------------------------------------------------

    /// <summary>
    /// パッドをトリガー。再生中・フェード中問わず即座に startSec から再生開始。
    /// </summary>
    /// <param name="fadeInSec">フェードイン時間（0 = なし）</param>
    /// <param name="endFadeSec">最後まで再生した後「フェードアウト」のフェード時間（0 = 無効）</param>
    public void Trigger(float startSec, float endSec, float shortFadeSec, bool shouldLoop = false, float loopStartSec = -1f,
                        float fadeInSec = 0f, float endFadeSec = 0f)
    {
        lock (_lock)
        {
            if (_preloaded == null) return;

            _startSec     = Math.Max(0f, startSec);
            _endSec       = endSec;
            _loopStartSec = loopStartSec;
            _shortFadeSec = shortFadeSec;
            _shouldLoop   = shouldLoop;
            _endFadeSec   = Math.Max(0f, endFadeSec);
            _fadeInSamples = fadeInSec > 0.01f ? (int)(fadeInSec * _format.SampleRate) * _format.Channels : 0;
            _fadeInDone    = 0;

            if (_preloaded != null)
            {
                _readPos = Math.Clamp(
                    (int)(_startSec * _format.SampleRate * _format.Channels),
                    0, _preloadTotal);
            }

            _fade.Reset();
            // 開始位置＝終了位置（動画を静止画として表示）: 音は出さずに即終了（1 バッファ分も鳴らさない）
            if (_endSec > 0f && _startSec >= _endSec - 0.005f)
            {
                _stateInt        = (int)PadPlayState.Idle;
                PlaybackPosition = 0f;
                _inCrossfade     = false;
                return;
            }
            _stateInt        = (int)PadPlayState.Playing;
            PlaybackPosition = 0f;
            _inCrossfade     = false;
            _canCrossfade    = EvalCanCrossfade();
        }
    }

    public void Stop(float fadeDuration)
    {
        lock (_lock)
        {
            var st = (PadPlayState)_stateInt;
            if (st == PadPlayState.Playing || st == PadPlayState.FadingOut)
            {
                _inCrossfade = false; // クロスフェード中断
                _fade.StartFadeOut(fadeDuration, _format.SampleRate * _format.Channels);
                _stateInt = (int)PadPlayState.FadingOut;
            }
            else if (st == PadPlayState.Paused)
            {
                // 一時停止中は出力が既に無音なので即時 Idle へ遷移
                _stateInt    = (int)PadPlayState.Idle;
                _fade.Reset();
                PlaybackPosition = 0f;
                _inCrossfade = false;
            }
        }
    }

    public void StopImmediate()
    {
        lock (_lock)
        {
            _stateInt        = (int)PadPlayState.Idle;
            _fade.Reset();
            PlaybackPosition = 0f;
            _inCrossfade     = false;
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            if ((PadPlayState)_stateInt == PadPlayState.Playing)
                _stateInt = (int)PadPlayState.Paused;
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            if ((PadPlayState)_stateInt == PadPlayState.Paused)
                _stateInt = (int)PadPlayState.Playing;
        }
    }

    // ------------------------------------------------------------------
    // ISampleProvider.Read — オーディオスレッドから呼ばれる
    // ------------------------------------------------------------------
    public int Read(float[] buffer, int offset, int count)
    {
        lock (_lock)
        {
            PadPlayState st = (PadPlayState)_stateInt;

            if (st == PadPlayState.Idle || st == PadPlayState.Paused)
            {
                Array.Clear(buffer, offset, count);
                return count;
            }

            try
            {
                int actualRead = ReadSource(buffer, offset, count, st);

                float gain = _fileGain * _padGain;
                if (Math.Abs(gain - 1f) > 0.001f)
                    for (int i = 0; i < actualRead; i++) buffer[offset + i] *= gain;

                if (_fadeInDone < _fadeInSamples)
                {
                    for (int i = 0; i < actualRead && _fadeInDone < _fadeInSamples; i++, _fadeInDone++)
                        buffer[offset + i] *= (float)_fadeInDone / _fadeInSamples;
                }

                // ReadSource 内で終了フェード（最後まで再生した後「フェードアウト」）が始まった場合も同じバッファから適用する
                if (st == PadPlayState.FadingOut || (PadPlayState)_stateInt == PadPlayState.FadingOut)
                {
                    bool done = _fade.Apply(buffer, offset, actualRead);
                    if (done)
                    {
                        if ((PadPlayState)_stateInt == PadPlayState.FadingOut)
                        {
                            _stateInt = (int)PadPlayState.Idle;
                            PlaybackPosition = 0f;
                        }
                    }
                }
            }
            catch
            {
                _stateInt = (int)PadPlayState.Idle;
                _fade.Reset();
                _inCrossfade = false;
                Array.Clear(buffer, offset, count);
            }

            return count;
        }
    }

    private int ReadSource(float[] buffer, int offset, int count, PadPlayState st)
    {
        if (_preloaded == null) { Array.Clear(buffer, offset, count); return count; }

        int sr = _format.SampleRate, ch = _format.Channels;
        int written = 0;

        while (written < count)
        {
            if (_inCrossfade)
            {
                // ── クロスフェードブレンド ──────────────────────────
                int remaining  = count - written;
                int xfLeft     = _xfadeSamples - _xfadeDone;
                int toProcess  = Math.Min(remaining, xfLeft);

                for (int i = 0; i < toProcess; i++)
                {
                    float t     = (float)(_xfadeDone + i) / _xfadeSamples;
                    float angle = t * (MathF.PI / 2f);
                    float main  = (_readPos     + i < _preloadTotal) ? _preloaded[_readPos     + i] : 0f;
                    float loop  = (_xfadeReadPos + i < _preloadTotal) ? _preloaded[_xfadeReadPos + i] : 0f;
                    buffer[offset + written + i] = main * MathF.Cos(angle) + loop * MathF.Sin(angle);
                }

                _readPos      += toProcess;
                _xfadeReadPos += toProcess;
                _xfadeDone    += toProcess;
                written       += toProcess;
                PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;

                if (_xfadeDone >= _xfadeSamples)
                {
                    // クロスフェード完了：ループ側の位置へ移行
                    _inCrossfade = false;
                    _readPos     = _xfadeReadPos;
                    PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
                }
                continue;
            }

            // ── 通常読み取り ─────────────────────────────────────
            int available = _preloadTotal - _readPos;
            if (available <= 0) { break; }

            // クロスフェード開始位置で区切る
            int readLimit = count - written;
            if (_canCrossfade && _endSec > 0f && _shouldLoop && st == PadPlayState.Playing)
            {
                int xfStart = Math.Max(0, (int)((_endSec - 0.2f) * sr * ch));
                if (_readPos < xfStart)
                    readLimit = Math.Min(readLimit, xfStart - _readPos);
            }

            int toRead = Math.Min(readLimit, available);
            if (toRead > 0)
            {
                Array.Copy(_preloaded, _readPos, buffer, offset + written, toRead);
                _readPos += toRead;
                written  += toRead;
                PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
            }

            // クロスフェード開始判定
            if (_canCrossfade && _endSec > 0f && _shouldLoop && st == PadPlayState.Playing)
            {
                int xfStart = Math.Max(0, (int)((_endSec - 0.2f) * sr * ch));
                if (_readPos >= xfStart && !_inCrossfade)
                {
                    float loopTo  = _loopStartSec >= 0f ? _loopStartSec : _startSec;
                    _xfadeReadPos = Math.Max(0, (int)((loopTo - 0.2f) * sr * ch));
                    _xfadeSamples = (int)(0.4f * sr * ch);
                    _xfadeDone    = 0;
                    _inCrossfade  = true;
                    continue; // クロスフェード処理へ
                }
            }

            // 最後まで再生した後「フェードアウト」: 終了位置（未指定ならファイル末尾）からフェード時間だけ手前でフェード開始し、
            // 終了位置でちょうど消える（フェード完了で Idle）
            if (_endFadeSec > 0f && !_shouldLoop && (PadPlayState)_stateInt == PadPlayState.Playing)
            {
                float endPos       = _endSec > 0f ? _endSec : FileTotalSec;
                float fadeStartSec = Math.Max(_startSec, endPos - _endFadeSec);
                float curSec = sr > 0 && ch > 0 ? (float)_readPos / (sr * ch) : 0f;
                if (curSec >= fadeStartSec)
                {
                    _inCrossfade = false;
                    // 再生中に ＞ を ON にして、すでにフェード開始位置を過ぎていた場合は残り時間でフェードする（v2.1.5〜）
                    float fadeSec = Math.Clamp(endPos - curSec, 0.01f, _endFadeSec);
                    _fade.StartFadeOut(fadeSec, sr * ch);
                    _stateInt = (int)PadPlayState.FadingOut;
                    st = PadPlayState.FadingOut;
                    continue;
                }
            }

            // endSec チェック（クロスフェード非適用時）
            if (_endSec > 0f && st == PadPlayState.Playing)
            {
                float curSec = sr > 0 && ch > 0 ? (float)_readPos / (sr * ch) : 0f;
                if (curSec >= _endSec)
                {
                    if (_shouldLoop)
                    {
                        float loopTo = _loopStartSec >= 0f ? _loopStartSec : _startSec;
                        _readPos = Math.Clamp((int)(loopTo * sr * ch), 0, _preloadTotal);
                        PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
                        continue;
                    }
                    else { TriggerEndFade(); break; }
                }
            }

            // ファイル終端チェック
            if (_readPos >= _preloadTotal)
            {
                var cur = (PadPlayState)_stateInt;
                if (cur == PadPlayState.Playing)
                {
                    if (_shouldLoop)
                    {
                        float loopTo = _loopStartSec >= 0f ? _loopStartSec : _startSec;
                        _readPos = Math.Clamp((int)(loopTo * sr * ch), 0, _preloadTotal);
                        PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
                        continue;
                    }
                    else { _stateInt = (int)PadPlayState.Idle; _fade.Reset(); PlaybackPosition = 0f; break; }
                }
                else if (cur == PadPlayState.FadingOut)
                {
                    _stateInt = (int)PadPlayState.Idle; _fade.Reset(); PlaybackPosition = 0f; break;
                }
                else break;
            }

            if (toRead == 0) break; // 安全弁
        }

        if (written < count) Array.Clear(buffer, offset + written, count - written);
        return written > 0 ? written : count;
    }

    public void SeekToFraction(float fraction)
    {
        lock (_lock)
        {
            if (_preloaded == null || (PadPlayState)_stateInt == PadPlayState.Idle) return;
            _readPos = Math.Clamp((int)(fraction * _preloadTotal), 0, _preloadTotal);
            PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
            _inCrossfade = false;
        }
    }

    public void SeekToSec(float targetSec)
    {
        lock (_lock)
        {
            if (_preloaded == null || (PadPlayState)_stateInt == PadPlayState.Idle) return;
            int samplePos = (int)(targetSec * _format.SampleRate * _format.Channels);
            _readPos = Math.Clamp(samplePos, 0, _preloadTotal);
            PlaybackPosition = _preloadTotal > 0 ? (float)_readPos / _preloadTotal : 0f;
            _inCrossfade = false;
        }
    }

    public void SetLoop(bool loop)
    {
        lock (_lock)
        {
            _shouldLoop   = loop;
            _canCrossfade = EvalCanCrossfade();
        }
    }

    /// <summary>最後まで再生した後「フェードアウト」のフェード時間を設定する（0 = 無効）。再生中の変更にも反映される。</summary>
    public void SetEndFade(float sec)
    {
        lock (_lock) { _endFadeSec = Math.Max(0f, sec); }
    }

    /// <summary>クロスフェード適用条件を評価する。</summary>
    private bool EvalCanCrossfade()
    {
        if (!_shouldLoop || _endSec <= 0f) return false;
        float loopTo = _loopStartSec >= 0f ? _loopStartSec : _startSec;
        return (FileTotalSec - _endSec >= 0.2f) && (loopTo >= 0.2f);
    }

    private void TriggerEndFade()
    {
        lock (_lock)
        {
            if ((PadPlayState)_stateInt == PadPlayState.Playing)
            {
                _inCrossfade = false;
                _fade.StartFadeOut(_shortFadeSec, _format.SampleRate * _format.Channels);
                _stateInt = (int)PadPlayState.FadingOut;
            }
        }
    }

    // ------------------------------------------------------------------
    // ヘルパー
    // ------------------------------------------------------------------

    /// <summary>全データを一括デコード＆フォーマット変換（ロード時のみ実行）。</summary>
    private static float[] ConvertToFormat(AudioFileReader reader, WaveFormat target, out bool truncated)
    {
        ISampleProvider p = reader;
        if (p.WaveFormat.SampleRate != target.SampleRate)
            p = new WdlResamplingSampleProvider(p, target.SampleRate);
        if (p.WaveFormat.Channels != target.Channels)
            p = target.Channels == 2
                ? (ISampleProvider)new MonoToStereoSampleProvider(p)
                : new StereoToMonoSampleProvider(p);

        int maxSamples = (int)(target.SampleRate * target.Channels * MaxDurationSec); // 99:59上限
        // ファイルの長さから最終サイズを見積もって一度に確保する（List の倍々拡張で巨大な一時配列が何度もできると、
        // 再生中のバックグラウンド読み込みで重い GC が走り音切れ・画面の引っかかりの原因になる）
        double estSec = 0;
        try { estSec = reader.TotalTime.TotalSeconds; } catch { }
        long est = (long)((estSec + 1.0) * target.SampleRate) * target.Channels;
        var result = new float[(int)Math.Clamp(est, target.SampleRate * target.Channels, (long)maxSamples)];
        int total = 0;
        // n==0 が連続しても即終了せずリトライ（WDL resampler warmup / MF デコーダ初期化対策）
        int zeros = 0;
        while (zeros < 10 && total < maxSamples)
        {
            if (total == result.Length)
                Array.Resize(ref result, (int)Math.Min((long)result.Length + result.Length / 2, maxSamples));
            int n = p.Read(result, total, Math.Min(4096, result.Length - total));
            if (n > 0) { zeros = 0; total += n; }
            else zeros++;
        }
        truncated = total >= maxSamples;
        if (total != result.Length) Array.Resize(ref result, total);
        return result;
    }

    public void Dispose() => Unload();
}
