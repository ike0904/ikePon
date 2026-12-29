using System.Windows.Controls;

namespace ikePon.UI;

/// <summary>
/// メイン画面の右クリックメニューの一番下に「キャンセル」を付ける（v2.5.11〜）。
/// ESC は ALL CUT なので、閉じ方に迷う人のため。押しても何もせず閉じるだけ（詳細設定などのダイアログ側には付けない）。
/// </summary>
public static class MenuCancel
{
    public static void Add(ContextMenu cm)
    {
        cm.Items.Add(new Separator());
        cm.Items.Add(new MenuItem { Header = L.S("Str_Btn_Cancel") });
    }
}
