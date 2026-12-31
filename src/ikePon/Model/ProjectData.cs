using System.IO;
using System.Text.Json;

namespace ikePon.Model;

public class ProjectData
{
    public const int BankCount = 8;

    public string ProjectName { get; set; } = "新規プロジェクト";
    public BankData[] Banks { get; set; } = Enumerable.Range(0, BankCount)
        .Select(_ => new BankData())
        .ToArray();
    public int ActiveBankIndex { get; set; } = 0;

    // [faderIndex 0..3][memorySlot 0..3] (TALK=0, MOV/BGM=1, SE=2, MASTER=3)
    // jagged array で JSON シリアライズ可能にする
    public float?[][] FaderMemories { get; set; } =
        Enumerable.Range(0, 4).Select(_ => new float?[4]).ToArray();

    // [0] は TALK フェーダー（0.0〜1.27、既定 0）。MU・メモリは使わない
    public float[] FaderPositions { get; set; } = [0.0f, 1.0f, 1.0f, 1.0f];
    public bool[] FaderMutes { get; set; } = [false, false, false, false];

    // 0 = 旧レイアウト（MOVIE/BGM/SE/MASTER）、1 = TALK/MOV-BGM/SE/MASTER（v1.7.2〜）
    // JSON に項目が無い（旧バージョンで保存された）場合は Load() で 0 として扱う
    public int MixerLayout { get; set; } = 1;

    /// <summary>旧レイアウトのプロジェクトを現行レイアウトへ移行する（旧 MOVIE フェーダーは破棄し TALK=0）。</summary>
    public void MigrateMixerLayout()
    {
        if (MixerLayout >= 1) return;
        FaderPositions[0] = 0.0f;
        FaderMutes[0]     = false;
        FaderMemories[0]  = new float?[4];
        MixerLayout = 1;
    }

    private static readonly JsonSerializerOptions JsonOpts =
        new() { WriteIndented = true };

    /// <summary>保存する。.ikp と同じフォルダより下にあるファイルは、.ikp から見た場所（相対パス）で書く（v2.6.4〜。
    /// USB メモリなどへフォルダごと移してもドライブ名に関係なく開ける）。メモリ上の FilePath はフルパスのまま。</summary>
    public void Save(string path)
    {
        string full = Path.GetFullPath(path);
        string dir = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(dir);
        var saved = new List<(PadSettings pad, string abs)>();
        try
        {
            foreach (var bank in Banks)
                foreach (var pad in bank.Pads)
                {
                    string? rel = ToRelative(pad.FilePath, dir);
                    if (rel == null) continue;
                    saved.Add((pad, pad.FilePath!));
                    pad.FilePath = rel;
                }
            File.WriteAllText(full, JsonSerializer.Serialize(this, JsonOpts));
        }
        finally
        {
            foreach (var (pad, abs) in saved) pad.FilePath = abs;
        }
    }

    /// <summary>dir より下にあるファイルなら dir から見た場所を返す（それ以外・すでに相対なら null）。</summary>
    private static string? ToRelative(string? filePath, string dir)
    {
        if (string.IsNullOrEmpty(filePath) || !Path.IsPathFullyQualified(filePath)) return null;
        string rel = Path.GetRelativePath(dir, filePath);
        if (Path.IsPathRooted(rel) || rel == ".." || rel.StartsWith(".." + Path.DirectorySeparatorChar)) return null;
        return rel;
    }

    public static ProjectData? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            var data = JsonSerializer.Deserialize<ProjectData>(json);
            if (data == null) return null;
            using (var doc = JsonDocument.Parse(json))
            {
                if (!doc.RootElement.TryGetProperty(nameof(MixerLayout), out _))
                    data.MixerLayout = 0;
                // フェードアウトの初期値は v3.2.8 で ON にした。項目がない古いファイル（v2.1.1 以前）は OFF のまま読む
                if (doc.RootElement.TryGetProperty(nameof(Banks), out var banksEl) && banksEl.ValueKind == JsonValueKind.Array)
                {
                    int b = 0;
                    foreach (var bankEl in banksEl.EnumerateArray())
                    {
                        if (b >= data.Banks.Length) break;
                        if (bankEl.TryGetProperty(nameof(BankData.Pads), out var padsEl) && padsEl.ValueKind == JsonValueKind.Array)
                        {
                            int p = 0;
                            foreach (var padEl in padsEl.EnumerateArray())
                            {
                                if (p >= data.Banks[b].Pads.Length) break;
                                if (!padEl.TryGetProperty(nameof(PadSettings.FadeOut), out _))
                                    data.Banks[b].Pads[p].FadeOut = false;
                                p++;
                            }
                        }
                        b++;
                    }
                }
            }
            data.MigrateMixerLayout();
            string dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            foreach (var bank in data.Banks)
                foreach (var pad in bank.Pads)
                {
                    // 相対パス（v2.6.4〜）は .ikp のある場所から見た場所なので、フルパスに戻す
                    if (!string.IsNullOrEmpty(pad.FilePath) && !Path.IsPathFullyQualified(pad.FilePath))
                        pad.FilePath = Path.GetFullPath(Path.Combine(dir, pad.FilePath));
                    pad.NormalizeCategory(); // 旧版で MOV として保存された静止画パッドを PIC へ
                    pad.MigrateLegacyFade(); // v2.1.1 以前のフェードアウト・カットアウト設定を変換
                    pad.MigrateMovieStillFrame(); // v3.2.12 までの MOV の静止画を PIC に
                    if (string.IsNullOrEmpty(pad.FilePath)) pad.FadeOut = true; // 空きパッドは初期値の ON に（v3.2.8〜）
                }
            return data;
        }
        catch { return null; }
    }
}
