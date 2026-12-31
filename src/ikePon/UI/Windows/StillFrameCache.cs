using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.MediaFoundation;

namespace ikePon.UI.Windows;

/// <summary>
/// 「動画を静止画にする」パッドの止める位置のコマを、裏で先に画像にしておく（v3.2.14〜）。
/// 押したときは VLC で動画を開かずにこの画像を出すので、すぐ出る。撮れない（Media Foundation で開けない）動画は今までどおり VLC で出す。
/// 画像は JPEG に縮めて持つ（フル HD で 300 KB ほど）。使わなくなったもの（位置・回転・ファイルを変えた、パッドを消した、プロジェクトを閉じた）は Sync で消す
/// </summary>
public static class StillFrameCache
{
    private static readonly ConcurrentDictionary<string, byte[]> _jpegs = new();
    private static readonly ConcurrentDictionary<string, bool> _failed = new();
    private static volatile HashSet<string> _wanted = new();
    private static readonly ConcurrentQueue<(string key, string path, double sec, int rot)> _queue = new();
    private static readonly ConcurrentDictionary<string, bool> _queued = new();
    private static int _working; // 1 = 裏で撮っている

    public static string KeyOf(string path, double sec, int rotationDeg) =>
        $"{path.ToLowerInvariant()}|{Math.Round(sec, 2):F2}|{((rotationDeg % 360) + 360) % 360}";

    /// <summary>撮ってあればその画像（UI スレッドで呼ぶ）。なければ null</summary>
    public static BitmapSource? TryGet(string path, double sec, int rotationDeg) =>
        _jpegs.TryGetValue(KeyOf(path, sec, rotationDeg), out var jpeg) ? Decode(jpeg) : null;

    private static BitmapSource? Decode(byte[] jpeg)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption  = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(jpeg);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    /// <summary>
    /// 今いる静止画の一覧に合わせる: ないものは裏で撮り、いらなくなったものは消す（UI スレッドから 1 秒ごとに呼ぶ）
    /// </summary>
    public static void Sync(IEnumerable<(string path, double sec, int rot)> wanted)
    {
        var keys = new HashSet<string>();
        foreach (var (path, sec, rot) in wanted)
        {
            string key = KeyOf(path, sec, rot);
            if (!keys.Add(key)) continue;
            if (_jpegs.ContainsKey(key) || _failed.ContainsKey(key) || !_queued.TryAdd(key, true)) continue;
            _queue.Enqueue((key, path, Math.Round(sec, 2), rot));
        }
        _wanted = keys;
        foreach (var k in _jpegs.Keys) if (!keys.Contains(k)) _jpegs.TryRemove(k, out _);
        foreach (var k in _failed.Keys) if (!keys.Contains(k)) _failed.TryRemove(k, out _);
        if (!_queue.IsEmpty && Interlocked.CompareExchange(ref _working, 1, 0) == 0)
            Task.Run(Work);
    }

    // ------------------------------------------------------------------
    // インフォメーションの欄のプレビュー（v3.2.15〜）: WAVE に出している動画パッドの開始位置（静止画は止める位置）のコマ。
    // 小さく撮って持つ。頼まれるのはいつも最新の 1 つだけ（動かしている途中は、撮り終えるたびにその時点の位置を撮る＝間引き）
    // ------------------------------------------------------------------
    private const int PreviewWidth = 320;
    private const int MaxPreviews  = 40;
    private static readonly ConcurrentDictionary<string, byte[]> _previews = new();
    private static readonly ConcurrentQueue<string> _previewOrder = new(); // 古い順（MaxPreviews を超えたら古いものから消す）
    private static (string key, string path, double sec, int rot)? _previewReq;
    private static readonly object _previewLock = new();
    private static bool _previewWorking;

    /// <summary>プレビューの画像（撮ってあれば。静止画用に撮ったものも使う）。なければ null</summary>
    public static BitmapSource? TryGetPreview(string path, double sec, int rotationDeg)
    {
        string key = KeyOf(path, sec, rotationDeg);
        if (_previews.TryGetValue(key, out var p)) return Decode(p);
        return _jpegs.TryGetValue(key, out var j) ? Decode(j) : null;
    }

    /// <summary>撮れなかった位置か（プレビューを「なし」にする）</summary>
    public static bool PreviewFailed(string path, double sec, int rotationDeg) =>
        _failed.ContainsKey("p|" + KeyOf(path, sec, rotationDeg));

    /// <summary>プレビューを撮ってもらう（前の頼みは捨てて、これだけ）</summary>
    public static void RequestPreview(string path, double sec, int rotationDeg)
    {
        string key = KeyOf(path, sec, rotationDeg);
        lock (_previewLock)
        {
            _previewReq = (key, path, Math.Round(sec, 2), rotationDeg);
            if (_previewWorking) return;
            _previewWorking = true;
        }
        Task.Run(PreviewWork);
    }

    private static void PreviewWork()
    {
        while (true)
        {
            (string key, string path, double sec, int rot) req;
            lock (_previewLock)
            {
                if (_previewReq == null) { _previewWorking = false; return; }
                req = _previewReq.Value;
                _previewReq = null;
            }
            if (_previews.ContainsKey(req.key) || _jpegs.ContainsKey(req.key)) continue;
            long t0 = Environment.TickCount64;
            byte[]? jpeg = Capture(req.path, req.sec, req.rot, out string? err, PreviewWidth);
            if (jpeg == null)
            {
                _failed["p|" + req.key] = true;
                Logger.Log($"[StillFrame] preview failed {Path.GetFileName(req.path)} at {req.sec:F2}s: {err}");
                continue;
            }
            _previews[req.key] = jpeg;
            Logger.Log($"[StillFrame] preview {Path.GetFileName(req.path)} at {req.sec:F2}s {jpeg.Length / 1024}KB {Environment.TickCount64 - t0}ms");
            _previewOrder.Enqueue(req.key);
            while (_previewOrder.Count > MaxPreviews && _previewOrder.TryDequeue(out var old)) _previews.TryRemove(old, out _);
        }
    }

    // ------------------------------------------------------------------
    // パッドにマウスを乗せたときの小窓（v3.2.16〜）: 動画は最初の 1 分でいちばん派手なコマ、静止画はその画像（幅 640 の JPEG）。
    // ファイルごとに 1 回だけ撮る（裏で 1 つずつ。頼まれた新しいものから）
    // ------------------------------------------------------------------
    private const int HoverWidth   = 640;
    private const double HighlightRangeSec = 60;
    private const double HighlightStepSec  = 2;
    private static readonly ConcurrentDictionary<string, byte[]> _hover = new();
    private static readonly ConcurrentDictionary<string, bool> _hoverFailed = new();
    private static readonly ConcurrentStack<(string key, string path, int rot, bool image)> _hoverReq = new();
    private static int _hoverWorking;

    private static string HoverKey(string path, int rot) => $"{path.ToLowerInvariant()}|{((rot % 360) + 360) % 360}";

    /// <summary>小窓の画像（撮ってあれば）。動画なら派手なコマ、静止画ならその画像</summary>
    public static BitmapSource? TryGetHover(string path, int rotationDeg) =>
        _hover.TryGetValue(HoverKey(path, rotationDeg), out var j) ? Decode(j) : null;

    public static bool HoverFailed(string path, int rotationDeg) => _hoverFailed.ContainsKey(HoverKey(path, rotationDeg));

    public static bool HasHover(string path, int rotationDeg) => _hover.ContainsKey(HoverKey(path, rotationDeg));

    /// <summary>小窓の画像を撮ってもらう（撮ってある・撮れなかったものは何もしない）</summary>
    public static void RequestHover(string path, int rotationDeg, bool isImage)
    {
        string key = HoverKey(path, rotationDeg);
        if (_hover.ContainsKey(key) || _hoverFailed.ContainsKey(key)) return;
        _hoverReq.Push((key, path, rotationDeg, isImage));
        if (Interlocked.CompareExchange(ref _hoverWorking, 1, 0) == 0) Task.Run(HoverWork);
    }

    private static void HoverWork()
    {
        try
        {
            while (_hoverReq.TryPop(out var r))
            {
                if (_hover.ContainsKey(r.key) || _hoverFailed.ContainsKey(r.key)) continue;
                long t0 = Environment.TickCount64;
                string? err = null;
                byte[]? jpeg = r.image ? CaptureImage(r.path, r.rot, out err) : CaptureHighlight(r.path, r.rot, out err);
                if (jpeg == null)
                {
                    _hoverFailed[r.key] = true;
                    Logger.Log($"[StillFrame] hover failed {Path.GetFileName(r.path)}: {err}");
                    continue;
                }
                _hover[r.key] = jpeg;
                Logger.Log($"[StillFrame] hover {Path.GetFileName(r.path)} {jpeg.Length / 1024}KB {Environment.TickCount64 - t0}ms");
            }
        }
        finally
        {
            Interlocked.Exchange(ref _hoverWorking, 0);
            if (!_hoverReq.IsEmpty && Interlocked.CompareExchange(ref _hoverWorking, 1, 0) == 0) Task.Run(HoverWork);
        }
    }

    /// <summary>静止画ファイルを、写真の向き＋パッドの回転で幅 640 にして JPEG に</summary>
    private static byte[]? CaptureImage(string path, int rotationDeg, out string? error)
    {
        error = null;
        try
        {
            BitmapSource? bmp = OrientedImage.Load(path, rotationDeg);
            if (bmp == null) { error = "cannot load"; return null; }
            return Encode(Shrink(bmp, HoverWidth));
        }
        catch (Exception ex) { error = ex.Message; return null; }
    }

    /// <summary>
    /// 動画の最初の 1 分から 2 秒おきにコマを見て、いちばん派手なもの（色の濃さ＋細かさ。暗すぎるものは下げる）を選ぶ
    /// </summary>
    private static byte[]? CaptureHighlight(string path, int rotationDeg, out string? error)
    {
        error = null;
        Frame? best = null;
        double bestScore = double.MinValue;
        double dur = 0;
        try
        {
            using var r = FrameReader.Open(path);
            dur = r.DurationSec;
            double end = dur > 0 ? Math.Min(dur - 0.1, HighlightRangeSec) : HighlightRangeSec;
            for (double t = 0; t <= Math.Max(end, 0); t += HighlightStepSec)
            {
                var f = r.Read(t, exact: false); // その手前のキーフレームで見る（1 コマだけ読むので速い）
                if (f == null) break;
                double s = Score(f);
                if (s > bestScore) { bestScore = s; best = f; }
                if (f.EndOfStream) break;
            }
        }
        catch (Exception ex) { error = ex.Message; }
        if (best == null) { error ??= "no frame"; return null; }
        try
        {
            BitmapSource bmp = best.ToBitmap();
            int angle = (IkeSlideShow.VideoRotation.Read(path) + rotationDeg) % 360;
            if (angle != 0) bmp = new TransformedBitmap(bmp, new RotateTransform(angle));
            return Encode(Shrink(bmp, HoverWidth));
        }
        catch (Exception ex) { error = ex.Message; return null; }
    }

    /// <summary>派手さ: 色の濃さ（RGB の最大−最小）と細かさ（横に 8 px 離れた明るさの差）の平均。暗すぎ（平均の明るさ 40 未満）は下げる</summary>
    private static double Score(Frame f)
    {
        long chroma = 0, detail = 0, luma = 0, n = 0;
        int stepY = Math.Max(1, f.Height / 90), stepX = Math.Max(8, f.Width / 160);
        for (int y = f.CropY; y < f.CropY + f.CropH; y += stepY)
        {
            int row = y * f.Stride;
            int prevL = -1;
            for (int x = f.CropX; x < f.CropX + f.CropW; x += stepX)
            {
                int i = row + x * 4;
                int b = f.Pixels[i], g = f.Pixels[i + 1], rr = f.Pixels[i + 2];
                int mx = Math.Max(rr, Math.Max(g, b)), mn = Math.Min(rr, Math.Min(g, b));
                int l = (rr * 3 + g * 6 + b) / 10;
                chroma += mx - mn;
                if (prevL >= 0) detail += Math.Abs(l - prevL);
                prevL = l;
                luma += l;
                n++;
            }
        }
        if (n == 0) return double.MinValue;
        double c = (double)chroma / n, d = (double)detail / n, lm = (double)luma / n;
        double s = c + d * 1.5;
        if (lm < 40) s -= (40 - lm) * 3;
        if (lm > 235) s -= (lm - 235) * 3; // 真っ白も下げる
        return s;
    }

    private static BitmapSource Shrink(BitmapSource bmp, int maxWidth)
    {
        if (bmp.PixelWidth <= maxWidth) return bmp;
        double s = (double)maxWidth / bmp.PixelWidth;
        return new TransformedBitmap(bmp, new ScaleTransform(s, s));
    }

    private static byte[] Encode(BitmapSource bmp)
    {
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>取り出した 1 コマ（BGR32。上から順）</summary>
    private sealed class Frame
    {
        public required byte[] Pixels;
        public int Width, Height, Stride, CropX, CropY, CropW, CropH;
        public bool EndOfStream;
        public BitmapSource ToBitmap()
        {
            var full = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr32, null, Pixels, Stride);
            return CropW == Width && CropH == Height ? full
                : new CroppedBitmap(full, new System.Windows.Int32Rect(CropX, CropY, CropW, CropH));
        }
    }

    /// <summary>Media Foundation のソースリーダーで、好きな位置のコマを順に取り出す</summary>
    private sealed class FrameReader : IDisposable
    {
        private IMFSourceReader _reader = null!;
        private int _w, _h, _stride, _cx, _cy, _cw, _ch;
        public double DurationSec { get; private set; }

        public static FrameReader Open(string path)
        {
            var fr = new FrameReader();
            IMFAttributes? attr = null;
            IMFMediaType? want = null, cur = null;
            try
            {
                MediaFoundationApi.Startup();
                attr = MediaFoundationApi.CreateAttributes(1);
                attr.SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING, 1);
                MediaFoundationInterop.MFCreateSourceReaderFromURL(path, attr, out fr._reader);
                fr._reader.SetStreamSelection(AllStreams, false);
                fr._reader.SetStreamSelection(FirstVideoStream, true);
                want = MediaFoundationApi.CreateMediaType();
                want.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
                want.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32);
                fr._reader.SetCurrentMediaType(FirstVideoStream, IntPtr.Zero, want);
                fr._reader.GetCurrentMediaType(FirstVideoStream, out cur);
                (fr._w, fr._h, fr._stride, fr._cx, fr._cy, fr._cw, fr._ch) = FrameGeometry(cur);
                fr.DurationSec = ReadDuration(fr._reader);
                return fr;
            }
            catch
            {
                fr.Dispose();
                throw;
            }
            finally
            {
                if (cur  != null) Marshal.ReleaseComObject(cur);
                if (want != null) Marshal.ReleaseComObject(want);
                if (attr != null) Marshal.ReleaseComObject(attr);
            }
        }

        /// <summary>sec を含むコマ（最後まで来たら最後のコマ）。exact でなければ、sec の手前のキーフレーム（移動して最初のコマ）。読めなければ null</summary>
        public Frame? Read(double sec, bool exact = true)
        {
            long target = (long)(sec * 10_000_000);
            Seek(_reader, target);
            IMFSample? last = null;
            bool eos = false;
            try
            {
                for (int n = 0; n < MaxSamples; n++)
                {
                    _reader.ReadSample(FirstVideoStream, 0, out _, out var flags, out ulong ts, out IMFSample? sample);
                    if (sample != null)
                    {
                        if (last != null) Marshal.ReleaseComObject(last);
                        last = sample;
                        long d = 0;
                        try { sample.GetSampleDuration(out d); } catch { }
                        if (!exact || (long)ts + Math.Max(d, 1) > target) break;
                    }
                    if ((flags & (MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ENDOFSTREAM | MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ERROR)) != 0) { eos = true; break; }
                }
                if (last == null) return null;
                return new Frame
                {
                    Pixels = CopyFrame(last, _stride, _h), Width = _w, Height = _h, Stride = Math.Abs(_stride),
                    CropX = _cx, CropY = _cy, CropW = _cw, CropH = _ch, EndOfStream = eos,
                };
            }
            finally { if (last != null) Marshal.ReleaseComObject(last); }
        }

        public void Dispose()
        {
            if (_reader != null) { Marshal.ReleaseComObject(_reader); _reader = null!; }
        }
    }

    private static readonly Guid MF_PD_DURATION = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
    private const int MediaSourceStream = unchecked((int)0xFFFFFFFF);

    private static double ReadDuration(IMFSourceReader reader)
    {
        IntPtr pv = Marshal.AllocCoTaskMem(24);
        try
        {
            for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
            if (reader.GetPresentationAttribute(MediaSourceStream, MF_PD_DURATION, pv) < 0) return 0;
            return Marshal.ReadInt64(pv, 8) / 10_000_000.0;
        }
        catch { return 0; }
        finally { PropVariantClear(pv); Marshal.FreeCoTaskMem(pv); }
    }

    private static void Seek(IMFSourceReader reader, long target)
    {
        IntPtr pv = Marshal.AllocCoTaskMem(24);
        try
        {
            for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
            Marshal.WriteInt16(pv, (short)VT_I8);
            Marshal.WriteInt64(pv, 8, Math.Max(target, 0));
            reader.SetCurrentPosition(Guid.Empty, pv); // 手前のキーフレームへ
        }
        finally { PropVariantClear(pv); Marshal.FreeCoTaskMem(pv); }
    }

    /// <summary>コマの大きさ・stride・見える範囲（1080p の H.264 は 1088 行で来ることがある）</summary>
    private static (int w, int h, int stride, int cx, int cy, int cw, int ch) FrameGeometry(IMFMediaType cur)
    {
        cur.GetUINT64(MF_MT_FRAME_SIZE, out long frameSize);
        int w = (int)(frameSize >> 32), h = (int)(frameSize & 0xFFFFFFFF);
        if (w <= 0 || h <= 0) throw new InvalidOperationException("no frame size");
        int stride = w * 4;
        try { cur.GetUINT32(MF_MT_DEFAULT_STRIDE, out stride); } catch { }
        int cx = 0, cy = 0, cw = w, ch = h;
        try
        {
            var area = new byte[16];
            cur.GetBlob(MF_MT_MINIMUM_DISPLAY_APERTURE, area, 16, out int got);
            if (got >= 16)
            {
                int ox = BitConverter.ToInt16(area, 2), oy = BitConverter.ToInt16(area, 6);
                int ax = BitConverter.ToInt32(area, 8), ay = BitConverter.ToInt32(area, 12);
                if (ax > 0 && ay > 0 && ox + ax <= w && oy + ay <= h) { cx = ox; cy = oy; cw = ax; ch = ay; }
            }
        }
        catch { }
        return (w, h, stride, cx, cy, cw, ch);
    }

    private static void Work()
    {
        try
        {
            while (_queue.TryDequeue(out var item))
            {
                if (!_wanted.Contains(item.key)) { _queued.TryRemove(item.key, out _); continue; } // 撮る前にいらなくなった（止める位置をドラッグ中など）
                long t0 = Environment.TickCount64;
                byte[]? jpeg = Capture(item.path, item.sec, item.rot, out string? err);
                if (jpeg != null && _wanted.Contains(item.key))
                {
                    _jpegs[item.key] = jpeg;
                    Logger.Log($"[StillFrame] captured {Path.GetFileName(item.path)} at {item.sec:F2}s rot={item.rot} {jpeg.Length / 1024}KB {Environment.TickCount64 - t0}ms");
                }
                else if (jpeg == null)
                {
                    _failed[item.key] = true; // 撮れない動画は VLC で出す（何度も試さない）
                    Logger.Log($"[StillFrame] capture failed {Path.GetFileName(item.path)} at {item.sec:F2}s: {err}");
                }
                _queued.TryRemove(item.key, out _); // 撮り終えてから外す（撮っている間に同じものを積まないように）
            }
        }
        finally
        {
            Interlocked.Exchange(ref _working, 0);
            if (!_queue.IsEmpty && Interlocked.CompareExchange(ref _working, 1, 0) == 0) Task.Run(Work);
        }
    }

    // ------------------------------------------------------------------
    // Media Foundation のソースリーダーで、指定位置のコマを RGB32 で取り出す
    // ------------------------------------------------------------------
    private static readonly Guid MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING = new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d");
    private static readonly Guid MF_MT_MAJOR_TYPE   = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid MF_MT_SUBTYPE      = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid MF_MT_FRAME_SIZE   = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid MF_MT_DEFAULT_STRIDE = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    private static readonly Guid MF_MT_MINIMUM_DISPLAY_APERTURE = new("d7388766-18fe-48c6-a177-ee894867c8c4");
    private static readonly Guid MFMediaType_Video  = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid MFVideoFormat_RGB32 = new("00000016-0000-0010-8000-00aa00389b71");
    private const int FirstVideoStream = unchecked((int)0xFFFFFFFC);
    private const int AllStreams       = unchecked((int)0xFFFFFFFE);
    private const ushort VT_I8 = 20;
    private const int MaxSamples = 3000; // キーフレームから止める位置まで読み進める上限（これを超えたらあきらめて VLC で出す）

    [DllImport("ole32.dll")] private static extern int PropVariantClear(IntPtr pvar);

    /// <param name="maxWidth">0 より大きければ、この幅まで縮める（プレビュー）</param>
    private static byte[]? Capture(string path, double sec, int rotationDeg, out string? error, int maxWidth = 0)
    {
        error = null;
        IMFSourceReader? reader = null;
        IMFAttributes? attr = null;
        IMFMediaType? want = null, cur = null;
        try
        {
            MediaFoundationApi.Startup();
            attr = MediaFoundationApi.CreateAttributes(1);
            attr.SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING, 1); // YUV → RGB32 の変換をソースリーダーにさせる
            MediaFoundationInterop.MFCreateSourceReaderFromURL(path, attr, out reader);
            reader.SetStreamSelection(AllStreams, false);
            reader.SetStreamSelection(FirstVideoStream, true);
            want = MediaFoundationApi.CreateMediaType();
            want.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
            want.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32);
            reader.SetCurrentMediaType(FirstVideoStream, IntPtr.Zero, want);
            reader.GetCurrentMediaType(FirstVideoStream, out cur);
            cur.GetUINT64(MF_MT_FRAME_SIZE, out long frameSize);
            int w = (int)(frameSize >> 32), h = (int)(frameSize & 0xFFFFFFFF);
            if (w <= 0 || h <= 0) { error = "no frame size"; return null; }
            int stride = w * 4;
            try { cur.GetUINT32(MF_MT_DEFAULT_STRIDE, out stride); } catch { }

            // 見える範囲（1080p の H.264 は 1088 行で来ることがある）
            int cropX = 0, cropY = 0, cropW = w, cropH = h;
            try
            {
                var area = new byte[16];
                cur.GetBlob(MF_MT_MINIMUM_DISPLAY_APERTURE, area, 16, out int got);
                if (got >= 16)
                {
                    int ox = BitConverter.ToInt16(area, 2), oy = BitConverter.ToInt16(area, 6); // MFOffset の整数部
                    int cx = BitConverter.ToInt32(area, 8), cy = BitConverter.ToInt32(area, 12);
                    if (cx > 0 && cy > 0 && ox + cx <= w && oy + cy <= h) { cropX = ox; cropY = oy; cropW = cx; cropH = cy; }
                }
            }
            catch { }

            long target = (long)(sec * 10_000_000);
            if (target > 0)
            {
                IntPtr pv = Marshal.AllocCoTaskMem(24);
                try
                {
                    for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                    Marshal.WriteInt16(pv, (short)VT_I8);
                    Marshal.WriteInt64(pv, 8, target);
                    reader.SetCurrentPosition(Guid.Empty, pv); // 手前のキーフレームへ
                }
                finally { PropVariantClear(pv); Marshal.FreeCoTaskMem(pv); }
            }

            // 止める位置を含むコマまで読み進める（最後まで来たら、最後に読めたコマ）
            IMFSample? last = null;
            byte[]? pixels = null;
            try
            {
                for (int n = 0; ; n++)
                {
                    if (n >= MaxSamples) { error = "too many frames to the position"; return null; }
                    reader.ReadSample(FirstVideoStream, 0, out _, out var flags, out ulong ts, out IMFSample? sample);
                    if (sample != null)
                    {
                        if (last != null) Marshal.ReleaseComObject(last);
                        last = sample;
                        long dur = 0;
                        try { sample.GetSampleDuration(out dur); } catch { }
                        if ((long)ts + Math.Max(dur, 1) > target) break;
                    }
                    if ((flags & (MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ENDOFSTREAM | MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ERROR)) != 0) break;
                }
                if (last != null) pixels = CopyFrame(last, stride, h);
            }
            finally { if (last != null) Marshal.ReleaseComObject(last); }
            if (pixels == null) { error = "no frame"; return null; }

            int absStride = Math.Abs(stride);
            var full = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, absStride);
            BitmapSource bmp = cropW == w && cropH == h ? full : new CroppedBitmap(full, new System.Windows.Int32Rect(cropX, cropY, cropW, cropH));
            // 動画に入っている回転（iPhone の縦動画など。VLC も従う）＋パッドの回転
            int angle = (IkeSlideShow.VideoRotation.Read(path) + rotationDeg) % 360;
            if (angle != 0) bmp = new TransformedBitmap(bmp, new RotateTransform(angle));
            if (maxWidth > 0 && bmp.PixelWidth > maxWidth)
            {
                double s = (double)maxWidth / bmp.PixelWidth;
                bmp = new TransformedBitmap(bmp, new ScaleTransform(s, s));
            }
            var enc = new JpegBitmapEncoder { QualityLevel = 92 };
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
        finally
        {
            if (cur    != null) Marshal.ReleaseComObject(cur);
            if (want   != null) Marshal.ReleaseComObject(want);
            if (reader != null) Marshal.ReleaseComObject(reader);
            if (attr   != null) Marshal.ReleaseComObject(attr);
        }
    }

    /// <summary>コマを上から順の BGR32 の並びにして取り出す（stride が負なら下から順に入っている）</summary>
    private static byte[] CopyFrame(IMFSample sample, int stride, int h)
    {
        sample.ConvertToContiguousBuffer(out IMFMediaBuffer buf);
        try
        {
            buf.Lock(out IntPtr p, out _, out int len);
            try
            {
                int abs = Math.Abs(stride);
                var dst = new byte[abs * h];
                if (stride >= 0) Marshal.Copy(p, dst, 0, Math.Min(len, dst.Length));
                else
                    for (int y = 0; y < h; y++)
                        Marshal.Copy(p + (h - 1 - y) * abs, dst, y * abs, abs);
                return dst;
            }
            finally { buf.Unlock(); }
        }
        finally { Marshal.ReleaseComObject(buf); }
    }
}
