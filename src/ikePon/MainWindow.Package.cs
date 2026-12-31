using System.IO;
using System.Windows;
using ikePon.Model;

namespace ikePon;

/// <summary>
/// 素材ごとまとめて保存（v2.6.4〜）。USB メモリで別の PC へ持っていく用。
/// 指定したフォルダに「名前.ikp」と「Media\」（全バンクのパッドで使っているファイル）を作る。.ikp には相対パスで書く。
/// 今開いているプロジェクトは元のまま（コピー先には切り替えない）。
/// </summary>
public partial class MainWindow
{
    private const string PackageMediaFolder = "Media";
    private bool _packaging;

    private async void Menu_SavePackage(object sender, RoutedEventArgs e)
    {
        if (_packaging) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title           = L.S("Str_File_SavePackage"),
            Filter          = L.S("Str_File_FilterFolder"),
            FileName        = _project.ProjectName,
            OverwritePrompt = false,
            AddExtension    = false,
        };
        if (dlg.ShowDialog() != true) return;

        // 入れた名前をそのままフォルダ名に（「.」を含んでもよい。.ikp を付けて入れたときだけ外す）
        string name    = Path.GetFileName(dlg.FileName).TrimEnd('.');
        if (name.EndsWith(".ikp", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        string parent  = Path.GetDirectoryName(dlg.FileName)!;
        // 同じ名前のフォルダがすでにあると、ダイアログはその中へ入ってしまうので、二重にしない
        string root    = string.Equals(Path.GetFileName(parent), name, StringComparison.OrdinalIgnoreCase) ? parent : Path.Combine(parent, name);
        string media   = Path.Combine(root, PackageMediaFolder);
        string ikpPath = Path.Combine(root, name + ".ikp");

        // 使っているファイルを集める（同じファイルは 1 回だけ。Media の中では名前が重ならないようにする）
        SyncFadersToProject();
        var copy = System.Text.Json.JsonSerializer.Deserialize<ProjectData>(System.Text.Json.JsonSerializer.Serialize(_project))!;
        copy.ProjectName = name;
        var map     = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 元 → コピー先
        var used    = new HashSet<string>(StringComparer.OrdinalIgnoreCase);              // Media の中の名前
        var missing = new List<string>();
        var jobs    = new List<(string src, string dst, long size)>();
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // スライドショーのフォルダ（コピーしない）
        foreach (var bank in copy.Banks)
            foreach (var pad in bank.Pads)
            {
                if (string.IsNullOrEmpty(pad.FilePath)) continue;
                string src = Path.GetFullPath(pad.FilePath);
                // スライドショーのフォルダは大きくなりがちなのでコピーせず、元のフォルダのまま（v2.9.2〜）
                if (Directory.Exists(src)) { folders.Add(src); pad.FilePath = src; continue; }
                if (!map.TryGetValue(src, out string? dst))
                {
                    if (!File.Exists(src)) { if (!missing.Contains(src)) missing.Add(src); continue; }
                    dst = Path.Combine(media, UniqueName(Path.GetFileName(src), used));
                    map[src] = dst;
                    if (!SameFile(src, dst)) jobs.Add((src, dst, new FileInfo(src).Length));
                }
                pad.FilePath = dst;
            }

        long total = jobs.Sum(j => j.size);
        try
        {
            string? drive = Path.GetPathRoot(root);
            if (drive != null && !drive.StartsWith(@"\\"))
            {
                long free = new DriveInfo(drive).AvailableFreeSpace;
                if (free < total + (1 << 20))
                {
                    MessageBox.Show(L.F("Str_Msg_PackageNoSpace", FormatBytes(total), FormatBytes(free)),
                        "ikePon", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
        }
        catch { } // 空きが分からないときはそのまま進む（足りなければコピーの途中で止まる）

        // 文は行ごとにつなぐ（リソースの文字列の中の改行は、長いパスのあとで消えることがあるため）
        var lines = new List<string> { L.S("Str_Msg_PackageConfirm"), root, "", L.F("Str_Msg_PackageCount", map.Count, FormatBytes(total)) };
        if (map.Count > jobs.Count) lines.Add(L.F("Str_Msg_PackageSkip", map.Count - jobs.Count));
        if (folders.Count > 0) lines.Add(L.F("Str_Info_PackageFolderSkipped", folders.Count));
        if (missing.Count > 0)
        {
            lines.Add("");
            lines.Add(L.F("Str_Msg_PackageMissing", missing.Count));
            lines.AddRange(missing.Take(10).Select(m => "  " + Path.GetFileName(m)));
            if (missing.Count > 10) lines.Add("  …");
        }
        if (File.Exists(ikpPath)) { lines.Add(""); lines.Add(L.F("Str_Msg_PackageOverwrite", Path.GetFileName(ikpPath))); }
        lines.Add("");
        lines.Add(L.S("Str_Msg_PackageStay"));
        string msg = string.Join(Environment.NewLine, lines);
        // 確認と終わりの知らせは暗い色のダイアログ（v3.2.0〜。標準の MessageBox は白く浮いていた）
        if (UI.Dialogs.DarkMessageBox.Show(this, msg, "ikePon", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

        _packaging = true;
        Logger.Log($"[Package] start -> {root} files={map.Count} copy={jobs.Count} bytes={total} missing={missing.Count}");
        try
        {
            Directory.CreateDirectory(media);
            long done = 0;
            int lastPct = -1;
            var progress = new Progress<(int i, long bytes)>(p =>
            {
                int pct = total > 0 ? (int)(p.bytes * 100 / total) : 100;
                if (pct == lastPct) return;
                lastPct = pct;
                SetInfo2(L.F("Str_Info_PackageProgress", p.i, jobs.Count, pct));
            });
            IProgress<(int i, long bytes)> rep = progress;
            await Task.Run(() =>
            {
                var buf = new byte[1 << 20];
                for (int i = 0; i < jobs.Count; i++)
                {
                    var (src, dst, _) = jobs[i];
                    string tmp = dst + ".copying";
                    using (var fin = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var fout = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    {
                        int n;
                        while ((n = fin.Read(buf, 0, buf.Length)) > 0)
                        {
                            fout.Write(buf, 0, n);
                            done += n;
                            rep.Report((i + 1, done));
                        }
                    }
                    File.Move(tmp, dst, overwrite: true);
                    File.SetLastWriteTimeUtc(dst, File.GetLastWriteTimeUtc(src)); // 次にまとめ直すとき、同じファイルを飛ばせるように
                }
            });
            copy.Save(ikpPath);
            Logger.Log($"[Package] done {ikpPath}");
            SetInfo2(L.F("Str_Info_PackageDone", name));
            string doneMsg = string.Join(Environment.NewLine,
                L.S("Str_Msg_PackageDone"), root, "", L.S("Str_Msg_PackageStay"), "", L.S("Str_Msg_PackageOpenFolder"));
            if (UI.Dialogs.DarkMessageBox.Show(this, doneMsg, "ikePon", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{ikpPath}\"");
        }
        catch (Exception ex)
        {
            Logger.Log($"[Package] failed: {ex.Message}");
            SetInfo2("");
            MessageBox.Show(L.F("Str_Msg_SaveFailed", ex.Message), "ikePon", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { _packaging = false; }
    }

    /// <summary>Media の中で重ならない名前（ジングル.mp3 → ジングル (2).mp3）。</summary>
    private static string UniqueName(string fileName, HashSet<string> used)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName), ext = Path.GetExtension(fileName);
        string n = fileName;
        for (int k = 2; !used.Add(n); k++) n = $"{stem} ({k}){ext}";
        return n;
    }

    /// <summary>コピー先に同じファイル（同じ場所、または大きさと更新日時が同じ）がもうあるか。</summary>
    private static bool SameFile(string src, string dst)
    {
        if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase)) return true;
        if (!File.Exists(dst)) return false;
        var a = new FileInfo(src); var b = new FileInfo(dst);
        return a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc;
    }

    private static string FormatBytes(long b) =>
        b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : $"{b / (double)(1 << 20):0.0} MB";
}
