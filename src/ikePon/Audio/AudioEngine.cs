using System.IO;
using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.CoreAudioApi;
using NAudio.Dsp;
using ikePon.Model;

namespace ikePon.Audio;

/// <summary>
/// 全パッドのオーディオソースを管理する Root ISampleProvider。
/// 8バンク × 16パッド = 128 ソースを事前確保し、GC負荷をゼロに抑える。
/// </summary>
public sealed class AudioEngine : ISampleProvider, IDisposable
{
    public const int BankCount = ProjectData.BankCount;
    public const int PadCount = BankData.PadCount;

    private readonly WaveFormat _format;
    private readonly PadAudioSource[,] _sources;
    private readonly AudioCategory[,] _padCategories;

    private WasapiOut? _wasapiOut;
    private AsioOut? _asioOut;
    private readonly string _asioDriverName; // 空 = WASAPI（v3.2.9〜 ASIO を選べる。v2.0.7 で入れて v2.0.8 で外していた）
    private NAudio.Wave.IWavePlayer? _waveOutFallback;

    private volatile int _activeBank;
    private volatile float _masterVol = 1f;
    private volatile float _bgmVol = 1f;
    private volatile float _seVol = 1f;
    private volatile float _movieVol = 1f;
    private volatile bool _paSeparate;
    private volatile bool _muteMaster;
    private volatile bool _muteBgm;
    private volatile bool _muteSe;
    private volatile bool _muteMovie;

    private readonly float[] _tempBuf = new float[65536];
    private readonly float[] _musicBuf = new float[65536];  // BGM + MOVIE バス（TALK EQ 対象）

    // TALK: 声の帯域（中域）をピーキング EQ で削る
    private const float TalkCenterHz   = 1500f;
    private const float TalkQ          = 0.6f;   // 約 600Hz〜3.7kHz をカバーする広帯域
    private const float TalkMaxCutDb   = 15f;    // フェーダー最大(127)時のカット量
    private const float TalkRampDbPerSec = 150f; // ON/OFF・フェーダー変化時の追従速度
    private const int   TalkChunkFrames = 64;    // 係数更新の単位
    private readonly BiQuadFilter _talkFilterL;
    private readonly BiQuadFilter _talkFilterR;
    private volatile bool _talkActive;
    private volatile float _talkDepth;           // 0.0〜1.0
    private float _talkCurrentDb;                // オーディオスレッド専用

    // 出力スレッドを MMCSS「Pro Audio」に登録して優先度を上げる（他の処理に割り込まれて音が途切れるのを防ぐ）
    [DllImport("avrt.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);
    [DllImport("avrt.dll")]
    private static extern bool AvSetMmThreadPriority(IntPtr handle, int priority);
    private const int AVRT_PRIORITY_HIGH = 1;
    [ThreadStatic] private static bool t_threadBoosted;

    // 出力コールバックの間隔監視（音切れの確認用。オーディオスレッドで書き、UI スレッドで読む）
    private long _lastReadTicks;
    private long _maxGapTicks;
    private int  _gapCount;      // 想定間隔の 2 倍を超えて空いた回数
    private long _maxReadTicks;  // Read() 自体にかかった最大時間
    private long _lastGapAtTicks; // 最後に間隔が空いた時刻（Stopwatch）
    private int  _lastCount;     // 1 回あたりの要求サンプル数

#if DEBUG
    private static readonly bool DebugSilent = Environment.GetEnvironmentVariable("IKEPON_SILENT") == "1";
#endif

    /// <summary>ASIO を指定したが開けなかったときのエラー内容（null = 問題なし）。</summary>
    public string? AsioFailedMessage { get; private set; }

    /// <summary>出力方式（ログ用）。</summary>
    public string OutputModeDescription { get; private set; } = "none";

    public WaveFormat WaveFormat => _format;

    /// <summary>前回呼び出し以降の出力コールバック最大間隔（ms）と、間隔が空きすぎた回数を返してリセットする。</summary>
    public (double maxGapMs, int gapCount, double maxReadMs, long lastGapAtTicks, int samplesPerCall) TakeCallbackGapStats()
    {
        double f   = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        long max   = Interlocked.Exchange(ref _maxGapTicks, 0);
        int  cnt   = Interlocked.Exchange(ref _gapCount, 0);
        long rmax  = Interlocked.Exchange(ref _maxReadTicks, 0);
        return (max * f, cnt, rmax * f, Interlocked.Read(ref _lastGapAtTicks), _lastCount);
    }

    /// <param name="asioDriverName">ASIO ドライバ名。空なら WASAPI で出力する。</param>
    public AudioEngine(string asioDriverName = "")
    {
        _asioDriverName = asioDriverName ?? "";
        int rate = DetectDeviceSampleRate();
        if (_asioDriverName.Length > 0)
        {
            // ASIO: ドライバが対応するレートで内部フォーマットを決める（Windows 側のレートを優先）
            try
            {
                _asioOut = new AsioOut(_asioDriverName);
                if (!_asioOut.IsSampleRateSupported(rate))
                    rate = _asioOut.IsSampleRateSupported(48000) ? 48000 : 44100;
            }
            catch (Exception ex)
            {
                try { _asioOut?.Dispose(); } catch { }
                _asioOut = null; // 開けなければ WASAPI で出力する
                AsioFailedMessage = ex.Message;
            }
        }
        _format = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
        _sources = new PadAudioSource[BankCount, PadCount];
        _padCategories = new AudioCategory[BankCount, PadCount];

        for (int b = 0; b < BankCount; b++)
            for (int p = 0; p < PadCount; p++)
            {
                _sources[b, p] = new PadAudioSource(_format);
                _padCategories[b, p] = AudioCategory.BGM; // 空きパッドは全部 BGM（v2.3.5〜。v2.3.4 までは下 2 段 SE）
            }

        _talkFilterL = BiQuadFilter.PeakingEQ(_format.SampleRate, TalkCenterHz, TalkQ, 0f);
        _talkFilterR = BiQuadFilter.PeakingEQ(_format.SampleRate, TalkCenterHz, TalkQ, 0f);
    }

    private static int DetectDeviceSampleRate()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return device.AudioClient.MixFormat.SampleRate;
        }
        catch
        {
            return 44100;
        }
    }

    /// <summary>
    /// 排他モードで渡す音声。デバイスが float を受け付ければそのまま、だめなら 24bit → 16bit の整数 PCM に自前で変換する。
    /// </summary>
    private IWaveProvider CreateExclusiveProvider(out string desc)
    {
        var floatProvider = new NAudio.Wave.SampleProviders.SampleToWaveProvider(this);
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var client = device.AudioClient;
            if (client.IsFormatSupported(AudioClientShareMode.Exclusive, _format))
            {
                desc = "float32";
                return floatProvider;
            }
            foreach (int bits in new[] { 24, 16 })
            {
                var pcm = new PcmOutputProvider(this, bits);
                if (client.IsFormatSupported(AudioClientShareMode.Exclusive, pcm.WaveFormat))
                {
                    desc = $"pcm{bits}";
                    return pcm;
                }
            }
        }
        catch { }
        desc = "float32(fallback)";
        return floatProvider;
    }

    /// <summary>true = WASAPI 排他モードを先に試す。false = 共有モードから。Start() の前に設定する。</summary>
    public bool ExclusiveMode { get; set; } = true;
    /// <summary>出力バッファ長（ms）。Start() の前に設定する。</summary>
    public int BufferMs { get; set; } = 30;
    /// <summary>排他モードの駆動方式。false = ポーリング（ドライバの合図が遅れる環境向け）。Start() の前に設定する。</summary>
    public bool EventSync { get; set; } = true;

    /// <summary>PC に入っている ASIO ドライバ名の一覧。</summary>
    public static string[] GetAsioDriverNames()
    {
        try { return AsioOut.GetDriverNames(); } catch { return []; }
    }

    public void Start()
    {
        int bufMs = Math.Clamp(BufferMs, 10, 200);

        // 0. ASIO（指定時）。バッファの長さはドライバ側（ASIO のコントロールパネル）で決まる
        if (_asioDriverName.Length > 0 && AsioFailedMessage == null)
        {
            try
            {
                _asioOut ??= new AsioOut(_asioDriverName);
                _asioOut.Init(new NAudio.Wave.SampleProviders.SampleToWaveProvider(this));
                _asioOut.Play();
                OutputModeDescription = $"ASIO {_asioDriverName} {_format.SampleRate}Hz buffer={_asioOut.FramesPerBuffer}frames";
                return;
            }
            catch (Exception ex)
            {
                try { _asioOut?.Stop(); } catch { }
                try { _asioOut?.Dispose(); } catch { }
                _asioOut = null;
                // ASIO が使えなければ WASAPI で出力する（無音にしない）
                AsioFailedMessage = ex.Message;
            }
        }

        // 1. WASAPI Exclusive — 起動時にデバイスのネイティブレートを取得済みなので形式が一致しやすい
        if (ExclusiveMode)
        {
            try
            {
                // デバイスが受け付ける形式を自前で選んで渡す（NAudio に変換させると DMO リサンプラーが挟まる）
                var provider = CreateExclusiveProvider(out string fmtDesc);
                using (var enumerator = new MMDeviceEnumerator())
                {
                    var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                    _wasapiOut = new WasapiOut(device, AudioClientShareMode.Exclusive, EventSync, bufMs);
                }
                _wasapiOut.Init(provider);
                _wasapiOut.Play();
                OutputModeDescription = $"WASAPI Exclusive {bufMs}ms {(EventSync ? "event" : "polling")} src={fmtDesc} out={_wasapiOut.OutputWaveFormat}";
                return;
            }
            catch
            {
                try { _wasapiOut?.Stop(); } catch { }
                try { _wasapiOut?.Dispose(); } catch { }
                _wasapiOut = null;
            }
        }

        // 2. WASAPI Shared — 内部フォーマットはデバイスのネイティブレートに合わせ済みなのでリサンプル不要
        try
        {
            _wasapiOut = new WasapiOut(AudioClientShareMode.Shared, bufMs);
            _wasapiOut.Init(this);
            _wasapiOut.Play();
            OutputModeDescription = $"WASAPI Shared {bufMs}ms out={_wasapiOut.OutputWaveFormat}";
            return;
        }
        catch
        {
            try { _wasapiOut?.Stop(); } catch { }
            try { _wasapiOut?.Dispose(); } catch { }
            _wasapiOut = null;
        }

        // 3. WaveOutEvent — 大きめバッファで安定動作
        try
        {
            var provider = new NAudio.Wave.SampleProviders.SampleToWaveProvider(this);
            var woe = new NAudio.Wave.WaveOutEvent { DesiredLatency = 200, NumberOfBuffers = 4 };
            woe.Init(provider);
            woe.Play();
            _waveOutFallback = woe;
            OutputModeDescription = "WaveOutEvent 200ms";
            return;
        }
        catch
        {
            try { _waveOutFallback?.Stop(); } catch { }
            try { _waveOutFallback?.Dispose(); } catch { }
            _waveOutFallback = null;
        }

        // 4. WASAPI Exclusive 100ms — 最終フォールバック
        try
        {
            _wasapiOut = new WasapiOut(AudioClientShareMode.Exclusive, 100);
            _wasapiOut.Init(this);
            _wasapiOut.Play();
            OutputModeDescription = $"WASAPI Exclusive 100ms out={_wasapiOut.OutputWaveFormat}";
        }
        catch { /* すべて失敗した場合は無音で動作継続 */ }
    }

    // ------------------------------------------------------------------
    // ソース管理
    // ------------------------------------------------------------------
    public PadAudioSource GetSource(int bankIdx, int padIdx) => _sources[bankIdx, padIdx];

    public void SetPadCategory(int bankIdx, int padIdx, AudioCategory cat)
    {
        _padCategories[bankIdx, padIdx] = cat;
    }

    // 同バンク内の2スロットのオーディオソース参照を入れ替える（再ロード不要）
    public void SwapSources(int bankIdx, int padA, int padB)
    {
        (_sources[bankIdx, padA], _sources[bankIdx, padB]) =
            (_sources[bankIdx, padB], _sources[bankIdx, padA]);
    }

    // 任意の 2 スロット（別バンク可）のオーディオソース参照を入れ替える（再ロード不要。Undo / Redo で使う）
    public void SwapSourcesAt(int bankA, int padA, int bankB, int padB)
    {
        (_sources[bankA, padA], _sources[bankB, padB]) = (_sources[bankB, padB], _sources[bankA, padA]);
    }

    // 2バンク間の全ソース参照を入れ替える（再ロード不要）
    public void SwapBankSources(int bankA, int bankB)
    {
        for (int p = 0; p < PadCount; p++)
            (_sources[bankA, p], _sources[bankB, p]) = (_sources[bankB, p], _sources[bankA, p]);
    }

    public int ActiveBank
    {
        get => _activeBank;
        set => _activeBank = Math.Clamp(value, 0, BankCount - 1);
    }

    // ボリューム（volatile write でスレッドセーフ）
    public float MasterVolume { get => _masterVol; set => _masterVol = ClampVol(value); }
    public float BgmVolume    { get => _bgmVol;    set => _bgmVol    = ClampVol(value); }
    public float SeVolume     { get => _seVol;     set => _seVol     = ClampVol(value); }
    public float MovieVolume  { get => _movieVol;  set => _movieVol  = ClampVol(value); }
    public bool  PaSeparate   { get => _paSeparate; set => _paSeparate = value; }

    // 出力メーター（v2.5.5〜）: 最終出力の L / R の最大値（絶対値）。レンダースレッドで大きいほうを残し、UI が読んだら 0 に戻す
    private float _meterPeakL, _meterPeakR;

    /// <summary>前回呼んでからの L / R の最大値（0〜、1 = 0 dBFS）を返して 0 に戻す。</summary>
    public (float l, float r) TakeMeterPeaks() =>
        (Interlocked.Exchange(ref _meterPeakL, 0f), Interlocked.Exchange(ref _meterPeakR, 0f));

    private void MeasureOutput(float[] buffer, int offset, int count)
    {
        int ch = Math.Max(1, _format.Channels);
        float l = 0f, r = 0f;
        for (int i = 0; i + ch - 1 < count; i += ch)
        {
            float a = Math.Abs(buffer[offset + i]);
            float bb = ch > 1 ? Math.Abs(buffer[offset + i + 1]) : a;
            if (a > l) l = a;
            if (bb > r) r = bb;
        }
        if (l > _meterPeakL) _meterPeakL = l; // 取りこぼしは次のブロックで拾うので、ロックはしない
        if (r > _meterPeakR) _meterPeakR = r;
    }
    public bool  MuteMaster   { get => _muteMaster; set => _muteMaster = value; }
    public bool  MuteBgm      { get => _muteBgm;    set => _muteBgm    = value; }
    public bool  MuteSe       { get => _muteSe;     set => _muteSe     = value; }
    public bool  MuteMovie    { get => _muteMovie;  set => _muteMovie  = value; }

    public bool  TalkActive   { get => _talkActive; set => _talkActive = value; }
    public float TalkDepth    { get => _talkDepth;  set => _talkDepth  = value < 0f ? 0f : value > 1f ? 1f : value; }

    private static float ClampVol(float v) => v < 0f ? 0f : v > 4f ? 4f : v;

    // ------------------------------------------------------------------
    // ISampleProvider.Read — オーディオスレッドから呼ばれる（GC負荷ゼロ）
    // ------------------------------------------------------------------
    public int Read(float[] buffer, int offset, int count)
    {
        if (!t_threadBoosted)
        {
            t_threadBoosted = true;
            try
            {
                uint idx = 0;
                IntPtr h = AvSetMmThreadCharacteristics("Pro Audio", ref idx);
                if (h != IntPtr.Zero) AvSetMmThreadPriority(h, AVRT_PRIORITY_HIGH);
                else Thread.CurrentThread.Priority = ThreadPriority.Highest;
            }
            catch { }
        }

        long now  = System.Diagnostics.Stopwatch.GetTimestamp();
        long last = _lastReadTicks;
        _lastReadTicks = now;
        if (last != 0)
        {
            long gap = now - last;
            // 想定間隔 = 1 回で要求されたフレーム数ぶんの時間
            long expected = (long)((double)count / _format.Channels / _format.SampleRate * System.Diagnostics.Stopwatch.Frequency);
            if (gap > _maxGapTicks) _maxGapTicks = gap;
            if (expected > 0 && gap > expected * 2) { Interlocked.Increment(ref _gapCount); _lastGapAtTicks = now; }
        }
        _lastCount = count;
        try { return ReadCore(buffer, offset, count); }
        finally
        {
            long spent = System.Diagnostics.Stopwatch.GetTimestamp() - now;
            if (spent > _maxReadTicks) _maxReadTicks = spent;
        }
    }

    /// <summary>
    /// 出力バッファを 0 にする。Array.Clear は使わないこと。
    /// NAudio の SampleToWaveProvider（WASAPI 共有・WaveOutEvent・ASIO）は byte[] を float[] に見せかけて渡すため、
    /// Array.Clear だと count バイト（float の 1/4）しか消えず、前回のデータに音が積み重なってブザー音になる。
    /// </summary>
    private static void ClearOutput(float[] buffer, int offset, int count)
    {
        for (int i = 0; i < count; i++) buffer[offset + i] = 0f;
    }

    private int ReadCore(float[] buffer, int offset, int count)
    {
        try
        {
            ClearOutput(buffer, offset, count);

            if (count > _tempBuf.Length)
                count = _tempBuf.Length;

            float mstr = _muteMaster ? 0f : _masterVol;
            bool separate = _paSeparate;
            bool hasMusic = false;
            Array.Clear(_musicBuf, 0, count);

            // 全バンクを混ぜる（v2.1.3〜 バンクを切り替えても再生は続く）。止まっているソースはすぐ飛ばすので負荷は小さい
            for (int key = 0; key < BankCount * PadCount; key++)
            {
                int bank = key / PadCount, pad = key % PadCount;
                var src = _sources[bank, pad];
                if (src.State == PadPlayState.Idle) continue;

                var cat = _padCategories[bank, pad];
                float catVol = cat switch
                {
                    AudioCategory.BGM   => _muteBgm   ? 0f : _bgmVol,
                    AudioCategory.SE    => _muteSe    ? 0f : _seVol,
                    _                   => _muteMovie ? 0f : _movieVol
                };

                Array.Clear(_tempBuf, 0, count);
                src.Read(_tempBuf, 0, count);

                // PIC（音無し動画）: 再生位置・ループ・終端検出のため読み進めるが、音は出さない
                if (cat == AudioCategory.Picture) continue;

                if (cat != AudioCategory.SE)
                {
                    // BGM / MOVIE は音楽バスに集約し、後段で TALK EQ を通す
                    for (int i = 0; i < count; i++)
                        _musicBuf[i] += _tempBuf[i] * catVol;
                    hasMusic = true;
                    continue;
                }

                float gain = catVol * mstr;
                if (!separate)
                {
                    for (int i = 0; i < count; i++)
                        buffer[offset + i] += _tempBuf[i] * gain;
                }
                else
                {
                    // PAセパレート: R=SE
                    for (int i = 0; i < count - 1; i += 2)
                    {
                        float mono = (_tempBuf[i] + _tempBuf[i + 1]) * 0.5f * gain;
                        buffer[offset + i + 1] += mono;  // R のみ
                    }
                }
            }

            ApplyTalkFilter(count, hasMusic);

            if (hasMusic)
            {
                if (!separate)
                {
                    for (int i = 0; i < count; i++)
                        buffer[offset + i] += _musicBuf[i] * mstr;
                }
                else
                {
                    // PAセパレート: L=BGM+MOVIE
                    for (int i = 0; i < count - 1; i += 2)
                    {
                        float mono = (_musicBuf[i] + _musicBuf[i + 1]) * 0.5f * mstr;
                        buffer[offset + i] += mono;       // L のみ
                    }
                }
            }
            MeasureOutput(buffer, offset, count); // 出力メーター（無音モードでも動きを確かめられるよう、無音にする前に測る）
#if DEBUG
            // 検証用: 環境変数 IKEPON_SILENT=1 なら、処理はそのままで出力だけ無音にする（夜間の自動テスト用）
            if (DebugSilent) ClearOutput(buffer, offset, count);
#endif
        }
        catch
        {
            // レンダースレッドをクラッシュさせないため例外を飲み込んで無音を返す
            try { ClearOutput(buffer, offset, count); } catch { }
        }

        return count;
    }

    /// <summary>
    /// 音楽バスに TALK EQ をかける。カット量は目標値へ滑らかに追従させる。
    /// 0dB 時も常にフィルタを通し、ON/OFF 切り替え時のフィルタ状態の不連続を避ける。
    /// </summary>
    private void ApplyTalkFilter(int count, bool hasMusic)
    {
        float targetDb = _talkActive ? -TalkMaxCutDb * _talkDepth : 0f;
        int frames = count / 2;
        float maxStep = TalkRampDbPerSec * TalkChunkFrames / _format.SampleRate;

        for (int f0 = 0; f0 < frames; f0 += TalkChunkFrames)
        {
            if (_talkCurrentDb != targetDb)
            {
                float diff = targetDb - _talkCurrentDb;
                _talkCurrentDb = Math.Abs(diff) <= maxStep ? targetDb : _talkCurrentDb + Math.Sign(diff) * maxStep;
                _talkFilterL.SetPeakingEq(_format.SampleRate, TalkCenterHz, TalkQ, _talkCurrentDb);
                _talkFilterR.SetPeakingEq(_format.SampleRate, TalkCenterHz, TalkQ, _talkCurrentDb);
            }
            if (!hasMusic) continue;

            int f1 = Math.Min(f0 + TalkChunkFrames, frames);
            for (int f = f0; f < f1; f++)
            {
                int i = f * 2;
                _musicBuf[i]     = _talkFilterL.Transform(_musicBuf[i]);
                _musicBuf[i + 1] = _talkFilterR.Transform(_musicBuf[i + 1]);
            }
        }
    }

    // ------------------------------------------------------------------
    // WASAPI/WaveOut 完全再初期化（PANIC時にセッションを閉じてループを解除）
    // Stop()+Play() はセッションを使い回すためドライバ側のループが残る場合がある。
    // Dispose()+Start() で IAudioClient を完全に閉じ、新規セッションを開く。
    // ------------------------------------------------------------------
    public void FlushOutput()
    {
        var oldWasapi  = _wasapiOut;
        var oldWaveOut = _waveOutFallback;
        var oldAsio    = _asioOut;
        _wasapiOut      = null;
        _waveOutFallback = null;
        _asioOut        = null;

        try { oldAsio?.Stop();    } catch { }
        try { oldAsio?.Dispose(); } catch { }

        try { oldWasapi?.Stop();    } catch { }
        try { oldWasapi?.Dispose(); } catch { }
        try { oldWaveOut?.Stop();    } catch { }
        try { oldWaveOut?.Dispose(); } catch { }

        Start();
    }

    public void Dispose()
    {
        try { _asioOut?.Stop();    } catch { }
        try { _asioOut?.Dispose(); } catch { }
        _wasapiOut?.Stop();
        _wasapiOut?.Dispose();
        _waveOutFallback?.Stop();
        _waveOutFallback?.Dispose();

        for (int b = 0; b < BankCount; b++)
            for (int p = 0; p < PadCount; p++)
                _sources[b, p].Dispose();
    }
}
