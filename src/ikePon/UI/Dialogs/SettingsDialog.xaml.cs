using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ikePon.Controller;
using ikePon.Model;

namespace ikePon.UI.Dialogs;

public partial class SettingsDialog : Window
{
    private readonly AppSettings _settings;
    private SlideShowSettings _slideShow;   // OK まで AppSettings には書かない

    // マウスドラッグ状態
    private TextBox? _dragBox;
    private double _dragStartY;
    private double _dragStartVal;
    private bool _isDragging;

    public SettingsDialog(AppSettings settings)
    {
        _settings = settings;
        _slideShow = settings.SlideShow.Clone();
        InitializeComponent();
        TxtSlideShowSummary.Text = _slideShow.Summary();
        CkPaSeparate.IsChecked = settings.PaSeparateMode;
        CkHoverPreview.IsChecked = settings.PadHoverPreview;
        TbFadeIn.Text = settings.FadeInDuration.ToString("F1");
        CkStandbyFadeIn.IsChecked = settings.StandbyFadeIn;
        CkStandbyFadeOut.IsChecked = settings.StandbyFadeOut;
        TbLongFade.Text  = settings.LongFadeDuration.ToString("F1");
        TbInterlock.Text = settings.InterLockMs.ToString();
        TbPreload.Text   = settings.PreloadThresholdSeconds.ToString();

        // 出力ドライバ（v3.2.9〜）: 先頭 = WASAPI、以降 = ASIO ドライバ
        CbAudioDriver.Items.Add(L.S("Str_Dlg_Settings_AudioDriverWasapi"));
        foreach (var name in ikePon.Audio.AudioEngine.GetAsioDriverNames())
            CbAudioDriver.Items.Add("ASIO: " + name);
        int drvIdx = string.IsNullOrEmpty(settings.AudioOutputDriver) ? 0
            : CbAudioDriver.Items.IndexOf("ASIO: " + settings.AudioOutputDriver);
        if (drvIdx < 0)
        {
            // 保存済みの ASIO ドライバが見つからない（アンインストールなど）: 名前だけ出して残す
            CbAudioDriver.Items.Add("ASIO: " + settings.AudioOutputDriver);
            drvIdx = CbAudioDriver.Items.Count - 1;
        }
        CbAudioDriver.SelectedIndex = drvIdx;

        TbMovieStandby.Text = settings.MovieStandbyImagePath ?? "";
        CbStandbyRotation.SelectedIndex = PadSettings.NormalizeRotation(settings.StandbyRotationDeg) / 90;
        UpdateStandbyRotationState();

        // MIDIデバイス一覧を列挙
        CbMidiDevice.Items.Add(L.S("Str_Dlg_Settings_MidiNone"));
        foreach (var name in MidiController.GetDeviceNames())
            CbMidiDevice.Items.Add(name);
        // 保存済みデバイスを選択
        int midiIdx = CbMidiDevice.Items.Cast<string>()
            .ToList().IndexOf(settings.SelectedMidiDeviceName);
        CbMidiDevice.SelectedIndex = midiIdx >= 0 ? midiIdx : 0;
        CbMidiMode.SelectedIndex   = (int)settings.MidiInputMode;  // 0=パッド, 1=キーボード, 2=キーボード（シンプル）
        CbMidiOctave.SelectedIndex = Math.Clamp(settings.MidiOctaveOffset, -2, 2) + 2;
        UpdateMidiOctaveEnabled();


        SetResetMenu(TbFadeIn,        "1.0");
        SetResetMenu(TbLongFade,      "2.0");
        SetResetMenu(TbInterlock,     "100");
        SetResetMenu(TbPreload,       "10");
        SetResetMenu(TbMovieStandby,  "");
        TbMovieStandby.TextChanged += (_, _) => UpdateStandbyRotationState(); // 右クリックの「初期値に戻す」で空にしたときも
    }

    private static void SetResetMenu(TextBox tb, string defaultValue)
    {
        var cm   = new ContextMenu();
        var item = new MenuItem { Header = L.S("Str_Btn_ResetDefault") };
        item.Click += (_, _) => tb.Text = defaultValue;
        cm.Items.Add(item);
        tb.ContextMenu = cm;
    }

    private void TbMovieStandby_PreviewDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void TbMovieStandby_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        // フォルダならスライドショー（v2.9.2〜）。動画なら音なしでループ（v3.2.12〜）
        string? file = files.FirstOrDefault(Directory.Exists)
                    ?? files.FirstOrDefault(f => PadSettings.IsImagePath(f) || PadSettings.IsVideoPath(f));
        if (file == null) return;
        // 別の画像にしたら回転は 0 から（パッドにファイルを入れたときと同じ）
        if (!string.Equals(TbMovieStandby.Text, file, StringComparison.OrdinalIgnoreCase)) CbStandbyRotation.SelectedIndex = 0;
        TbMovieStandby.Text = file;
        UpdateStandbyRotationState();
        e.Handled = true;
    }

    /// <summary>スタンバイ画像の回転は静止画・動画のときだけ（空・フォルダのスライドショーはグレー、v3.2.11〜。動画は v3.2.12〜）</summary>
    private void UpdateStandbyRotationState()
    {
        string path = TbMovieStandby.Text.Trim();
        bool can = path.Length > 0 && !PadSettings.IsSlideShowPath(path);
        CbStandbyRotation.IsEnabled = can;
        CbStandbyRotation.Opacity   = can ? 1.0 : 0.4;
        TxtStandbyRotation.Opacity  = can ? 1.0 : 0.4;
    }

    private void BtnSlideShow_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SlideShowSettingsDialog(_slideShow) { Owner = this };
        ikePon.UI.DialogPlacement.Attach(dlg, _settings, "SlideShow");
        if (dlg.ShowDialog() != true) return;
        _slideShow = dlg.Result;
        TxtSlideShowSummary.Text = _slideShow.Summary();
    }

    private void BtnClearMovieStandby_Click(object sender, RoutedEventArgs e)
    {
        TbMovieStandby.Text = "";
        CbStandbyRotation.SelectedIndex = 0;
        UpdateStandbyRotationState();
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParsePositive(TbFadeIn.Text,   0f, 9.9f, out float fadeIn))    { ShowError(TbFadeIn,    "0.0〜9.9"); return; }
        if (!TryParsePositive(TbLongFade.Text,  0f, 9.9f, out float longFade))  { ShowError(TbLongFade,  "0.0〜9.9"); return; }
        if (!TryParseInt(TbInterlock.Text, 0, 5000, out int interlock))         { ShowError(TbInterlock, "0〜5000");  return; }
        if (!TryParseInt(TbPreload.Text,   1, 600,  out int preload))           { ShowError(TbPreload,   "1〜600");   return; }

        _settings.PaSeparateMode          = CkPaSeparate.IsChecked == true;
        _settings.PadHoverPreview         = CkHoverPreview.IsChecked == true;
        _settings.FadeInDuration          = fadeIn;
        _settings.StandbyFadeIn           = CkStandbyFadeIn.IsChecked == true;
        _settings.StandbyFadeOut          = CkStandbyFadeOut.IsChecked == true;
        _settings.LongFadeDuration        = longFade;
        _settings.InterLockMs             = interlock;
        _settings.PreloadThresholdSeconds = preload;
        _settings.AudioOutputDriver = CbAudioDriver.SelectedIndex > 0 && CbAudioDriver.SelectedItem is string drv
            ? drv["ASIO: ".Length..]
            : "";
        _settings.MovieStandbyImagePath   = TbMovieStandby.Text;
        _settings.StandbyRotationDeg      = CbStandbyRotation.IsEnabled ? Math.Max(0, CbStandbyRotation.SelectedIndex) * 90 : 0;
        _settings.SlideShow               = _slideShow;
        _settings.SelectedMidiDeviceName  = CbMidiDevice.SelectedIndex > 0
            ? (CbMidiDevice.SelectedItem as string ?? "")
            : "";
        _settings.MidiInputMode = (MidiInputMode)Math.Max(0, CbMidiMode.SelectedIndex);
        _settings.MidiOctaveOffset = CbMidiOctave.SelectedIndex - 2;

        DialogResult = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void CbMidiMode_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateMidiOctaveEnabled();

    // オクターブ補正はキーボード系モード時のみ有効（パッド時はグレーアウト）
    private void UpdateMidiOctaveEnabled()
    {
        if (CbMidiOctave == null || TxtMidiOctave == null) return;
        bool kb = CbMidiMode.SelectedIndex >= 1;  // キーボード / キーボード（シンプル）
        CbMidiOctave.IsEnabled = kb;
        TxtMidiOctave.Opacity  = kb ? 1.0 : 0.4;
    }

    // ──────────────────────────── ウィンドウイベント ────────────────────────────

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Mouse.Captured is TextBox) Mouse.Capture(null);
        if (e.OriginalSource is TextBox tb) { tb.Focus(); return; }
        Keyboard.ClearFocus();
    }

    // ──────────────────────────── テキストボックス共通 ────────────────────────────

    // TextBox ごとの設定（min, max, isFloat）
    private (double min, double max, bool isFloat) GetBoxParams(TextBox tb)
    {
        if (tb == TbFadeIn)        return (0.0, 9.9, true);
        if (tb == TbLongFade)      return (0.0, 9.9, true);
        if (tb == TbInterlock)     return (0.0, 5000.0, false);
        if (tb == TbPreload)       return (1.0, 600.0, false);
        return (0.0, 9999.0, false);
    }

    private static double GetBoxCurrentValue(TextBox tb, bool isFloat)
    {
        if (isFloat)
        {
            return float.TryParse(tb.Text.Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : 0.0;
        }
        return int.TryParse(tb.Text.Trim(), out int i) ? i : 0.0;
    }

    private static void SetBoxValue(TextBox tb, bool isFloat, double value)
    {
        tb.Text = isFloat
            ? ((float)value).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            : ((int)Math.Round(value)).ToString();
    }

    private void CommitBox(TextBox tb)
    {
        var (min, max, isFloat) = GetBoxParams(tb);
        double val = GetBoxCurrentValue(tb, isFloat);
        SetBoxValue(tb, isFloat, Math.Clamp(val, min, max));
    }

    // ENTER キーで確定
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

    // フォーカスアウトで確定
    private void NumericBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) CommitBox(tb);
    }

    // ──────────────────────────── マウスドラッグ ────────────────────────────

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
        int steps = (int)(deltaY / 5.0);
        double stepSize = isFloat ? (shift ? 1.0 : 0.1) : (shift ? 10.0 : 1.0);

        double newVal = Math.Clamp(_dragStartVal + steps * stepSize, min, max);
        SetBoxValue(tb, isFloat, newVal);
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

    // ──────────────────────────── マウスホイール ────────────────────────────

    private void NumericBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not TextBox tb) return;
        var (min, max, isFloat) = GetBoxParams(tb);
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        double stepSize = isFloat ? (shift ? 1.0 : 0.1) : (shift ? 10.0 : 1.0);
        double delta    = e.Delta > 0 ? stepSize : -stepSize;

        double val = GetBoxCurrentValue(tb, isFloat);
        SetBoxValue(tb, isFloat, Math.Clamp(val + delta, min, max));
        e.Handled = true;
    }

    // ──────────────────────────── ヘルパー ────────────────────────────

    private static void ShowError(System.Windows.Controls.TextBox tb, string range)
    {
        MessageBox.Show(L.F("Str_Dlg_Settings_ErrorRange", range),
            L.S("Str_Dlg_Settings_ErrorTitle"),
            MessageBoxButton.OK, MessageBoxImage.Warning);
        tb.Focus();
        tb.SelectAll();
    }

    private static bool TryParsePositive(string s, float min, float max, out float result)
    {
        if (float.TryParse(s, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out result))
            return result >= min && result <= max;
        return false;
    }

    private static bool TryParseInt(string s, int min, int max, out int result)
    {
        if (int.TryParse(s, out result))
            return result >= min && result <= max;
        return false;
    }
}
