namespace ikePon.Model;

public class BankData
{
    public const int PadCount = 16;

    public PadSettings[] Pads { get; set; } = Enumerable.Range(0, PadCount)
        .Select(_ => new PadSettings { Category = AudioCategory.BGM }) // 全部 BGM（v2.3.5〜。v2.3.4 までは下 2 段 SE）
        .ToArray();

    public string? BankLabel { get; set; }
    public string? BankBackgroundColor { get; set; }

    public BankData Clone()
    {
        var clone = new BankData { BankLabel = BankLabel, BankBackgroundColor = BankBackgroundColor };
        for (int i = 0; i < PadCount; i++)
            clone.Pads[i] = Pads[i].Clone();
        return clone;
    }
}
