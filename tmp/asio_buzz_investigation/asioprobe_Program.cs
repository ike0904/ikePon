using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.Wave.Asio;

static class P
{
    const string Drv = "KORG 2ch 1bit Audio Device";

    [STAThread]
    static int Main(string[] a)
    {
        Console.WriteLine($"mainNativeTid={GetCurrentThreadId()} apartment={Thread.CurrentThread.GetApartmentState()}");
        string mode = a.Length > 0 ? a[0] : "info";
        string allOpts = a.Length > 3 ? a[3] : "";
        IWavePlayer wdm = null;
        if (allOpts.Contains("wasapi"))
        {
            // 同じ DAC を WASAPI 共有モードでも同時に使う（ikePon の libVLC・Windows の音を想定）
            var dev = new NAudio.CoreAudioApi.MMDeviceEnumerator().GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia);
            Console.WriteLine($"WASAPI default device={dev.FriendlyName} mix={dev.AudioClient.MixFormat}");
            bool excl = allOpts.Contains("wasapiexcl");
            var w = new WasapiOut(dev, excl ? NAudio.CoreAudioApi.AudioClientShareMode.Exclusive : NAudio.CoreAudioApi.AudioClientShareMode.Shared, true, 30);
            double wamp = allOpts.Contains("wtone") ? 0.03 : 0;
            var sig = new NAudio.Wave.SampleProviders.SignalGenerator(excl ? 48000 : dev.AudioClient.MixFormat.SampleRate, 2) { Frequency = 660, Gain = wamp };
            w.Init(excl ? new NAudio.Wave.SampleProviders.SampleToWaveProvider24(sig) : sig.ToWaveProvider());
            w.Play();
            wdm = w;
            Console.WriteLine($"WASAPI {(excl ? "exclusive" : "shared")} playing (amp={wamp})");
        }
        try
        {
            switch (mode)
            {
                case "info": Info(); break;
                case "raw": Raw(a); break;
                case "naudio": NA(a); break;
            }
        }
        catch (Exception ex) { Console.WriteLine("EXCEPTION: " + ex.GetType().Name + ": " + ex.Message); return 1; }
        finally { wdm?.Stop(); wdm?.Dispose(); }
        return 0;
    }

    // ---------------- info ----------------
    static void Info()
    {
        var d = AsioDriver.GetAsioDriverByName(Drv);
        Console.WriteLine("init=" + d.Init(IntPtr.Zero));
        Console.WriteLine($"name={d.GetDriverName()} ver={d.GetDriverVersion()}");
        d.GetChannels(out int ni, out int no);
        Console.WriteLine($"channels in={ni} out={no}");
        d.GetBufferSize(out int mn, out int mx, out int pf, out int gr);
        Console.WriteLine($"buffer min={mn} max={mx} pref={pf} gran={gr}");
        Console.WriteLine($"rate now={d.GetSampleRate()}");
        foreach (var r in new[] { 44100, 48000, 88200, 96000, 176400, 192000 })
            Console.WriteLine($"  canRate {r} = {d.CanSampleRate(r)}");
        for (int i = 0; i < no; i++) { var c = d.GetChannelInfo(i, false); Console.WriteLine($"  out{i} type={c.type} name={c.name} group={c.channelGroup}"); }
        for (int i = 0; i < ni; i++) { var c = d.GetChannelInfo(i, true); Console.WriteLine($"  in{i} type={c.type} name={c.name}"); }
        d.ReleaseComAsioDriver();
    }

    // ---------------- raw ASIO (own callbacks) ----------------
    [StructLayout(LayoutKind.Sequential)]
    struct BufInfo { public int isInput; public int ch; public IntPtr b0; public IntPtr b1; }

    static AsioSampleType _type;
    static IntPtr[,] _bufs = new IntPtr[2, 2];
    static int _frames;
    static double _phase, _amp, _rate;
    static AsioDriver _d;
    static bool _outputReady, _timeInfoYes, _fill = true;
    const int N = 40000;
    static long[] _tBs = new long[N]; static int[] _idx = new int[N]; static int[] _kind = new int[N]; static int[] _tid = new int[N]; static long[] _dur = new long[N];
    static int _n; static long[] _spos = new long[N];
    static List<string> _msgs = new();
    static AsioCallbacks _cb; // GC 対策で保持

    static void Raw(string[] a)
    {
        // raw <seconds> <amp> <opts>   opts: ti=timeInfo対応と答える, nor=OutputReadyを呼ばない, nofill=何も書かない, nopump, busy, rate=xxxx, buf=xxx
        double sec = double.Parse(a[1]); _amp = double.Parse(a[2]);
        string opts = a.Length > 3 ? a[3] : "";
        _timeInfoYes = opts.Contains("ti");
        bool useOR = !opts.Contains("nor");
        _fill = !opts.Contains("nofill");
        _d = AsioDriver.GetAsioDriverByName(Drv);
        if (!_d.Init(IntPtr.Zero)) throw new Exception("init failed: " + _d.GetErrorMessage());
        _rate = 48000;
        var rm = System.Text.RegularExpressions.Regex.Match(opts, @"rate=(\d+)"); if (rm.Success) _rate = int.Parse(rm.Groups[1].Value);
        if (_d.GetSampleRate() != _rate) _d.SetSampleRate(_rate);
        _d.GetBufferSize(out _, out _, out int pref, out _);
        var bm = System.Text.RegularExpressions.Regex.Match(opts, @"buf=(\d+)"); _frames = bm.Success ? int.Parse(bm.Groups[1].Value) : pref;
        _type = _d.GetChannelInfo(0, false).type;
        try { _outputReady = useOR && _d.OutputReady() == AsioError.ASE_OK; } catch { _outputReady = false; }
        Console.WriteLine($"rate={_d.GetSampleRate()} frames={_frames} type={_type} outputReadySupported={_outputReady} timeInfoAnswer={_timeInfoYes} fill={_fill}");

        int sz = Marshal.SizeOf<BufInfo>();
        IntPtr p = Marshal.AllocHGlobal(sz * 2);
        for (int i = 0; i < 2; i++) Marshal.StructureToPtr(new BufInfo { isInput = 0, ch = i }, p + i * sz, false);
        _cb = new AsioCallbacks
        {
            pbufferSwitch = BufferSwitch,
            psampleRateDidChange = r => { lock (_msgs) _msgs.Add($"sampleRateDidChange {r}"); },
            pasioMessage = Message,
            pbufferSwitchTimeInfo = BufferSwitchTimeInfo,
        };
        _d.CreateBuffers(p, 2, _frames, ref _cb);
        for (int i = 0; i < 2; i++) { var bi = Marshal.PtrToStructure<BufInfo>(p + i * sz); _bufs[i, 0] = bi.b0; _bufs[i, 1] = bi.b1; }
        _d.GetLatencies(out int li, out int lo);
        Console.WriteLine($"latency in={li} out={lo}");
        for (int c = 0; c < 2; c++) for (int b = 0; b < 2; b++) Zero(_bufs[c, b]);
        _d.Start();
        Wait(sec, opts);
        _d.Stop();
        _d.DisposeBuffers();
        _d.ReleaseComAsioDriver();
        Report(sec);
    }

    static int BytesPerSample => _type switch { AsioSampleType.Int16LSB => 2, AsioSampleType.Int24LSB => 3, _ => 4 };
    static void Zero(IntPtr b) { var z = new byte[_frames * BytesPerSample]; Marshal.Copy(z, 0, b, z.Length); }

    static void Record(int kind, int idx, long t0)
    {
        int n = _n; if (n >= N) return;
        _tBs[n] = t0; _idx[n] = idx; _kind[n] = kind; _tid[n] = GetCurrentThreadId(); _dur[n] = Stopwatch.GetTimestamp() - t0; _n = n + 1;
    }

    static void BufferSwitch(int idx, bool direct)
    {
        long t0 = Stopwatch.GetTimestamp();
        Fill(idx);
        try { var ts = new Asio64Bit(); _d.GetSamplePosition(out long sp, ref ts); if (_n < N) _spos[_n] = sp; } catch { }
        Record(0, idx, t0);
    }
    static IntPtr BufferSwitchTimeInfo(IntPtr ti, int idx, bool direct)
    {
        long t0 = Stopwatch.GetTimestamp();
        if (_timeInfoYes) Fill(idx);
        Record(1, idx, t0);
        return ti;
    }
    static int Message(AsioMessageSelector sel, int value, IntPtr msg, IntPtr opt)
    {
        int ret = 0;
        if (sel == AsioMessageSelector.kAsioSelectorSupported)
        {
            var q = (AsioMessageSelector)value;
            ret = q switch
            {
                AsioMessageSelector.kAsioEngineVersion => 1,
                AsioMessageSelector.kAsioResetRequest => 1,
                AsioMessageSelector.kAsioSupportsTimeInfo => _timeInfoYes ? 1 : 0,
                _ => 0
            };
            lock (_msgs) _msgs.Add($"selectorSupported? {q}({value}) -> {ret}");
            return ret;
        }
        if (sel == AsioMessageSelector.kAsioEngineVersion) ret = 2;
        else if (sel == AsioMessageSelector.kAsioSupportsTimeInfo) ret = _timeInfoYes ? 1 : 0;
        else if (sel == AsioMessageSelector.kAsioResetRequest) ret = 1;
        lock (_msgs) _msgs.Add($"message {sel}({(int)sel}) value={value} -> {ret}  tid={GetCurrentThreadId()}");
        return ret;
    }

    static unsafe void Fill(int idx)
    {
        if (!_fill) return;
        double inc = 2 * Math.PI * 440 / _rate;
        double ph = _phase;
        for (int c = 0; c < 2; c++)
        {
            ph = _phase;
            byte* b = (byte*)_bufs[c, idx];
            for (int i = 0; i < _frames; i++)
            {
                double v = _amp * Math.Sin(ph); ph += inc;
                switch (_type)
                {
                    case AsioSampleType.Int32LSB: ((int*)b)[i] = (int)(v * int.MaxValue); break;
                    case AsioSampleType.Float32LSB: ((float*)b)[i] = (float)v; break;
                    case AsioSampleType.Int16LSB: ((short*)b)[i] = (short)(v * short.MaxValue); break;
                    case AsioSampleType.Int24LSB: { int s = (int)(v * 8388607); b[i * 3] = (byte)s; b[i * 3 + 1] = (byte)(s >> 8); b[i * 3 + 2] = (byte)(s >> 16); break; }
                    default: ((int*)b)[i] = 0; break;
                }
            }
        }
        _phase = ph % (2 * Math.PI);
        if (_outputReady) _d.OutputReady();
    }

    // ---------------- NAudio AsioOut ----------------
    class Sine : ISampleProvider
    {
        public WaveFormat WaveFormat { get; }
        double _ph; readonly double _amp; int _lastCount = -1; bool _boosted; public static bool Mmcss;
        public Sine(int rate, double amp) { WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2); _amp = amp; }
        public int Read(float[] buf, int off, int count)
        {
            long t0 = Stopwatch.GetTimestamp();
            if (Mmcss && !_boosted)
            {
                _boosted = true; uint ix = 0;
                int before = GetThreadPriority(GetCurrentThread());
                IntPtr h = AvSetMmThreadCharacteristics("Pro Audio", ref ix);
                int err = Marshal.GetLastWin32Error();
                if (h != IntPtr.Zero) AvSetMmThreadPriority(h, 2);
                else Thread.CurrentThread.Priority = ThreadPriority.Highest; // ikePon v2.0.7 と同じ
                lock (_msgs) _msgs.Add($"mmcss handle={h} err={err} prio before={before} after={GetThreadPriority(GetCurrentThread())} class={GetPriorityClass(GetCurrentProcess())}");
            }
            double inc = 2 * Math.PI * 440 / WaveFormat.SampleRate;
            for (int i = 0; i < count; i += 2) { float v = (float)(_amp * Math.Sin(_ph)); _ph += inc; buf[off + i] = v; buf[off + i + 1] = v; }
            _ph %= 2 * Math.PI;
            if (count != _lastCount) { lock (_msgs) _msgs.Add($"Read count={count}"); _lastCount = count; }
            Record(2, 0, t0);
            return count;
        }
    }

    static void NA(string[] a)
    {
        double sec = double.Parse(a[1]); _amp = double.Parse(a[2]);
        string opts = a.Length > 3 ? a[3] : "";
        int rate = 48000; var rm = System.Text.RegularExpressions.Regex.Match(opts, @"rate=(\d+)"); if (rm.Success) rate = int.Parse(rm.Groups[1].Value);
        Sine.Mmcss = opts.Contains("mmcss");
        var o = new AsioOut(Drv);
        o.Init(new NAudio.Wave.SampleProviders.SampleToWaveProvider(new Sine(rate, _amp)));
        Console.WriteLine($"NAudio AsioOut rate={rate} frames={o.FramesPerBuffer} latency={o.PlaybackLatency}");
        o.Play();
        Wait(sec, opts);
        o.Stop(); o.Dispose();
        _rate = rate; _frames = 0;
        Report(sec);
    }

    // ---------------- wait / pump ----------------
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [DllImport("user32")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint r);
    [DllImport("user32")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("kernel32")] static extern int GetCurrentThreadId();
    [DllImport("avrt", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr AvSetMmThreadCharacteristics(string t, ref uint i);
    [DllImport("avrt")] static extern bool AvSetMmThreadPriority(IntPtr h, int p);
    [DllImport("kernel32")] static extern int GetThreadPriority(IntPtr h);
    [DllImport("kernel32")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32")] static extern uint GetPriorityClass(IntPtr h);
    [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
    [DllImport("winmm")] static extern int timeBeginPeriod(int p);

    static int _pumped;
    static void Wait(double sec, string opts)
    {
        timeBeginPeriod(1);
        bool pump = !opts.Contains("nopump"), busy = opts.Contains("busy");
        bool stopLoad = false; var loaders = new List<Thread>();
        if (opts.Contains("load"))
        {
            // 全コアを Highest 優先度のスレッドで埋める（WPF 描画・動画デコードの代わり）
            for (int i = 0; i < Environment.ProcessorCount; i++)
            {
                var t = new Thread(() => { double x = 0; while (!Volatile.Read(ref stopLoad)) x += Math.Sqrt(x + 1); }) { IsBackground = true, Priority = ThreadPriority.Highest };
                t.Start(); loaders.Add(t);
            }
            Console.WriteLine($"load threads={loaders.Count} (Highest)");
        }
        var sw = Stopwatch.StartNew(); long nextBusy = 200;
        while (sw.Elapsed.TotalSeconds < sec)
        {
            if (pump) while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1)) { _pumped++; TranslateMessage(ref m); DispatchMessage(ref m); }
            if (busy && sw.ElapsedMilliseconds > nextBusy) { var b = Stopwatch.StartNew(); while (b.ElapsedMilliseconds < 50) { } nextBusy += 200; }
            Thread.Sleep(1);
        }
        Volatile.Write(ref stopLoad, true); foreach (var t in loaders) t.Join();
        Console.WriteLine($"pump={pump} busy={busy} messagesDispatched={_pumped}");
    }

    static void Report(double sec)
    {
        int n = _n;
        double f = 1000.0 / Stopwatch.Frequency;
        int k0 = 0, k1 = 0, k2 = 0; var tids = new Dictionary<int, int>();
        for (int i = 0; i < n; i++) { if (_kind[i] == 0) k0++; else if (_kind[i] == 1) k1++; else k2++; tids[_tid[i]] = tids.GetValueOrDefault(_tid[i]) + 1; }
        Console.WriteLine($"callbacks total={n} bufferSwitch={k0} bufferSwitchTimeInfo={k1} naudioRead={k2}  ({n / sec:F1}/s, expected {(_frames > 0 ? _rate / _frames : 0):F1}/s)");
        Console.WriteLine("threads: " + string.Join(", ", tids.Select(kv => $"{kv.Key}{(kv.Key == GetCurrentThreadId() ? "(MAIN)" : "")}x{kv.Value}")));
        if (n > 2)
        {
            var gaps = new List<double>(); int sameIdx = 0;
            for (int i = 1; i < n; i++) { gaps.Add((_tBs[i] - _tBs[i - 1]) * f); if (_kind[i] != 2 && _idx[i] == _idx[i - 1]) sameIdx++; }
            gaps.Sort();
            double maxDur = 0; for (int i = 0; i < n; i++) maxDur = Math.Max(maxDur, _dur[i] * f);
            double exp = gaps[gaps.Count / 2]; int late = gaps.Count(g => g > exp * 1.5);
            Console.WriteLine($"late callbacks (>1.5x median)={late}");
            Console.WriteLine($"gap ms: min={gaps[0]:F2} p50={gaps[gaps.Count / 2]:F2} p99={gaps[(int)(gaps.Count * 0.99)]:F2} max={gaps[^1]:F2}  maxCallbackDur={maxDur:F3}ms  sameIndexTwice={sameIdx}");
            Console.WriteLine("first idx seq: " + string.Join("", Enumerable.Range(0, Math.Min(n, 40)).Select(i => _kind[i] == 2 ? "R" : _idx[i].ToString())));
            Console.WriteLine("first gaps ms: " + string.Join(" ", Enumerable.Range(1, Math.Min(n - 1, 20)).Select(i => ((_tBs[i] - _tBs[i - 1]) * f).ToString("F1"))));
        }
        if (_frames > 0 && n > 3)
        {
            var hist = new Dictionary<long, int>();
            for (int i = 2; i < n; i++) { long dd = _spos[i] - _spos[i - 1]; hist[dd] = hist.GetValueOrDefault(dd) + 1; }
            Console.WriteLine("samplePos step hist: " + string.Join(", ", hist.OrderByDescending(kv => kv.Value).Take(8).Select(kv => $"{kv.Key}x{kv.Value}")));
        }
        lock (_msgs) foreach (var m in _msgs.Distinct().Take(30)) Console.WriteLine("  " + m);
    }
}
