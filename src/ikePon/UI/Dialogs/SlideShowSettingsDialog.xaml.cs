using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ikePon.Model;
using IkeSlideShow;

namespace ikePon.UI.Dialogs;

/// <summary>スライドショー設定（v2.9.2〜）。全体設定の「スライドショー 設定...」から開く</summary>
public partial class SlideShowSettingsDialog : Window
{
    /// <summary>OK で閉じたときの設定</summary>
    public SlideShowSettings Result { get; private set; }

    private bool _downloading;

    // マウスドラッグ状態（全体設定と同じ操作）
    private TextBox? _dragBox;
    private double _dragStartY;
    private double _dragStartVal;
    private bool _isDragging;

    public SlideShowSettingsDialog(SlideShowSettings settings)
    {
        Result = settings.Clone();
        InitializeComponent();
        TbSeconds.Text            = settings.DisplaySeconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        TbMotion.Text             = settings.MotionStrength.ToString();
        RbShuffle.IsChecked       = settings.Shuffle;
        RbNameOrder.IsChecked     = !settings.Shuffle;
        RbVideoFull.IsChecked     = settings.VideoFullLength;
        RbVideoSeconds.IsChecked  = !settings.VideoFullLength;
        RbResume.IsChecked        = settings.Resume;
        RbRestart.IsChecked       = !settings.Resume;
        CkSubfolders.IsChecked    = settings.IncludeSubfolders;
        CkRotate.IsChecked        = settings.AutoRotate;
        // モデルが無いときはオフで開く（オンにしたらダウンロードする）
        CkAi.IsChecked            = settings.AutoRotateAi && OrientationModel.IsAvailable;
        UpdateAiEnabled();
        UpdateAiStatus();
    }

    /// <summary>追加ダウンロードの注意書きは、モデルがまだ無いときだけ出す（イケスライドショーで落としてあれば出さない）</summary>
    private void UpdateAiStatus()
    {
        if (_downloading) return;
        TxtAiStatus.Text = L.S("Str_SlideShow_AiHint");
        TxtAiStatus.Visibility = OrientationModel.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CkRotate_Changed(object sender, RoutedEventArgs e) => UpdateAiEnabled();

    /// <summary>AI モデルは自動回転がオンのときだけ選べる</summary>
    private void UpdateAiEnabled()
    {
        if (CkAi == null || TxtAi == null) return;
        bool on = CkRotate.IsChecked == true && !_downloading;
        CkAi.IsEnabled = on;
        TxtAi.Opacity  = CkRotate.IsChecked == true ? 1.0 : 0.4;
    }

    /// <summary>AI モデルを初めて使うときは確認してからダウンロードする。いいえ・失敗ならチェックを外す（イケスライドショーと同じ）</summary>
    private async void CkAi_Checked(object sender, RoutedEventArgs e)
    {
        if (OrientationModel.IsAvailable || _downloading) return;
        if (MessageBox.Show(this, L.S("Str_SlideShow_AiConfirm"), "ikePon", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            CkAi.IsChecked = false;
            return;
        }
        _downloading = true;
        UpdateAiEnabled();
        BtnOk.IsEnabled = false;
        var progress = new Progress<double>(p => TxtAiStatus.Text = L.F("Str_SlideShow_AiDownloading", p.ToString("P0")));
        try
        {
            await OrientationModel.DownloadAsync(progress, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Logger.Log("[SlideShow] Failed to download orientation model: " + ex.Message);
            CkAi.IsChecked = false;
            MessageBox.Show(this, L.S("Str_SlideShow_AiFailed"), "ikePon", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _downloading = false;
            BtnOk.IsEnabled = true;
            UpdateAiEnabled();
            UpdateAiStatus();
        }
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        CommitBox(TbSeconds);
        CommitBox(TbMotion);
        Result = new SlideShowSettings
        {
            DisplaySeconds    = GetBoxCurrentValue(TbSeconds, true),
            MotionStrength    = (int)GetBoxCurrentValue(TbMotion, false),
            Shuffle           = RbShuffle.IsChecked == true,
            VideoFullLength   = RbVideoFull.IsChecked == true,
            Resume            = RbResume.IsChecked == true,
            IncludeSubfolders = CkSubfolders.IsChecked == true,
            AutoRotate        = CkRotate.IsChecked == true,
            AutoRotateAi      = CkAi.IsChecked == true,
        };
        DialogResult = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Mouse.Captured is TextBox) Mouse.Capture(null);
        if (e.OriginalSource is TextBox tb) { tb.Focus(); return; }
        Keyboard.ClearFocus();
    }

    // ──────────────────────────── 数値ボックス（全体設定と同じ操作） ────────────────────────────

    private (double min, double max, bool isFloat) GetBoxParams(TextBox tb) =>
        tb == TbSeconds ? (2.0, 60.0, true) : (0.0, 10.0, false);

    private static double GetBoxCurrentValue(TextBox tb, bool isFloat)
    {
        if (isFloat)
            return double.TryParse(tb.Text.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double f) ? f : 0.0;
        return int.TryParse(tb.Text.Trim(), out int i) ? i : 0.0;
    }

    private static void SetBoxValue(TextBox tb, bool isFloat, double value) =>
        tb.Text = isFloat
            ? value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
            : ((int)Math.Round(value)).ToString();

    private void CommitBox(TextBox tb)
    {
        var (min, max, isFloat) = GetBoxParams(tb);
        SetBoxValue(tb, isFloat, Math.Clamp(GetBoxCurrentValue(tb, isFloat), min, max));
    }

    private void NumericBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Return or Key.Enter)) return;
        if (sender is TextBox tb)
        {
            CommitBox(tb);
            // 入力欄の Enter は値を確定して OK ボタンへ（もう一度 Enter で OK、Esc でキャンセル。v2.9.6〜）
            BtnOk.Focus();
        }
        e.Handled = true;
    }

    private void NumericBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) CommitBox(tb);
    }

    private void NumericBox_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb || e.LeftButton != MouseButtonState.Pressed) return;
        var (_, _, isFloat) = GetBoxParams(tb);
        _dragBox      = tb;
        _dragStartY   = e.GetPosition(this).Y;
        _dragStartVal = GetBoxCurrentValue(tb, isFloat);
        _isDragging   = false;
    }

    private void NumericBox_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragBox == null || sender is not TextBox tb || tb != _dragBox) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _dragBox = null; return; }
        double deltaY = _dragStartY - e.GetPosition(this).Y; // 上→増加
        if (Math.Abs(deltaY) < 3) return;
        _isDragging = true;
        var (min, max, isFloat) = GetBoxParams(tb);
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        double stepSize = isFloat ? (shift ? 5.0 : 1.0) : 1.0;
        SetBoxValue(tb, isFloat, Math.Clamp(_dragStartVal + (int)(deltaY / 5.0) * stepSize, min, max));
        e.Handled = true;
    }

    private void NumericBox_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            // MouseUp を止めると入力欄がマウスをつかんだままになり、次のクリック（OK など）が 1 回空振りするので離す（v2.9.6〜）
            Mouse.Capture(null);
            e.Handled = true;
        }
        _dragBox    = null;
        _isDragging = false;
    }

    private void NumericBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not TextBox tb) return;
        var (min, max, isFloat) = GetBoxParams(tb);
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        double stepSize = isFloat ? (shift ? 5.0 : 1.0) : 1.0;
        SetBoxValue(tb, isFloat, Math.Clamp(GetBoxCurrentValue(tb, isFloat) + (e.Delta > 0 ? stepSize : -stepSize), min, max));
        e.Handled = true;
    }
}
