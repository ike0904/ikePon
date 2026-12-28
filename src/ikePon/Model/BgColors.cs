namespace ikePon.Model;

/// <summary>パッド・バンクの背景色のパレット（詳細設定の色見本・O キー・キーバッジのクリックで共通、v2.5.1〜 ここにまとめた）。
/// 先頭は既定の色（保存値は null）。名前は Str_Color_0〜7。</summary>
public static class BgColors
{
    public static readonly string[] PadPalette =
    [
        "#3C3C3C",
        "#162744",
        "#143A14",
        "#3A1414",
        "#2A1040",
        "#3A2010",
        "#103A3A",
        "#2A3010",
    ];

    public static readonly string[] BankPalette =
    [
        "#303030",
        "#162744",
        "#143A14",
        "#3A1414",
        "#2A1040",
        "#3A2010",
        "#103A3A",
        "#2A3010",
    ];

    /// <summary>保存値（null = 既定）がパレットの何番目か。パレットにない色は -1。</summary>
    public static int IndexOf(string[] palette, string? color) =>
        Array.FindIndex(palette, c => c.Equals(color ?? palette[0], StringComparison.OrdinalIgnoreCase));

    /// <summary>dir（+1 / -1）だけ進めた色の保存値（既定の色は null）。パレットにない色からは先頭から数える。</summary>
    public static string? Step(string[] palette, string? color, int dir)
    {
        int cur = Math.Max(0, IndexOf(palette, color));
        int next = (cur + dir + palette.Length) % palette.Length;
        return next == 0 ? null : palette[next];
    }

    /// <summary>MIDI モニターの場所に出す説明（例：「背景色：緑（3/8）」）。</summary>
    public static string Describe(string[] palette, string? color)
    {
        int i = IndexOf(palette, color);
        string name = i >= 0 ? L.S($"Str_Color_{i}") : color ?? "";
        return i >= 0 ? L.F("Str_Hint_BgColor", name, i + 1, palette.Length) : L.F("Str_Hint_BgColorOther", name);
    }
}
