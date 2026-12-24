namespace ikePon.Model;

public class PadSettings
{
    public string? FilePath { get; set; }
    public AudioCategory Category { get; set; } = AudioCategory.BGM;
    public float PadGain { get; set; } = 1.0f;
    public string? CustomLabel { get; set; }
    public float StartPositionSec { get; set; } = 0f;
    public float EndPositionSec { get; set; } = -1f; // -1 = end of file
    public AfterPlaybackBehavior AfterPlayback { get; set; } = AfterPlaybackBehavior.Stop;
    public string? PadBackgroundColor { get; set; }  // null = default (#3C3C3C)
    public TapBehavior TapBehavior { get; set; } = TapBehavior.Stop;
    public float LoopStartSec { get; set; } = -1f; // -1 = loop from StartPositionSec
    /// <summary>
    /// 連続再生（v2.2.1〜）がループ設定のパッドに来たとき true。そのときだけループせず 1 回再生して終える（保存しない）。
    /// 手で再生したとき・「最後まで再生した後」を変えたときに false に戻す。
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SuppressLoop { get; set; }

    /// <summary>再生に使う「最後まで再生した後」（連続再生中のループ設定は「そのまま終了」として扱う）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public AfterPlaybackBehavior EffectiveAfterPlayback =>
        SuppressLoop && AfterPlayback == AfterPlaybackBehavior.Loop ? AfterPlaybackBehavior.Stop : AfterPlayback;

    public bool FadeIn { get; set; } = false; // 再生開始時にフェードイン（時間は全体設定で一括指定）
    // 終わるときにフェードアウト（時間は全体設定で一括指定、v2.1.2〜）。
    // 「そのまま終了」では終了位置でちょうど消えるように、タップでの停止ではその場からフェードアウトする
    public bool FadeOut { get; set; } = false;

    /// <summary>v2.1.1 以前の形式（終了時の挙動 = フェードアウト、再生中タップ = カットアウト）を現行形式に変換する。</summary>
    public void MigrateLegacyFade()
    {
        if (AfterPlayback == AfterPlaybackBehavior.FadeOut)
        {
            AfterPlayback = AfterPlaybackBehavior.Stop;
            FadeOut = true;
        }
        if (TapBehavior == TapBehavior.CutOut)
            TapBehavior = TapBehavior.Stop;
    }

    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif" };

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".avi", ".wmv" };

    /// <summary>「そのまま終了」でのフェードアウトが、再生開始位置（フェードイン ON ならフェードインの終わり）と
    /// 重ならずに収まるか。終了位置もファイル長も分からないときは true。</summary>
    public static bool FadeOutFits(float startSec, float endSec, float totalSec, bool fadeIn, float fadeInSec, float fadeOutSec)
    {
        float end = endSec > 0f ? endSec : totalSec;
        if (end <= 0f) return true;
        float minStart = Math.Max(0f, startSec) + (fadeIn ? fadeInSec : 0f);
        return end - fadeOutSec >= minStart - 0.001f;
    }

    public static bool IsImagePath(string? path) =>
        !string.IsNullOrEmpty(path) && ImageExts.Contains(System.IO.Path.GetExtension(path));

    public static bool IsVideoPath(string? path) =>
        !string.IsNullOrEmpty(path) && VideoExts.Contains(System.IO.Path.GetExtension(path));

    /// <summary>動画パッド（MOV、または PIC＝音無し動画）なら true。静止画は含まない。</summary>
    public bool IsVideo =>
        !IsImagePath(FilePath) && (Category == AudioCategory.Movie || Category == AudioCategory.Picture);

    /// <summary>開始位置と終了位置が同じ動画（MOV / PIC 動画）＝そのフレームで止めて静止画のように見せる。
    /// 「最後まで再生した後」は最終フレームで止める固定。終了位置 0 は「終了位置なし」と区別できないため対象外。</summary>
    public bool IsStillFrame => IsStillFramePos(StartPositionSec, EndPositionSec) && IsVideo;

    public static bool IsStillFramePos(float startSec, float endSec) =>
        endSec > 0f && Math.Abs(endSec - startSec) < 0.005f;

    /// <summary>静止画ファイルは PIC、動画・静止画以外のファイルが PIC になっていれば MOV に補正する。
    /// 動画ファイルは PIC（音無し動画）も可。</summary>
    public void NormalizeCategory()
    {
        if (IsImagePath(FilePath))
            Category = AudioCategory.Picture;
        else if (Category == AudioCategory.Picture && !string.IsNullOrEmpty(FilePath) && !IsVideoPath(FilePath))
            Category = AudioCategory.Movie;
    }

    // カテゴリ切り替え時に、切り替え前カテゴリの「最後まで再生した後」「再生中タップ」を覚えておく（保存しない）。
    // 一周して戻ってきたときに元の状態を復元するため。
    private Dictionary<AudioCategory, (AfterPlaybackBehavior after, TapBehavior tap)>? _categoryMemory;

    /// <summary>カテゴリを切り替え、カテゴリごとの再生設定を保存・復元する。
    /// 初めてのカテゴリでは、そのカテゴリで使えない設定のみ既定値に補正する（PIC 動画は Loop が既定）。</summary>
    public void SwitchCategory(AudioCategory newCat)
    {
        if (newCat == Category) return;
        _categoryMemory ??= new();
        _categoryMemory[Category] = (AfterPlayback, TapBehavior);
        Category = newCat;

        if (_categoryMemory.TryGetValue(newCat, out var mem))
        {
            AfterPlayback = mem.after;
            TapBehavior   = mem.tap;
        }
        else if (newCat == AudioCategory.Picture && !IsImagePath(FilePath))
        {
            AfterPlayback = AfterPlaybackBehavior.Loop;
        }
        FixForCategory();
    }

    /// <summary>指定カテゴリで最後に使っていた「最後まで再生した後」「再生中タップ」を返す（記憶がなければ false）。</summary>
    public bool TryGetCategoryMemory(AudioCategory cat, out AfterPlaybackBehavior after, out TapBehavior tap)
    {
        after = AfterPlaybackBehavior.Stop; tap = TapBehavior.Stop;
        if (_categoryMemory == null || !_categoryMemory.TryGetValue(cat, out var mem)) return false;
        (after, tap) = mem;
        return true;
    }

    /// <summary>現在のカテゴリで選択できない「最後まで再生した後」「再生中タップ」を補正する。</summary>
    public void FixForCategory()
    {
        bool isVideo = IsVideo;
        // 開始位置＝終了位置は動画のみ。動画以外になったら終了位置を外す。動画なら最終フレームで止める固定
        if (!isVideo && EndPositionSec > 0f && EndPositionSec <= StartPositionSec + 0.005f)
            EndPositionSec = -1f;
        if (IsStillFrame)
            AfterPlayback = AfterPlaybackBehavior.FreezeLastFrame;
        if (AfterPlayback == AfterPlaybackBehavior.FreezeLastFrame && !isVideo)
            AfterPlayback = AfterPlaybackBehavior.Stop;
        if (AfterPlayback == AfterPlaybackBehavior.Loop && Category == AudioCategory.SE)
            AfterPlayback = AfterPlaybackBehavior.Stop;
        if (TapBehavior == TapBehavior.PauseResume && (Category == AudioCategory.SE || IsImagePath(FilePath)))
            TapBehavior = TapBehavior.Stop;
    }

    public PadSettings Clone() => new()
    {
        FilePath = FilePath,
        Category = Category,
        PadGain = PadGain,
        CustomLabel = CustomLabel,
        StartPositionSec = StartPositionSec,
        EndPositionSec = EndPositionSec,
        AfterPlayback = AfterPlayback,
        PadBackgroundColor = PadBackgroundColor,
        TapBehavior = TapBehavior,
        LoopStartSec = LoopStartSec,
        FadeIn = FadeIn,
        FadeOut = FadeOut,
        _categoryMemory = _categoryMemory == null ? null : new(_categoryMemory),
    };
}
