using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ikePon.Model;

namespace ikePon.UI;

/// <summary>
/// 設定画面の位置を覚えて、次に開くときに同じ位置に出す（v3.2.2〜）。
/// 位置はモニターの作業領域の左上からのずれ（ピクセル）で覚え、いつもメインウィンドウがあるモニターに出す
/// （2 画面以上で DISPLAY の映像とかぶらないように）。はみ出す分はモニターの中に収める。
/// 初めて開くときは今までどおり親の真ん中（CenterOwner）。
/// </summary>
public static class DialogPlacement
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32 { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Rect32 rcMonitor, rcWork;
        public uint dwFlags;
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect32 r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr hMon, ref MonitorInfo mi);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>dlg を開く前に呼ぶ。key は画面ごとの名前（設定ファイルの DialogPositions のキー）。
    /// firstPlacement: 覚えた場所がないときの置き方（大きさが決まってから呼ぶ。null なら親の真ん中）</summary>
    public static void Attach(Window dlg, AppSettings settings, string key, Action<Window>? firstPlacement = null)
    {
        bool hasSaved = settings.DialogPositions.TryGetValue(key, out var saved);
        if (hasSaved || firstPlacement != null) dlg.WindowStartupLocation = WindowStartupLocation.Manual;

        dlg.SourceInitialized += (_, _) =>
        {
            if (hasSaved) MoveIntoMainMonitor(dlg, saved!.X, saved.Y);
        };
        // 大きさが決まってからもう一度、メインのモニターに収まっているか確かめる（真ん中に出したときも）
        dlg.ContentRendered += (_, _) =>
        {
            if (!hasSaved && firstPlacement != null) firstPlacement(dlg);
            KeepInMainMonitor(dlg);
        };

        dlg.Closing += (_, _) => Save(dlg, settings, key);
    }

    /// <summary>今の位置を覚える（閉じるとき。持ち主といっしょに閉じる窓は Closing が来ないので、持ち主の Closing から呼ぶ）</summary>
    public static void Save(Window dlg, AppSettings settings, string key)
    {
        var hwnd = new WindowInteropHelper(dlg).Handle;
        if (hwnd == IntPtr.Zero || !dlg.IsVisible || !GetWindowRect(hwnd, out var r)) return;
        if (GetWork(hwnd) is not { } work) return;
        settings.DialogPositions[key] = new DialogPosition { X = r.Left - work.Left, Y = r.Top - work.Top };
        settings.Save();
    }

    /// <summary>
    /// win を target（ダイアログ）に重ならないように、メインのモニターの中で右・左・下・上の順に 8px あけて置く（v3.2.18〜）。
    /// どこにも入らなければ右に置いて画面内に寄せる
    /// </summary>
    public static void PlaceBeside(Window win, Window target)
    {
        var hwnd = new WindowInteropHelper(win).Handle;
        var th   = new WindowInteropHelper(target).Handle;
        if (GetWork(MainHwnd()) is not { } work || !GetWindowRect(hwnd, out var r) || !GetWindowRect(th, out var t)) return;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        const int gap = 8;
        (int x, int y)[] cands =
        [
            (t.Right + gap, t.Top),
            (t.Left - gap - w, t.Top),
            (t.Left, t.Bottom + gap),
            (t.Left, t.Top - gap - h),
        ];
        var (x, y) = cands[0];
        foreach (var c in cands)
        {
            // 横に置くときは縦を、縦に置くときは横を画面内に寄せてから、入るか見る
            var (cx, cy) = c;
            if (c == cands[0] || c == cands[1]) cy = Math.Max(work.Top, Math.Min(cy, work.Bottom - h));
            else cx = Math.Max(work.Left, Math.Min(cx, work.Right - w));
            if (cx >= work.Left && cy >= work.Top && cx + w <= work.Right && cy + h <= work.Bottom) { (x, y) = (cx, cy); break; }
        }
        (x, y) = Clamp(x, y, w, h, work);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    private static IntPtr MainHwnd()
    {
        var main = Application.Current?.MainWindow;
        return main == null ? IntPtr.Zero : new WindowInteropHelper(main).Handle;
    }

    private static Rect32? GetWork(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref mi) ? mi.rcWork : null;
    }

    private static void MoveIntoMainMonitor(Window dlg, int offX, int offY)
    {
        var hwnd = new WindowInteropHelper(dlg).Handle;
        if (GetWork(MainHwnd()) is not { } work || !GetWindowRect(hwnd, out var r)) return;
        var (x, y) = Clamp(work.Left + offX, work.Top + offY, r.Right - r.Left, r.Bottom - r.Top, work);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    private static void KeepInMainMonitor(Window dlg)
    {
        var hwnd = new WindowInteropHelper(dlg).Handle;
        if (GetWork(MainHwnd()) is not { } work || !GetWindowRect(hwnd, out var r)) return;
        var (x, y) = Clamp(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, work);
        if (x != r.Left || y != r.Top)
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    // 作業領域に収める。収まらないほど大きいときは左上をそろえる
    private static (int x, int y) Clamp(int x, int y, int w, int h, Rect32 work)
    {
        x = Math.Max(work.Left, Math.Min(x, work.Right - w));
        y = Math.Max(work.Top,  Math.Min(y, work.Bottom - h));
        return (x, y);
    }
}
