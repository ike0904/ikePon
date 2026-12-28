using System.Windows.Input;

namespace ikePon.Controller;

/// <summary>
/// キーボードのキー → パッド/バンクインデックスへのマッピング。
/// JIS/US 配列は WPF の Key 列挙型が物理キーに依存しないため自動対応。
/// </summary>
public sealed class KeyboardMapper
{
    // パッドキー配置: 4×4 グリッド、左上から右下へ
    private static readonly Key[] PadKeys =
    [
        Key.D1, Key.D2, Key.D3, Key.D4,
        Key.Q,  Key.W,  Key.E,  Key.R,
        Key.A,  Key.S,  Key.D,  Key.F,
        Key.Z,  Key.X,  Key.C,  Key.V
    ];

    // バンクキー: キー → バンクインデックス（v2.5.2〜 バンクは横 4 × 縦 2。上段 A〜D = U I O P、下段 E〜H = J K L ;）
    // 「;」は JIS 配列では OemPlus、US 配列では Oem1 になるので両方を H にする
    //（JIS の「:」・US の「=」でも H になるが、ほかに使っていないキーなので問題ない）
    private static readonly Dictionary<Key, int> BankKeyMap = new()
    {
        { Key.U,       0 },  // A (上段 1)
        { Key.I,       1 },  // B (上段 2)
        { Key.O,       2 },  // C (上段 3)
        { Key.P,       3 },  // D (上段 4)
        { Key.J,       4 },  // E (下段 1)
        { Key.K,       5 },  // F (下段 2)
        { Key.L,       6 },  // G (下段 3)
        { Key.OemPlus, 7 },  // H (下段 4、JIS の ;)
        { Key.Oem1,    7 },  // H (下段 4、US の ;)
    };

    // パッドキーの表示ラベル
    public static readonly string[] PadLabels =
    [
        "1","2","3","4",
        "Q","W","E","R",
        "A","S","D","F",
        "Z","X","C","V"
    ];

    // バンクキーの表示ラベル（インデックス = バンク番号 A=0...H=7）
    public static readonly string[] BankLabels =
    [
        "U", "I", "O", "P",   // A, B, C, D
        "J", "K", "L", ";"    // E, F, G, H
    ];

    public int? GetPadIndex(Key key)
    {
        int idx = Array.IndexOf(PadKeys, key);
        return idx >= 0 ? idx : null;
    }

    public int? GetBankIndex(Key key) =>
        BankKeyMap.TryGetValue(key, out int idx) ? idx : null;

    public string GetPadLabel(int padIndex) =>
        padIndex >= 0 && padIndex < PadLabels.Length ? PadLabels[padIndex] : "";

    public string GetBankLabel(int bankIndex) =>
        bankIndex >= 0 && bankIndex < BankLabels.Length ? BankLabels[bankIndex] : "";
}
