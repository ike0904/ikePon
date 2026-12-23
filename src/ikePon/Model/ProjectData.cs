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

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOpts));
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
                if (!doc.RootElement.TryGetProperty(nameof(MixerLayout), out _))
                    data.MixerLayout = 0;
            data.MigrateMixerLayout();
            foreach (var bank in data.Banks)
                foreach (var pad in bank.Pads)
                {
                    pad.NormalizeCategory(); // 旧版で MOV として保存された静止画パッドを PIC へ
                    pad.MigrateLegacyFade(); // v2.1.1 以前のフェードアウト・カットアウト設定を変換
                }
            return data;
        }
        catch { return null; }
    }
}
