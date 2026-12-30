using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using ikePon.Model;

namespace ikePon.Audio;

/// <summary>
/// 1パッド分の音声ソース。全ファイルをメモリに読み込んで再生する（再生中にファイルは読まない）。
/// v3.0.4〜 先頭の「プリロード上限」秒を読んだらパッドを使える状態にし、残りは裏で読み進める（再生しながら読む）。
/// Read() はオーディオスレッドから、Trigger/Stop は UI スレッドから呼ばれる。
/// </summary>
public sealed class PadAudioSource : ISampleProvider, IDisposable
{

    private readonly WaveFormat _format;
    private readonly object _lock = new();

    // 全ファイルをメモリに読み込む（ストリーミング廃止）。_preloadTotal は全体の見込みのサンプル数、
    // _decoded はそのうち読み終えた数（裏で読み進めている間は _preloadTotal より小さい、v3.0.4〜）
    private float[]? _preloaded;
    private int _preloadTotal;
    private volatile int _decoded;
    private volatile bool _fullyLoaded;
    private int _loadGen; // 読み込み直し・解放で裏の読み込みを止めるための世代
    private int _readPos;


    // State
    private volatile int _stateInt; // PadPlayState
    private FadeProcessor _fade;

    // Gain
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
    /// <summary>読み込んだサンプル（出力形式・インターリーブ）。波形表示用に読むだけ（v2.5.3〜）。
    /// 未読み込み・裏で読み込み中なら null（読み終えてから波形を作る、v3.0.4〜）</summary>
    public float[]? Samples => _fullyLoaded ? _preloaded : null;

    /// <summary>Samples のうち使うサンプル数（配列の後ろに見積もりの余りがある、v3.0.4〜）</summary>
    public int SampleCount => _fullyLoaded ? _preloadTotal : 0;

    /// <summary>最後まで読み終えたら true（裏で読み込み中は false、v3.0.4〜）</summary>
    public bool IsFullyLoaded => _fullyLoaded;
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
    /// <summary>
    /// ファイルを読み込む。先頭の thresholdSecs 秒を読んだら戻り（パッドを使える状態）、残りは裏で読み進める（v3.0.4〜）。
    /// v1.0.22〜v3.0.3 は最後まで読み終えるまで戻らなかった（thresholdSecs は使われていなかった）
    /// </summary>
    public bool Load(string filePath, int thresholdSecs, float padGain)
    {
        Unload();
        _padGain  = padGain;
        int gen = Interlocked.Increment(ref _loadGen);

        AudioFileReader reader;
        try
        {
            reader = new AudioFileReader(filePath);
        }
        catch
        {
            // 音声トラックのない動画: 動画の長さ分の無音を入れる。
            // 動画パッドは音声ソースの再生状態で黄色枠・ALL CUT・終了検知・ループを管理しているため、無音でも再生状態を持たせる
            if (!PadSettings.IsVideoPath(filePath)) return false;
            double durSec = GetVideoDurationSec(filePath);
            if (durSec <= 0) return false;
            var silent = new float[(long)(Math.Min(durSec, MaxDurationSec) * _format.SampleRate) * _format.Channels];
            lock (_lock)
            {
                _preloaded    = silent;
                _preloadTotal = silent.Length;
                _decoded      = silent.Length;
                _fullyLoaded  = true;
                FilePath      = filePath;
                WasTruncated  = durSec > MaxDurationSec;
                IsSilentVideo = true;
                FileTotalSec  = (float)Math.Min(durSec, MaxDurationSec);
            }
            return true;
        }

        var job = new DecodeJob(reader, _format, MaxDurationSec);
        int sr = _format.SampleRate, ch = _format.Channels;
        // 先頭だけ読む
        job.DecodeUntil((long)Math.Max(1, thresholdSecs) * sr * ch, () => false);

        lock (_lock)
        {
            _preloaded    = job.Buffer;
            FilePath      = filePath;
            IsSilentVideo = false;
            if (job.Done) FinishLocked(job);
            else
            {
                // 裏で読み進めている間は、全体の長さを見積もりで持つ（時間の表示・シーク・フェードの計算に使う）
                _preloadTotal = job.Buffer.Length;
                _decoded      = job.Total;
                _fullyLoaded  = false;
                WasTruncated  = job.EstimatedSec > MaxDurationSec;
                FileTotalSec  = (float)Math.Min(job.EstimatedSec, MaxDurationSec);
            }
        }
        if (job.Done) { reader.Dispose(); return true; }

        // 残りは裏で読む（専用スレッドが、待っているパッドを交代で少しずつ読む。再生中で残りが少ないパッドを先に、v3.0.6〜）
        BackgroundDecoder.Enqueue(new BackgroundDecoder.Item(this, job, reader, gen, filePath));
        return true;
    }

    /// <summary>裏で読み込み中のファイル数と、その全体の読み終えた割合（0〜1、v3.0.7〜）</summary>
    public static (int Count, double Progress) BackgroundStatus() => BackgroundDecoder.Status();

    /// <summary>裏で読み進めた分を、再生できるようにする（読み終えたら後処理）。読み込み直し・解放されていたら false</summary>
    private bool CommitDecoded(DecodeJob job, int gen, bool failed = false)
    {
        lock (_lock)
        {
            if (Volatile.Read(ref _loadGen) != gen) return false;
            if (!ReferenceEquals(_preloaded, job.Buffer))
            {
                // 見積もりより長かった（配列を広げた）
                _preloaded    = job.Buffer;
                _preloadTotal = job.Buffer.Length;
            }
            if (job.Done || failed) FinishLocked(job, failed);
            else _decoded = job.Total;
            return true;
        }
    }

    /// <summary>再生中（一時停止中を含む）で、読み終えた残りが headroomSamples より少ないか（裏の読み込みで先に読む）</summary>
    private bool NeedsDecodeSoon(int headroomSamples)
    {
        var st = (PadPlayState)_stateInt;
        if (st == PadPlayState.Idle) return false;
        return _decoded - _readPos < headroomSamples;
    }

    /// <summary>
    /// 裏の読み込み（v3.0.6〜）。専用のスレッド 1 本で、待っているパッドを 5 秒ずつ交代で読む（短い曲はすぐ読み終わり、
    /// 長い動画が他を待たせない）。再生中で読み終えた残りが 30 秒を切ったパッドは先に読む（再生が読み込みに追いつかないように）。
    /// v3.0.4〜v3.0.5 は 1 ファイルずつ最後まで読んでいたため、長い動画の後ろの短い曲が先頭しか読めず、シーク先が無音になっていた
    /// </summary>
    private static class BackgroundDecoder
    {
        public sealed record Item(PadAudioSource Src, DecodeJob Job, AudioFileReader Reader, int Gen, string Path);

        private static readonly List<Item> Queue = new();
        private static readonly AutoResetEvent Signal = new(false);
        private static Thread? _worker;
        private static int _next;

        /// <summary>裏で読み込み中のファイル数と、その全体の読み終えた割合（0〜1）。KEYPAD の見出しの表示用（v3.0.7〜）</summary>
        public static (int Count, double Progress) Status()
        {
            lock (Queue)
            {
                int count = 0;
                long done = 0, total = 0;
                foreach (var q in Queue)
                {
                    if (Volatile.Read(ref q.Src._loadGen) != q.Gen) continue;
                    count++;
                    done  += q.Src._decoded;
                    total += Math.Max(q.Src._decoded, q.Src._preloadTotal);
                }
                return (count, total > 0 ? (double)done / total : 0);
            }
        }

        public static void Enqueue(Item item)
        {
            lock (Queue)
            {
                Queue.Add(item);
                if (_worker == null)
                {
                    _worker = new Thread(Run) { IsBackground = true, Name = "ikePon background decode", Priority = ThreadPriority.BelowNormal };
                    _worker.Start();
                }
            }
            Signal.Set();
        }

        private static void Run()
        {
            while (true)
            {
                Item? item = null;
                lock (Queue)
                {
                    // 読み込み直し・解放されたものは捨てる
                    for (int k = Queue.Count - 1; k >= 0; k--)
                    {
                        var q = Queue[k];
                        if (Volatile.Read(ref q.Src._loadGen) != q.Gen) { Queue.RemoveAt(k); q.Reader.Dispose(); }
                    }
                    if (Queue.Count > 0)
                    {
                        // 再生中で残りが少ないものを先に。なければ交代で
                        item = Queue.FirstOrDefault(q => q.Src.NeedsDecodeSoon(30 * q.Src._format.SampleRate * q.Src._format.Channels));
                        if (item == null)
                        {
                            _next %= Queue.Count;
                            item = Queue[_next++];
                        }
                    }
                }
                if (item == null) { Signal.WaitOne(); continue; }

                var src = item.Src;
                int perSec = src._format.SampleRate * src._format.Channels;
                bool Cancelled() => Volatile.Read(ref src._loadGen) != item.Gen;
                bool finished = false;
                try
                {
                    // 5 秒ぶん、1 秒ずつ読んでは再生できるようにする
                    for (int step = 0; step < 5 && !item.Job.Done && !Cancelled(); step++)
                    {
                        item.Job.DecodeUntil(item.Job.Total + (long)perSec, Cancelled);
                        if (!src.CommitDecoded(item.Job, item.Gen)) break;
                    }
                    finished = item.Job.Done || Cancelled();
                    if (item.Job.Done && !Cancelled())
                        ikePon.Logger.Log($"[Load] background done: {System.IO.Path.GetFileName(item.Path)} {src.FileTotalSec:F1}s");
                }
                catch (Exception ex)
                {
                    ikePon.Logger.Log($"[Load] background decode failed: {item.Path} {ex.Message}");
                    src.CommitDecoded(item.Job, item.Gen, failed: true);
                    finished = true;
                }
                if (finished)
                {
                    lock (Queue) Queue.Remove(item);
                    item.Reader.Dispose();
                }
            }
        }
    }

    /// <summary>読み終えた（または途中で読めなくなった）ときの後処理（_lock の中で呼ぶ）</summary>
    private void FinishLocked(DecodeJob job, bool failed = false)
    {
        int total = job.Total;
        // 配列は切りそろえない（長い動画で同じ大きさの配列をもう 1 つ作ることになるため。後ろの余りは見積もりの 1 秒ほど）。
        // 使う長さは _preloadTotal（波形は SampleCount で作る）
        _preloaded    = job.Buffer;
        _preloadTotal = total;
        _decoded      = total;
        _fullyLoaded  = true;
        WasTruncated  = !failed && job.Truncated;
        FileTotalSec  = _format.SampleRate > 0 && _format.Channels > 0
            ? (float)total / (_format.SampleRate * _format.Channels) : 0f;
        if (_readPos > total) _readPos = total;
    }

    /// <summary>1 ファイル分のデコード（先頭を読んで返し、続きを裏で読むため状態を持つ）</summary>
    private sealed class DecodeJob
    {
        private readonly ISampleProvider _p;
        private readonly int _maxSamples;
        private int _zeros;
        public float[] Buffer;
        public int Total;
        public bool Done;
        public bool Truncated;
        public readonly double EstimatedSec;

        public DecodeJob(AudioFileReader reader, WaveFormat target, float maxSec)
        {
            ISampleProvider p = reader;
            if (p.WaveFormat.SampleRate != target.SampleRate)
                p = new WdlResamplingSampleProvider(p, target.SampleRate);
            if (p.WaveFormat.Channels != target.Channels)
                p = target.Channels == 2
                    ? (ISampleProvider)new MonoToStereoSampleProvider(p)
                    : new StereoToMonoSampleProvider(p);
            _p = p;
            _maxSamples = (int)(target.SampleRate * target.Channels * maxSec); // 99:59上限
            // ファイルの長さから最終サイズを見積もって一度に確保する（List の倍々拡張で巨大な一時配列が何度もできると、
            // 再生中のバックグラウンド読み込みで重い GC が走り音切れ・画面の引っかかりの原因になる）
            try { EstimatedSec = reader.TotalTime.TotalSeconds; } catch { }
            long est = (long)((EstimatedSec + 1.0) * target.SampleRate) * target.Channels;
            Buffer = new float[(int)Math.Clamp(est, target.SampleRate * target.Channels, (long)_maxSamples)];
        }

        /// <summary>limit サンプルまで（またはファイルの終わりまで）読む</summary>
        public void DecodeUntil(long limit, Func<bool> cancelled)
        {
            // n==0 が連続しても即終了せずリトライ（WDL resampler warmup / MF デコーダ初期化対策）
            while (!Done && Total < limit && !cancelled())
            {
                if (_zeros >= 10 || Total >= _maxSamples) { Done = true; Truncated = Total >= _maxSamples; break; }
                if (Total == Buffer.Length)
                    Array.Resize(ref Buffer, (int)Math.Min((long)Buffer.Length + Buffer.Length / 2, _maxSamples));
                int n = _p.Read(Buffer, Total, Math.Min(4096, Buffer.Length - Total));
                if (n > 0) { _zeros = 0; Total += n; }
                else _zeros++;
            }
            if (!Done && (_zeros >= 10 || Total >= _maxSamples)) { Done = true; Truncated = Total >= _maxSamples; }
        }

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

    public void UpdateGain(float padGain) => _padGain = padGain;

    public void Unload()
    {
        Interlocked.Increment(ref _loadGen); // 裏の読み込みを止める
        lock (_lock)
        {
            _stateInt        = (int)PadPlayState.Idle;
            _fade.Reset();
            _preloaded       = null;
            _preloadTotal    = 0;
            _decoded         = 0;
            _fullyLoaded     = false;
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

                float gain = _padGain;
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
        // 読み終えたところまで（裏で読み込み中は _preloadTotal より手前。追いついたらその間は無音で待つ、v3.0.4〜）
        int limit = Math.Min(_decoded, _preloadTotal);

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
                    float main  = (_readPos     + i < limit) ? _preloaded[_readPos     + i] : 0f;
                    float loop  = (_xfadeReadPos + i < limit) ? _preloaded[_xfadeReadPos + i] : 0f;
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
            int available = limit - _readPos;
            // 読み込みに追いついた（裏で読み込み中）: この回は無音で待つ。
            // 読み終えていてファイルの終わりにいるときは、下の終端チェックへ進む（ぴったり追いついたまま読み終えた場合も終われるように）
            if (available <= 0 && !(_fullyLoaded && _readPos >= _preloadTotal)) break;

            // クロスフェード開始位置で区切る
            int readLimit = count - written;
            if (_canCrossfade && _endSec > 0f && _shouldLoop && st == PadPlayState.Playing)
            {
                int xfStart = Math.Max(0, (int)((_endSec - 0.2f) * sr * ch));
                if (_readPos < xfStart)
                    readLimit = Math.Min(readLimit, xfStart - _readPos);
            }

            int toRead = Math.Max(0, Math.Min(readLimit, available));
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
    public void Dispose() => Unload();
}
