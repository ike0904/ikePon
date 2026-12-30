namespace ikePon.Model;

/// <summary>
/// スライドショーの設定（v2.9.2〜）。スタンバイ画像にフォルダを指定したとき・フォルダのパッドで共通。
/// 再生はイケスライドショーの再生部品（IkeSlideShow.Core）が行う。ikePon では PIC 扱いで、動画の音は出さない
/// </summary>
public class SlideShowSettings
{
    public double DisplaySeconds { get; set; } = 6;
    public int MotionStrength { get; set; } = 5;      // 0..10
    public bool Shuffle { get; set; } = true;
    public bool IncludeSubfolders { get; set; } = true;
    /// <summary>true: 動画は最後まで再生 / false: 表示秒数だけ再生</summary>
    public bool VideoFullLength { get; set; } = true;
    /// <summary>次に出すとき true: 続きから / false: 最初から</summary>
    public bool Resume { get; set; } = true;
    public bool AutoRotate { get; set; } = true;
    public bool AutoRotateAi { get; set; } = false;

    public SlideShowSettings Clone() => (SlideShowSettings)MemberwiseClone();

    /// <summary>再生部品に渡す設定。止めるまで繰り返し、OSD は出さない、動画の音は出さない</summary>
    public IkeSlideShow.SlideShowOptions ToOptions() => new()
    {
        DisplaySeconds  = DisplaySeconds,
        MotionStrength  = MotionStrength,
        Shuffle         = Shuffle,
        Repeat          = true,
        PlayVideoSound  = false,
        VideoFullLength = VideoFullLength,
        AutoRotate      = AutoRotate,
        AutoRotateAi    = AutoRotateAi,
        ShowOsd         = false,
    };

    /// <summary>全体設定に出す要約（例: 6秒・動き5・シャッフル・自動回転）</summary>
    public string Summary()
    {
        var parts = new List<string>
        {
            L.F("Str_SlideShow_SumSeconds", DisplaySeconds.ToString("0.#")),
            L.F("Str_SlideShow_SumMotion", MotionStrength),
            L.S(Shuffle ? "Str_SlideShow_Shuffle" : "Str_SlideShow_NameOrder"),
        };
        if (AutoRotate) parts.Add(L.S(AutoRotateAi ? "Str_SlideShow_SumRotateAi" : "Str_SlideShow_SumRotate"));
        return string.Join(L.S("Str_SlideShow_SumSep"), parts);
    }
}
