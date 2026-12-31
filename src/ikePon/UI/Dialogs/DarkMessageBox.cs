using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ikePon.UI.Dialogs;

/// <summary>
/// 設定画面と同じ暗い色のメッセージボックス（v3.2.0〜）。Windows 標準の MessageBox は背景が白く浮くため置き換える。
/// 使い方は MessageBox.Show と同じ（OK / OKCancel / YesNo）。Enter = OK・はい、Esc = キャンセル・いいえ、Y / N キーも使える
/// </summary>
public class DarkMessageBox : Window
{
    private MessageBoxResult _result;
    private readonly bool _single;  // OK だけのときは Esc でも閉じる

    private DarkMessageBox(string text, string caption, MessageBoxButton button, MessageBoxImage image)
    {
        Title = caption;
        _single = button == MessageBoxButton.OK;
        Width = 440;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.ToolWindow;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UseLayoutRounding = true;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));

        // 閉じるボタン（×）で閉じたときは、キャンセル・いいえと同じ
        _result = button switch
        {
            MessageBoxButton.YesNo    => MessageBoxResult.No,
            MessageBoxButton.OKCancel => MessageBoxResult.Cancel,
            _                         => MessageBoxResult.OK,
        };

        var root = new StackPanel { Margin = new Thickness(16) };

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var (glyph, color) = image switch
        {
            MessageBoxImage.Error    => ("", Color.FromRgb(0xFF, 0x55, 0x55)),
            MessageBoxImage.Warning  => ("", Color.FromRgb(0xFF, 0xC0, 0x40)),
            MessageBoxImage.Question => ("", Color.FromRgb(0x3A, 0x9F, 0xFF)),
            MessageBoxImage.Information => ("", Color.FromRgb(0x3A, 0x9F, 0xFF)),
            _ => ("", Colors.Transparent),
        };
        if (glyph != "")
        {
            body.Children.Add(new TextBlock
            {
                Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 24,
                Foreground = new SolidColorBrush(color), Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top,
            });
        }
        var msg = new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(msg, 1);
        body.Children.Add(msg);
        root.Children.Add(body);

        root.Children.Add(new Separator { Background = new SolidColorBrush(Color.FromRgb(0x38, 0x38, 0x38)), Margin = new Thickness(0, 14, 0, 12) });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        switch (button)
        {
            case MessageBoxButton.YesNo:
                buttons.Children.Add(MakeButton(L.S("Str_Btn_Yes"), MessageBoxResult.Yes, primary: true));
                buttons.Children.Add(MakeButton(L.S("Str_Btn_No"), MessageBoxResult.No, primary: false));
                break;
            case MessageBoxButton.OKCancel:
                buttons.Children.Add(MakeButton(L.S("Str_Btn_OK"), MessageBoxResult.OK, primary: true));
                buttons.Children.Add(MakeButton(L.S("Str_Btn_Cancel"), MessageBoxResult.Cancel, primary: false));
                break;
            default:
                buttons.Children.Add(MakeButton(L.S("Str_Btn_OK"), MessageBoxResult.OK, primary: true));
                break;
        }
        ((Button)buttons.Children[^1]).Margin = new Thickness(0);
        root.Children.Add(buttons);
        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            if (button != MessageBoxButton.YesNo) return;
            if (e.Key == Key.Y) { Close(MessageBoxResult.Yes); e.Handled = true; }
            else if (e.Key == Key.N) { Close(MessageBoxResult.No); e.Handled = true; }
        };
        Loaded += (_, _) => ((Button)buttons.Children[0]).Focus();
    }

    private Button MakeButton(string label, MessageBoxResult result, bool primary)
    {
        // 設定画面の OK / キャンセルと同じ見た目
        var b = new Button
        {
            Content = label, Width = 80, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(0, 4, 0, 4),
            Cursor = Cursors.Hand,
            Background  = new SolidColorBrush(primary ? Color.FromRgb(0x1C, 0x44, 0x6E) : Color.FromRgb(0x3C, 0x3C, 0x3C)),
            BorderBrush = new SolidColorBrush(primary ? Color.FromRgb(0x3A, 0x9F, 0xFF) : Color.FromRgb(0x55, 0x55, 0x55)),
            Foreground  = new SolidColorBrush(primary ? Colors.White : Color.FromRgb(0xCC, 0xCC, 0xCC)),
            IsDefault = primary,
            IsCancel = !primary || _single,
        };
        b.Click += (_, _) => Close(result);
        return b;
    }

    private void Close(MessageBoxResult result)
    {
        _result = result;
        Close();
    }

    /// <summary>MessageBox.Show の代わり。owner が null のときは今前に出ている ikePon の画面の上に出す</summary>
    public static MessageBoxResult Show(Window? owner, string text, string caption,
        MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
    {
        var dlg = new DarkMessageBox(text, caption, button, image);
        owner ??= Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w is not DarkMessageBox)
                  ?? Application.Current?.MainWindow;
        if (owner != null && owner.IsLoaded && owner != dlg) dlg.Owner = owner;
        else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.ShowDialog();
        return dlg._result;
    }

    public static MessageBoxResult Show(string text, string caption,
        MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
        => Show(null, text, caption, button, image);
}
