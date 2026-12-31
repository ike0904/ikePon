using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ikePon.Model;
using TapBehavior = ikePon.Model.TapBehavior;

namespace ikePon.UI.Dialogs;

public partial class PadDetailDialog : Window
{
    private readonly PadSettings _padSettings;
    private readonly float _fileTotalSec;

    public AudioCategory       ResultCategory          { get; private set; }
    public string?             ResultLabel             { get; private set; }
    public string?             ResultFilePath          { get; private set; }
    public float               ResultPadGain           { get; private set; }
    public float               ResultStartSec          { get; private set; }
    public float               ResultEndSec            { get; private set; }
    public AfterPlaybackBehavior ResultAfterPlayback   { get; private set; }
    public string?             ResultPadBackgroundColor { get; private set; }
    public TapBehavior         ResultTapBehavior       { get; private set; }
    public float               ResultLoopStartSec      { get; private set; }
    public bool                ResultFadeIn            { get; private set; }
    public bool                ResultFadeOut           { get; private set; }
    public int                 ResultRotationDeg       { get; private set; }

    private const int AfterStop = 0, AfterFreeze = 1, AfterLoop = 2, AfterNext = 3; // CbAfterPlayback の並び
    private const int TapStop = 0, TapPause = 1;                     // 「再生中タップで一時停止」OFF / ON

    private static int AfterIndexOf(AfterPlaybackBehavior after) => after switch
    {
        AfterPlaybackBehavior.FreezeLastFrame => AfterFreeze,
        AfterPlaybackBehavior.Loop            => AfterLoop,
        AfterPlaybackBehavior.PlayNext        => AfterNext,
        _                                     => AfterStop
    };

    private static int TapIndexOf(TapBehavior tap) => tap == TapBehavior.PauseResume ? TapPause : TapStop;

    /// <summary>「再生中タップで一時停止」チェックボックスを TapStop / TapPause の番号として読み書きする。</summary>
    private int TapIndex
    {
        get => CkTapPause.IsChecked == true ? TapPause : TapStop;
        set => CkTapPause.IsChecked = value == TapPause;
    }

    private string? _selectedBgColor;

    // カテゴリごとの「最後まで再生した後」「再生中タップ」の選択（ダイアログ内で切り替えて戻したときに復元）
    private readonly Dictionary<AudioCategory, (int after, int tap)> _catMemory = new();
    private AudioCategory? _lastCat;
    private readonly Dictionary<TextBox, string> _savedTexts = new();

    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

    internal static string[] BgColorPalette => ikePon.Model.BgColors.PadPalette; // v2.5.1〜 BgColors にまとめた

    // Mouse drag state
    private TextBox? _dragBox;
    private double _dragStartY;
    private double _dragStartVal;
    private bool _isDragging;

    private readonly float _fadeInSec;
    private readonly float _fadeOutSec;
    private bool _valuesLoaded; // LoadValues 中の SelectionChanged では重なりチェックしない

    // 動画に音があるか（v3.2.25〜。「動画を静止画にする」を外したとき、音のある動画は MOV に戻す）
    private readonly bool _videoHasAudio;
    // 「動画を静止画にする」で PIC に変える前のカテゴリ（外したらこれに戻す。null = 変えていない）
    private AudioCategory? _catBeforeStill;
    // 開いたときから静止画だった（外したら、音のある動画は MOV に戻す。v3.2.28〜 自分で PIC にしてからチェックしたものは PIC のまま）
    private bool _openedAsStill;

    public PadDetailDialog(PadSettings padSettings, float fileTotalSec, float fadeInSec, float fadeOutSec, bool videoHasAudio = false)
    {
        _videoHasAudio = videoHasAudio;
        _padSettings  = padSettings;
        _fileTotalSec = fileTotalSec;
        _fadeInSec    = fadeInSec;
        _fadeOutSec   = fadeOutSec;
        InitializeComponent();
        Loaded += (_, _) => App.SetLightTitleBar(this);
        LoadValues();
        CbRotation.SelectedIndex = PadSettings.NormalizeRotation(_padSettings.RotationDeg) / 90;
        UpdateRotationState();
        TbFilePath.TextChanged += (_, _) => UpdateRotationState();
        // 動画を静止画にする（v3.0.11〜）: 開いたときは、静止画にしてある PIC の動画なら ON
        CkStillFrame.IsChecked = SelectedCategory() == AudioCategory.Picture && CanUseStillFrameCheck() && _padSettings.IsStillFrame;
        _openedAsStill = CkStillFrame.IsChecked == true;
        UpdateStillFrameState();
        TbFilePath.TextChanged += (_, _) => UpdateStillFrameState();
        TbStartPos.TextChanged += (_, _) => MirrorStillFrameEnd();
        UpdatePreviewState();
        TbFilePath.TextChanged += (_, _) => UpdatePreviewState();
        _valuesLoaded = true;

        SetResetMenu(TbDisplayName, () =>
            string.IsNullOrEmpty(TbFilePath.Text) ? "" : Path.GetFileNameWithoutExtension(TbFilePath.Text));
        SetResetMenu(TbPadGain,  "100");
        SetResetMenu(TbStartPos,  "0:00.00");
        SetResetMenu(TbEndPos,    "");
        SetResetMenu(TbLoopStart, "");

        // LoadValues() で設定した初期値を _savedTexts に反映（GotFocus 前でもリバートできるように）
        _savedTexts[TbPadGain]   = TbPadGain.Text;
        _savedTexts[TbStartPos]  = TbStartPos.Text;
        _savedTexts[TbEndPos]    = TbEndPos.Text;
        _savedTexts[TbLoopStart] = TbLoopStart.Text;

        foreach (var tb in new[] { TbPadGain, TbStartPos, TbEndPos, TbLoopStart })
        {
            var captured = tb;
            tb.GotFocus += (_, _) => _savedTexts[captured] = captured.Text;
        }
    }

    private static void SetResetMenu(TextBox tb, string defaultValue)
    {
        var cm   = new ContextMenu();
        var item = new MenuItem { Header = L.S("Str_Btn_ResetDefault") };
        item.Click += (_, _) => tb.Text = defaultValue;
        cm.Items.Add(item);
        tb.ContextMenu = cm;
    }

    private static void SetResetMenu(TextBox tb, Func<string> getDefault)
    {
        var cm   = new ContextMenu();
        var item = new MenuItem { Header = L.S("Str_Btn_ResetDefault") };
        item.Click += (_, _) => tb.Text = getDefault();
        cm.Items.Add(item);
        tb.ContextMenu = cm;
    }

    private void LoadValues()
    {
        // ファイルパスはカテゴリより先に入れる。カテゴリ選択時の判定（PIC 動画か静止画か）がファイルパス欄を見るため、
        // 空のままだと PIC 動画が静止画扱いになり「最終フレームで止める」「ループ再生」「一時停止／再開」が選べなくなる
        TbFilePath.Text = _padSettings.FilePath ?? "";

        CbCatPicture.IsEnabled = CanSelectPicture(_padSettings.FilePath);
        CbCategory.SelectedIndex = _padSettings.Category switch
        {
            AudioCategory.Movie   => 0,
            AudioCategory.BGM     => 1,
            AudioCategory.Picture => 3,
            _                     => 2
        };

        CbAfterPlayback.SelectedIndex = AfterIndexOf(_padSettings.AfterPlayback);
        CkFadeIn.IsChecked  = _padSettings.FadeIn;
        CkFadeOut.IsChecked = _padSettings.FadeOut;
        TapIndex = TapIndexOf(_padSettings.TapBehavior);
        UpdateAfterPlaybackItemStates();
        UpdateTapBehaviorState();

        string defaultName = string.IsNullOrEmpty(_padSettings.FilePath)
            ? "" : Path.GetFileNameWithoutExtension(_padSettings.FilePath);
        TbDisplayName.Text = _padSettings.CustomLabel ?? defaultName;

        TbPadGain.Text = Math.Clamp((int)Math.Round(_padSettings.PadGain * 100), 0, 500).ToString();

        TbStartPos.Text = SecsToTimestamp(_padSettings.StartPositionSec);

        TbEndPos.Text = _padSettings.EndPositionSec >= 0 ? SecsToTimestamp(_padSettings.EndPositionSec) : "";

        TbLoopStart.Text = _padSettings.LoopStartSec >= 0 ? SecsToTimestamp(_padSettings.LoopStartSec) : "";
        UpdateLoopStartState();
        UpdateAfterPlaybackItemStates(); // 開始位置＝終了位置（静止画）の判定は位置を入れてから

        if (_fileTotalSec > 0)
            LblTotalTime.Content = L.F("Str_Dlg_Pad_TotalTime", SecsToTimestamp(_fileTotalSec));

        _selectedBgColor = _padSettings.PadBackgroundColor;
        BuildBgColorSwatches();
        ApplyImagePadConstraints();
        UpdateGainState();
        _lastCat = SelectedCategory();
    }

    // PICTURE を選べるのは静止画・動画ファイルと、ファイルが空のとき（v2.3.15〜）
    private static bool CanSelectPicture(string? path) =>
        string.IsNullOrWhiteSpace(path) || PadSettings.IsImagePath(path) || PadSettings.IsVideoPath(path);

    // PIC（静止画・音無し動画）は音が出ないため音量は無効
    private void UpdateGainState()
    {
        if (TbPadGain == null) return;
        bool enabled = SelectedCategory() != AudioCategory.Picture;
        TbPadGain.IsEnabled = enabled;
        TbPadGain.Opacity   = enabled ? 1.0 : 0.4;
    }

    private bool IsVideoFileSelected() => PadSettings.IsVideoPath(TbFilePath?.Text.Trim());

    /// <summary>
    /// 中身の小窓に出すもの（v3.2.16〜。入力中の値）。動画（MOV・PIC）は開始位置のコマ、静止画にした動画は止める位置のコマ、静止画はその画像。
    /// それ以外（音声・スライドショー・空・ファイルなし）は path = null
    /// </summary>
    public (string? path, double sec, int rot, bool isImage, bool isStill) PreviewTarget
    {
        get
        {
            string path = TbFilePath?.Text.Trim() ?? "";
            if (path.Length == 0 || PadSettings.IsSlideShowPath(path) || !File.Exists(path)) return (null, 0, 0, false, false);
            int rot = CbRotation.IsEnabled ? Math.Max(0, CbRotation.SelectedIndex) * 90 : 0;
            if (PadSettings.IsImagePath(path)) return (path, 0, rot, true, false);
            var cat = SelectedCategory();
            if (!PadSettings.IsVideoPath(path) || cat is not (AudioCategory.Movie or AudioCategory.Picture)) return (null, 0, 0, false, false);
            float sec = 0f;
            if (!string.IsNullOrWhiteSpace(TbStartPos.Text) && TryParseTimestampLenient(ToHalfWidth(TbStartPos.Text), out float s) && s >= 0f)
                sec = s;
            return (path, sec, rot, false, IsStillFrameNow());
        }
    }

    private bool IsImageFileSelected() => PadSettings.IsImagePath(TbFilePath?.Text.Trim());

    private void ApplyImagePadConstraints()
    {
        if (string.IsNullOrEmpty(_padSettings.FilePath)) return;
        bool slideShow = PadSettings.IsSlideShowPath(_padSettings.FilePath); // スライドショーのフォルダ（v2.9.4〜）
        if (!slideShow && !ImageExts.Contains(Path.GetExtension(_padSettings.FilePath))) return;

        CbCatPicture.IsEnabled   = true;
        CbCategory.SelectedIndex = 3; // PICTURE 固定
        CbCategory.IsEnabled = false;
        CbCategory.Opacity   = 0.4;

        TbPadGain.IsEnabled = false;
        TbPadGain.Opacity   = 0.4;

        TbStartPos.IsEnabled = false;
        TbStartPos.Opacity   = 0.4;
        // 終了位置は静止画の表示時間として使う（空欄・0 なら出しっぱなし、v2.1.2〜）
        LblEndHint.Content   = L.S("Str_Dlg_Pad_EndHintImage");
        // スライドショーは表示時間もない（写真ごとの表示秒数はスライドショー設定。出しっぱなし、v2.9.4〜）
        if (slideShow)
        {
            TbStartPos.Text      = SecsToTimestamp(0f);
            TbEndPos.Text        = "";
            TbEndPos.IsEnabled   = false;
            TbEndPos.Opacity     = 0.4;
            LblEndHint.Content   = L.S("Str_Dlg_Pad_EndHintSlideShow");
        }

        // 静止画の「最後まで再生した後」は そのまま終了 / 次のPICを再生 だけ（次へ進むのは表示時間があるときだけ）

        CkTapPause.IsEnabled = false;
        if (TapIndex == TapPause)
            TapIndex = TapStop;
    }

    private void BuildBgColorSwatches()
    {
        BgColorSwatchesPanel.Children.Clear();
        foreach (var hex in BgColorPalette)
        {
            var bd = new Border
            {
                Width = 28, Height = 28,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                Tag = hex,
            };
            string captured = hex;
            bd.MouseLeftButtonDown += (_, _) => SelectBgColor(captured);
            BgColorSwatchesPanel.Children.Add(bd);
        }
        UpdateSwatchBorders();
    }

    private void SelectBgColor(string hex)
    {
        _selectedBgColor = (hex == "#3C3C3C") ? null : hex;
        UpdateSwatchBorders();
    }

    private void UpdateSwatchBorders()
    {
        string effective = _selectedBgColor ?? "#3C3C3C";
        foreach (Border bd in BgColorSwatchesPanel.Children.OfType<Border>())
        {
            bool sel = bd.Tag is string h && h.Equals(effective, StringComparison.OrdinalIgnoreCase);
            bd.BorderBrush = sel
                ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00))
                : new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        }
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        if (ReadInputs()) DialogResult = true;
    }

    /// <summary>入力を確かめて Result* に入れる（OK と試聴で使う、v3.0.13〜）。入力に誤りがあれば知らせて false</summary>
    private bool ReadInputs()
    {
        var cat = SelectedCategory();

        if (!TryParseGainInt(TbPadGain.Text, out int padGainInt))
        { ShowError(TbPadGain, L.S("Str_Dlg_Pad_GainError")); return false; }

        CommitPosBox(TbStartPos);
        CommitPosBox(TbEndPos);
        CommitPosBox(TbLoopStart);

        float startSec = 0f;
        if (!string.IsNullOrWhiteSpace(TbStartPos.Text))
        {
            if (!TryParseTimestampLenient(TbStartPos.Text, out startSec) || startSec < 0)
                startSec = 0f;
        }

        float endSec = -1f;
        if (IsImageFileSelected())
        {
            // 静止画: 終了位置＝表示時間。空欄・0 なら出しっぱなし
            if (!string.IsNullOrWhiteSpace(TbEndPos.Text) && TryParseTimestampLenient(TbEndPos.Text, out float imgEnd) && imgEnd > 0f)
                endSec = imgEnd;
        }
        else if (IsStillFrameNow())
        {
            // 動画を静止画にする: 終了位置は開始位置と同じ（先頭なら StillFrameAtZeroEndSec）
            endSec = startSec < 0.005f ? PadSettings.StillFrameAtZeroEndSec : startSec;
        }
        else if (!string.IsNullOrWhiteSpace(TbEndPos.Text))
        {
            // v3.2.13〜 開始位置と同じ値は不可（静止画はチェックボックスだけで作る）
            bool parsed = TryParseTimestampLenient(TbEndPos.Text, out endSec);
            if (!parsed || endSec <= startSec)
            { ShowError(TbEndPos, L.S("Str_Dlg_Pad_PosError")); return false; }
        }

        // 開始・終了位置を変えた結果、フェードアウトが開始位置・フェードインと重なる場合は確定させない
        if (EndFadeActive() && !FadeOutFitsNow(CkFadeIn.IsChecked == true))
        { ShowError(TbEndPos, L.S("Str_Dlg_Pad_FadeOutOverlap")); return false; }

        float loopStartSec = -1f;
        bool isLoop = CbAfterPlayback.SelectedIndex == AfterLoop;
        if (isLoop && !string.IsNullOrWhiteSpace(TbLoopStart.Text))
        {
            if (!TryParseTimestampLenient(TbLoopStart.Text, out loopStartSec) || loopStartSec < 0)
                loopStartSec = -1f;
        }

        ResultCategory           = cat;
        ResultLabel              = string.IsNullOrWhiteSpace(TbDisplayName.Text) ? null : TbDisplayName.Text.Trim();
        ResultFilePath           = string.IsNullOrWhiteSpace(TbFilePath.Text) ? null : TbFilePath.Text.Trim();
        ResultPadGain            = padGainInt / 100.0f;
        ResultStartSec           = startSec;
        ResultEndSec             = endSec;
        // 静止画にした動画は、見た目は「そのまま終了」（グレー）だが、中では止める位置のコマで止めて出しておく（v3.2.25〜）
        ResultAfterPlayback      = IsStillFrameNow() ? AfterPlaybackBehavior.FreezeLastFrame : CbAfterPlayback.SelectedIndex switch
        {
            AfterFreeze => AfterPlaybackBehavior.FreezeLastFrame,
            AfterLoop   => AfterPlaybackBehavior.Loop,
            AfterNext   => AfterPlaybackBehavior.PlayNext,
            _           => AfterPlaybackBehavior.Stop
        };
        ResultFadeIn  = CkFadeIn.IsChecked == true;
        ResultFadeOut = CkFadeOut.IsChecked == true;
        ResultRotationDeg = CbRotation.IsEnabled ? Math.Max(0, CbRotation.SelectedIndex) * 90 : 0;
        ResultPadBackgroundColor = _selectedBgColor;
        ResultTapBehavior = TapIndex == TapPause && cat != AudioCategory.SE
            ? TapBehavior.PauseResume : TapBehavior.Stop;
        ResultLoopStartSec  = loopStartSec;

        return true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    // ------------------------------------------------------------------
    // 試聴（v3.0.13〜）: 入力中の値でこのパッドを鳴らす（MOV は DISPLAY にも出す）。値はメイン画面が仮に入れ、閉じたら元に戻す
    // ------------------------------------------------------------------
    /// <summary>試聴を始める（引数は再生を始める秒）。Result* は入力中の値</summary>
    public event Action<float>? PreviewRequested;
    /// <summary>試聴を止める</summary>
    public event Action? PreviewStopRequested;

    private const float PreviewBeforeEndSec = 5f; // 「終了 5 秒前から」

    /// <summary>試聴できるのは、ファイルを変えていない（読み込み済みの）ときだけ。終了前からは静止画・スライドショー以外</summary>
    private void UpdatePreviewState()
    {
        if (BtnPreviewStart == null) return;
        string path = TbFilePath.Text.Trim();
        // 静止画（スライドショーを除く）は試聴するものがないので、すべて押せない（v3.2.20〜）
        bool still = IsImageFileSelected() && !PadSettings.IsSlideShowPath(path);
        bool can = path.Length > 0 && path == (_padSettings.FilePath ?? "") && !still;
        BtnPreviewStart.IsEnabled = can;
        BtnPreviewEnd.IsEnabled   = can && !IsImageFileSelected();
        BtnPreviewStop.IsEnabled  = can;
    }

    private void BtnPreviewStart_Click(object sender, RoutedEventArgs e)
    {
        if (!ReadInputs()) return;
        PreviewRequested?.Invoke(ResultStartSec);
    }

    private void BtnPreviewEnd_Click(object sender, RoutedEventArgs e)
    {
        if (!ReadInputs()) return;
        float end = ResultEndSec > 0 ? ResultEndSec : _fileTotalSec;
        PreviewRequested?.Invoke(Math.Max(ResultStartSec, end - PreviewBeforeEndSec));
    }

    private void BtnPreviewStop_Click(object sender, RoutedEventArgs e) => PreviewStopRequested?.Invoke();

    private void CbCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CbAfterPlayback == null || CkTapPause == null) return;
        var cat = SelectedCategory();
        if (_lastCat is AudioCategory prev && prev != cat)
        {
            // 切り替え前カテゴリの選択を覚え、切り替え先の選択を復元
            _catMemory[prev] = (CbAfterPlayback.SelectedIndex, TapIndex);
            if (_catMemory.TryGetValue(cat, out var mem))
            {
                CbAfterPlayback.SelectedIndex = mem.after;
                TapIndex   = mem.tap;
            }
            else if (_padSettings.TryGetCategoryMemory(cat, out var after, out var tap))
            {
                CbAfterPlayback.SelectedIndex = AfterIndexOf(after);
                TapIndex   = TapIndexOf(tap);
            }
            // v2.3.16〜 初めての PIC 動画もループを既定にしない（そのまま）
        }
        _lastCat = cat;
        UpdateStillFrameState();
        UpdateAfterPlaybackItemStates();
        UpdateTapBehaviorState();
        UpdateGainState();
    }

    // ------------------------------------------------------------------
    // 動画を静止画にする（v3.0.11〜）。MOV・PIC の動画で選べ、ON にすると PIC にする（v3.0.14〜。v3.0.11〜v3.0.13 は PIC だけ）。
    // ON のあいだは終了位置を開始位置と同じにして入力できなくする（中ではこれで静止画を表す）。
    // v3.2.13〜 静止画を作れるのはこのチェックボックスだけ（開始位置と終了位置を手で同じにすることはできない）
    // ------------------------------------------------------------------
    private bool CanUseStillFrameCheck() =>
        SelectedCategory() is AudioCategory.Picture or AudioCategory.Movie && IsVideoFileSelected();

    private bool StillFrameChecked => CkStillFrame?.IsChecked == true;

    private void UpdateStillFrameState()
    {
        if (CkStillFrame == null) return;
        bool can = CanUseStillFrameCheck();
        // PIC 以外にしたら外す（終了位置は空欄に戻る、CkStillFrame_Changed）
        if (StillFrameChecked && SelectedCategory() != AudioCategory.Picture) CkStillFrame.IsChecked = false;
        CkStillFrame.IsEnabled    = can;
        TxtStillFrame.Opacity     = can ? 1.0 : 0.4;
        LblStillFrameHint.Opacity = can ? 1.0 : 0.4;
    }

    private void CkStillFrame_Changed(object sender, RoutedEventArgs e)
    {
        if (TbEndPos == null) return;
        bool on = StillFrameChecked;
        if (on && SelectedCategory() != AudioCategory.Picture)
        {
            _catBeforeStill = SelectedCategory();
            CbCategory.SelectedIndex = 3; // MOV なら PIC にする（v3.0.14〜）
        }
        else if (!on && _valuesLoaded && SelectedCategory() == AudioCategory.Picture)
        {
            // 外したら元のカテゴリへ（v3.2.25〜。それまでは PIC＝音なしのままで、音が出なくなっていた）。
            // 開いたときから静止画だったものは、音のある動画なら MOV に。自分で PIC にしてからチェックしたものは PIC のまま（v3.2.28〜）
            var back = _catBeforeStill ?? (_openedAsStill && _videoHasAudio ? AudioCategory.Movie : (AudioCategory?)null);
            _openedAsStill = false;
            if (back is { } cat)
                CbCategory.SelectedIndex = cat switch { AudioCategory.Movie => 0, AudioCategory.BGM => 1, AudioCategory.SE => 2, _ => 3 };
            _catBeforeStill = null;
        }
        TbEndPos.IsEnabled = on ? false : !PadSettings.IsSlideShowPath(TbFilePath.Text.Trim());
        TbEndPos.Opacity   = TbEndPos.IsEnabled ? 1.0 : 0.4;
        if (on) MirrorStillFrameEnd();
        else if (_valuesLoaded)
        {
            TbEndPos.Text = "";
            _savedTexts[TbEndPos] = "";
        }
        UpdateAfterPlaybackItemStates();
    }

    /// <summary>ON のあいだ、終了位置を開始位置と同じにする</summary>
    private void MirrorStillFrameEnd()
    {
        if (!StillFrameChecked || TbEndPos == null) return;
        string start = string.IsNullOrWhiteSpace(TbStartPos.Text) ? SecsToTimestamp(0f) : TbStartPos.Text;
        if (TbEndPos.Text == start) return;
        TbEndPos.Text = start;
        _savedTexts[TbEndPos] = start;
        UpdateAfterPlaybackItemStates();
    }

    private void CbAfterPlayback_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateLoopStartState();
    }

    /// <summary>終了位置でフェードアウトする設定か（「そのまま終了」「次を再生」かつフェードアウト ON）。</summary>
    private bool EndFadeActive() =>
        CkFadeOut.IsChecked == true && CbAfterPlayback.SelectedIndex is AfterStop or AfterNext && !IsImageFileSelected() && !IsStillFrameNow();

    // フェードアウト・フェードインを ON にした結果、「そのまま終了」でのフェードアウトが開始位置・フェードインと重なる場合は警告して OFF に戻す
    private void CkFadeIn_Checked(object sender, RoutedEventArgs e)
    {
        if (_valuesLoaded && EndFadeActive() && !FadeOutFitsNow(true))
        {
            CkFadeIn.IsChecked = false;
            ShowFadeOutOverlapWarning();
        }
    }

    private void CkFadeOut_Checked(object sender, RoutedEventArgs e)
    {
        if (_valuesLoaded && EndFadeActive() && !FadeOutFitsNow(CkFadeIn.IsChecked == true))
        {
            CkFadeOut.IsChecked = false;
            ShowFadeOutOverlapWarning();
        }
    }

    /// <summary>入力中の開始・終了位置で、最後まで再生した後「フェードアウト」が開始位置・フェードインと重ならないか。
    /// ファイルを差し替え中（長さ不明）で終了位置も空なら true。</summary>
    private bool FadeOutFitsNow(bool fadeIn)
    {
        float startSec = 0f;
        if (!string.IsNullOrWhiteSpace(TbStartPos.Text) && TryParseTimestampLenient(TbStartPos.Text, out float s) && s >= 0)
            startSec = s;
        float endSec = -1f;
        if (!string.IsNullOrWhiteSpace(TbEndPos.Text) && TryParseTimestampLenient(TbEndPos.Text, out float en))
            endSec = en;
        bool sameFile = string.Equals(TbFilePath.Text.Trim(), _padSettings.FilePath ?? "", StringComparison.OrdinalIgnoreCase);
        float total = sameFile ? _fileTotalSec : 0f;
        return PadSettings.FadeOutFits(startSec, endSec, total, fadeIn, _fadeInSec, _fadeOutSec);
    }

    private static void ShowFadeOutOverlapWarning() =>
        MessageBox.Show(L.S("Str_Dlg_Pad_FadeOutOverlap"), L.S("Str_Dlg_Pad_ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);

    private void UpdateAfterPlaybackItemStates()
    {
        if (CbAfterFreeze == null || CbAfterLoop == null || CbAfterNext == null) return;
        var cat = SelectedCategory();
        bool picVideo = cat == AudioCategory.Picture && IsVideoFileSelected();
        CbAfterFreeze.IsEnabled = cat == AudioCategory.Movie || picVideo;
        bool slideShow = PadSettings.IsSlideShowPath(TbFilePath?.Text.Trim()); // スライドショーはループ・次のPICを再生ができる（v2.9.5〜）
        CbAfterLoop.IsEnabled   = cat != AudioCategory.SE && (cat != AudioCategory.Picture || picVideo || slideShow);
        // 次の同じカテゴリを再生: SE は不可。表示時間（終了位置）が空欄の静止画は終わらないので不可
        string kind = cat switch { AudioCategory.Movie => "MOV", AudioCategory.Picture => "PIC", AudioCategory.SE => "SE", _ => "BGM" };
        CbAfterNext.Content   = L.F("Str_Dlg_Pad_AfterNext", kind);
        CbAfterNext.IsEnabled = cat != AudioCategory.SE && !(IsImageFileSelected() && !slideShow && !ImageHasEndNow());
        if (!CbAfterNext.IsEnabled && CbAfterPlayback.SelectedIndex == AfterNext)
            CbAfterPlayback.SelectedIndex = AfterStop;

        // 静止画にした動画は、ただの静止画 PIC と同じく「そのまま終了」でグレー（v3.2.25〜。v3.2.24 までは「最終フレームで止める」固定と表示）。
        // 中の動き（止める位置のコマで出しておく）は ResultAfterPlayback で FreezeLastFrame にする
        bool still = IsStillFrameNow();
        CbAfterPlayback.IsEnabled = !still;
        CbAfterPlayback.Opacity   = still ? 0.4 : 1.0; // ほかの押せない欄と同じく薄く（暗いプルダウンは押せなくても見た目が変わらない）
        CbAfterStop.IsEnabled     = true;
        if (still)
        {
            CbAfterPlayback.SelectedIndex = AfterStop;
            return;
        }

        if (!CbAfterFreeze.IsEnabled && CbAfterPlayback.SelectedIndex == AfterFreeze)
            CbAfterPlayback.SelectedIndex = AfterStop;
        if (!CbAfterLoop.IsEnabled && CbAfterPlayback.SelectedIndex == AfterLoop)
            CbAfterPlayback.SelectedIndex = AfterStop;
    }

    private AudioCategory SelectedCategory() => CbCategory.SelectedIndex switch
    {
        0 => AudioCategory.Movie,
        1 => AudioCategory.BGM,
        3 => AudioCategory.Picture,
        _ => AudioCategory.SE
    };

    private void UpdateTapBehaviorState()
    {
        if (CkTapPause == null) return;
        bool isSE  = CbCategory.SelectedIndex == 2;
        bool isPic = CbCategory.SelectedIndex == 3 && !IsVideoFileSelected(); // 静止画のみ（PIC 動画は一時停止可）
        TapBehaviorRow.IsEnabled = !isSE;
        TapBehaviorRow.Opacity   = isSE ? 0.4 : 1.0;
        CkTapPause.IsEnabled = !isSE && !isPic; // 静止画は一時停止なし
        if ((isSE || isPic) && TapIndex == TapPause)
            TapIndex = TapStop;
    }

    private void UpdateLoopStartState()
    {
        if (TbLoopStart == null) return;
        bool isLoop = CbAfterPlayback.SelectedIndex == AfterLoop;
        TbLoopStart.IsEnabled = isLoop;
        TbLoopStart.Opacity   = isLoop ? 1.0 : 0.4;
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // フォーカス移動前（トンネリング）に位置テキストボックスをコミット
        // LostFocus が届かないコントロール（ComboBox内ToggleButton等）をクリックした場合も確実に実行される
        if (Keyboard.FocusedElement is TextBox focused &&
            (focused == TbStartPos || focused == TbEndPos || focused == TbLoopStart))
        {
            CommitPosBox(focused);
        }
    }

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // TextBox のマウスキャプチャのみ解放（ComboBox等のキャプチャは触らない）
        if (Mouse.Captured is TextBox) Mouse.Capture(null);
        if (e.OriginalSource is TextBox tb) { tb.Focus(); return; }
        Keyboard.ClearFocus();
    }

    // ------------------------------------------------------------------
    // テキストボックス確定・自動補正
    // ------------------------------------------------------------------
    private void NumericBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Return or Key.Enter)) return;
        if (sender is TextBox tb)
        {
            bool isGain = (tb == TbPadGain);
            if (isGain) CommitGainBox(tb);
            else CommitPosBox(tb);
            // 入力欄の Enter は値を確定して OK ボタンへ（もう一度 Enter で OK、Esc でキャンセル。v2.9.6〜）
            BtnOk.Focus();
        }
        e.Handled = true;
    }

    private void GainBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) CommitGainBox(tb);
    }

    private void PosBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) CommitPosBox(tb);
    }

    private void CommitGainBox(TextBox tb)
    {
        string converted = ToHalfWidth(tb.Text);
        if (TryParseGainInt(converted, out int val))
        {
            _savedTexts[tb] = val.ToString();
            tb.Text = _savedTexts[tb];
        }
        else
        {
            tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "100";
        }
    }

    private void CommitPosBox(TextBox tb)
    {
        if (string.IsNullOrWhiteSpace(tb.Text))
        {
            _savedTexts[tb] = "";
            if (tb == TbEndPos) UpdateAfterPlaybackItemStates();
            return;
        }

        string converted = ToHalfWidth(tb.Text);
        if (!TryParseTimestampLenient(converted, out float secs) || secs < 0)
        {
            tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "";
            return;
        }

        // 静止画の終了位置（表示時間）: 0 は空欄（出しっぱなし）と同じ。開始位置との比較はしない
        if (tb == TbEndPos && IsImageFileSelected())
        {
            string text = secs > 0f ? SecsToTimestamp(secs) : "";
            _savedTexts[tb] = text;
            tb.Text = text;
            UpdateAfterPlaybackItemStates(); // 表示時間が空欄なら「次のPICを再生」は選べない
            return;
        }

        if (tb == TbStartPos)
        {
            if (!StillFrameChecked && !string.IsNullOrWhiteSpace(TbEndPos.Text) &&
                TryParseTimestampLenient(ToHalfWidth(TbEndPos.Text), out float endSec) &&
                secs >= endSec)
            {
                tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "";
                return;
            }
        }
        else if (tb == TbEndPos)
        {
            if (!string.IsNullOrWhiteSpace(TbStartPos.Text) &&
                TryParseTimestampLenient(ToHalfWidth(TbStartPos.Text), out float startSec) &&
                secs <= startSec)
            {
                tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "";
                return;
            }
            if (!string.IsNullOrWhiteSpace(TbLoopStart.Text) &&
                TryParseTimestampLenient(ToHalfWidth(TbLoopStart.Text), out float loopSec) &&
                secs <= loopSec)
            {
                tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "";
                return;
            }
        }
        else if (tb == TbLoopStart)
        {
            if (!string.IsNullOrWhiteSpace(TbEndPos.Text) &&
                TryParseTimestampLenient(ToHalfWidth(TbEndPos.Text), out float endSec) &&
                secs >= endSec)
            {
                tb.Text = _savedTexts.TryGetValue(tb, out var saved) ? saved : "";
                return;
            }
        }

        string normalized = SecsToTimestamp(secs);
        _savedTexts[tb] = normalized;
        tb.Text = normalized;
        if (tb == TbStartPos || tb == TbEndPos) UpdateAfterPlaybackItemStates();
    }

    /// <summary>動画を静止画にするを使えるのは MOV / PIC の動画だけ（MOV で ON にすると PIC になる）。</summary>
    private bool CanUseStillFrame()
    {
        var cat = SelectedCategory();
        return IsVideoFileSelected() && (cat == AudioCategory.Movie || cat == AudioCategory.Picture);
    }

    /// <summary>静止画の表示時間（終了位置）が入っているか。</summary>
    private bool ImageHasEndNow() =>
        !string.IsNullOrWhiteSpace(TbEndPos.Text)
        && TryParseTimestampLenient(ToHalfWidth(TbEndPos.Text), out float sec) && sec > 0f;

    /// <summary>「動画を静止画にする」が ON か（v3.2.13〜 チェックボックスだけで決まる）。</summary>
    private bool IsStillFrameNow() => StillFrameChecked && CanUseStillFrame();

    internal static string ToHalfWidth(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c >= '！' && c <= '～') sb.Append((char)(c - 0xFEE0));
            else if (c == '　') sb.Append(' ');
            else sb.Append(c);
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------
    // マウスドラッグ
    // ------------------------------------------------------------------
    private void NumericBox_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb || e.LeftButton != MouseButtonState.Pressed) return;
        _dragBox = tb;
        _dragStartY = e.GetPosition(this).Y;
        _isDragging = false;

        bool isGain = (tb == TbPadGain);
        if (isGain)
            _dragStartVal = TryParseGainInt(tb.Text, out int v) ? v : 100.0;
        else if (TryParseTimestampLenient(tb.Text, out float v))
            _dragStartVal = v;
        else
            _dragStartVal = (tb == TbEndPos && _fileTotalSec > 0) ? _fileTotalSec : 0.0;
    }

    private void NumericBox_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragBox == null || sender is not TextBox tb || tb != _dragBox) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _dragBox = null; return; }

        double deltaY = _dragStartY - e.GetPosition(this).Y; // up = positive = increase
        if (Math.Abs(deltaY) < 3) return;
        _isDragging = true;

        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        bool isGain = (tb == TbPadGain);
        int steps = (int)(deltaY / 5.0); // 5px per step

        if (isGain)
        {
            double stepSize = shift ? 10.0 : 1.0;
            int newVal = Math.Clamp((int)(_dragStartVal + steps * stepSize), 0, 500);
            tb.Text = newVal.ToString();
        }
        else
        {
            double stepSize = shift ? 10.0 : 1.0;
            float newVal = (float)Math.Max(0, _dragStartVal + steps * stepSize);
            if (_fileTotalSec > 0) newVal = Math.Min(newVal, _fileTotalSec);
            tb.Text = SecsToTimestamp(newVal);
        }

        e.Handled = true; // ドラッグ中はテキスト選択を抑制
    }

    private void NumericBox_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            // MouseUp を止めると入力欄がマウスをつかんだままになり、次のクリック（OK など）が 1 回空振りするので離す（v2.9.6〜）
            Mouse.Capture(null);
            e.Handled = true;
        }
        _dragBox = null;
        _isDragging = false;
    }

    // ------------------------------------------------------------------
    // マウスホイール
    // ------------------------------------------------------------------
    private void GainBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not TextBox tb) return;
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        int step = e.Delta > 0 ? (shift ? 10 : 1) : (shift ? -10 : -1);

        if (!TryParseGainInt(tb.Text, out int val)) val = 100;
        tb.Text = Math.Clamp(val + step, 0, 500).ToString();
        e.Handled = true;
    }

    private void PosBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not TextBox tb) return;
        bool shift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        float step = e.Delta > 0 ? (shift ? 10.0f : 1.0f) : (shift ? -10.0f : -1.0f);

        float val;
        if (!TryParseTimestampLenient(tb.Text, out val))
            val = (tb == TbEndPos && _fileTotalSec > 0) ? _fileTotalSec : 0f;
        val = (float)Math.Max(0, val + step);
        if (_fileTotalSec > 0) val = Math.Min(val, _fileTotalSec);
        tb.Text = SecsToTimestamp(val);
        e.Handled = true;
    }

    /// <summary>映像の回転は動画・静止画のときだけ（音声・スライドショー・空のパッドはグレー、v3.0.2〜）</summary>
    private void UpdateRotationState()
    {
        if (CbRotation == null) return;
        string? path = TbFilePath?.Text.Trim();
        bool can = !PadSettings.IsSlideShowPath(path) && (PadSettings.IsVideoPath(path) || PadSettings.IsImagePath(path));
        CbRotation.IsEnabled = can;
        CbRotation.Opacity   = can ? 1.0 : 0.4;
        TxtRotation.Opacity  = can ? 1.0 : 0.4;
    }

    private void BtnClearFilePath_Click(object sender, RoutedEventArgs e)
    {
        TbFilePath.Text = "";
        CbCatPicture.IsEnabled = true; // 空のパッドは PIC も選べる（v2.3.15〜）
    }

    // ------------------------------------------------------------------
    // ファイルパス D&D
    // ------------------------------------------------------------------
    private void TbFilePath_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private static readonly HashSet<string> AcceptedExts = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".ogg", ".aac", ".m4a", ".mp4", ".mov", ".mkv", ".avi", ".wmv",
          ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };
    private static readonly HashSet<string> VideoImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".avi", ".wmv",
          ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

    private void TbFilePath_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;

        string? file = files.FirstOrDefault(f => AcceptedExts.Contains(Path.GetExtension(f)));
        if (file == null) return;

        TbFilePath.Text = file;
        // 静止画は PIC、動画は MOV カテゴリに自動設定（静止画以外で PIC が選ばれていれば MOV に戻す）
        bool isImage = PadSettings.IsImagePath(file);
        CbCatPicture.IsEnabled = CanSelectPicture(file);
        // 動画は MOV（PIC を選んであれば PIC のまま。v2.3.15〜）、PIC のまま音声を入れたら BGM
        if (isImage)
            CbCategory.SelectedIndex = 3; // PICTURE
        else if (VideoImageExts.Contains(Path.GetExtension(file)))
        {
            if (CbCategory.SelectedIndex != 3) CbCategory.SelectedIndex = 0; // MOVIE
        }
        else if (CbCategory.SelectedIndex == 3)
            CbCategory.SelectedIndex = 1; // BGM
        if (string.IsNullOrWhiteSpace(TbDisplayName.Text))
            TbDisplayName.Text = Path.GetFileNameWithoutExtension(file);
        UpdateAfterPlaybackItemStates();
        UpdateTapBehaviorState();
        e.Handled = true;
    }

    // ------------------------------------------------------------------
    // ヘルパー
    // ------------------------------------------------------------------
    internal static string SecsToTimestamp(float secs)
    {
        if (secs < 0) secs = 0;
        int m  = (int)(secs / 60);
        float r = secs - m * 60;
        int ss = (int)r;
        int nn = (int)Math.Round((r - ss) * 100);
        if (nn >= 100) { nn = 0; if (++ss >= 60) { ss = 0; m++; } }
        return $"{m}:{ss:00}.{nn:00}";
    }

    /// <summary>
    /// タイムスタンプを寛容にパース。
    /// "12" → 12秒, "1:23" → 83秒, "1:23.5" / "1:23:5" / "1.23.5" → 83.5秒
    /// </summary>
    internal static bool TryParseTimestampLenient(string s, out float secs)
    {
        secs = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();

        if (s.Contains(':'))
        {
            var parts = s.Split(':');
            // m:ss.n 形式
            if (parts.Length == 2
                && int.TryParse(parts[0].Trim(), out int m)
                && float.TryParse(parts[1].Trim(),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out float sec))
            {
                secs = m * 60 + sec;
                return true;
            }
            // m:ss:n 形式（"1:23:5" → 83.5秒）
            if (parts.Length == 3
                && int.TryParse(parts[0].Trim(), out int m3)
                && int.TryParse(parts[1].Trim(), out int ss3)
                && float.TryParse("0." + parts[2].Trim(),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out float frac3))
            {
                secs = m3 * 60 + ss3 + frac3;
                return true;
            }
            return false;
        }

        // m.ss.n 形式（"1.23.5" → 83.5秒）
        var dotParts = s.Split('.');
        if (dotParts.Length == 3
            && int.TryParse(dotParts[0].Trim(), out int mDot)
            && int.TryParse(dotParts[1].Trim(), out int ssDot)
            && float.TryParse("0." + dotParts[2].Trim(),
                NumberStyles.Float, CultureInfo.InvariantCulture, out float fracDot))
        {
            secs = mDot * 60 + ssDot + fracDot;
            return true;
        }

        // コロンなし → 秒数として解釈
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float plainSecs))
        {
            secs = plainSecs;
            return true;
        }
        return false;
    }

    private static bool TryParseGainInt(string s, out int val)
    {
        if (int.TryParse(s.Trim(), out val))
            return val >= 0 && val <= 500;
        val = 100;
        return false;
    }

    private static void ShowError(TextBox tb, string message)
    {
        MessageBox.Show(message, L.S("Str_Dlg_Pad_ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
        tb.Focus();
        tb.SelectAll();
    }
}
