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
    public bool FadeIn { get; set; } = false; // 再生開始時にフェードイン（時間は全体設定で一括指定）
    // 終わるときにフェードアウト（時間は全体設定で一括指定、v2.1.2〜）。
    // 「そのまま終了」では終了位置でちょうど消えるように、タップでの停止ではその場からフェードアウトする
    // 初期値は ON（v3.2.8〜。空きパッドも ON にしておき、ファイルを入れたときに収まらなければ OFF にする）
    public bool FadeOut { get; set; } = true;

    /// <summary>終わり方が「そのまま終了」と同じか（そのまま終了・次の同じカテゴリを再生）。終了位置のフェードアウトもこのとき効く。</summary>
    public bool StopsAtEnd => AfterPlayback is AfterPlaybackBehavior.Stop or AfterPlaybackBehavior.PlayNext;

    /// <summary>v3.2.12 までの「MOV で開始位置＝終了位置」の静止画は、PIC の「動画を静止画にする」に変換する（v3.2.13〜 静止画は PIC だけ）</summary>
    public void MigrateMovieStillFrame()
    {
        if (Category == AudioCategory.Movie && !IsImagePath(FilePath) && !string.IsNullOrEmpty(FilePath)
            && IsStillFramePos(StartPositionSec, EndPositionSec))
            Category = AudioCategory.Picture;
    }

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
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif", ".heic", ".heif" };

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

    /// <summary>静止画ファイル、またはスライドショーのフォルダ（v2.9.2〜。PIC 扱い）なら true</summary>
    public static bool IsImagePath(string? path) =>
        !string.IsNullOrEmpty(path) && (ImageExts.Contains(System.IO.Path.GetExtension(path)) || IsSlideShowPath(path));

    /// <summary>スライドショーのフォルダ（パッドにフォルダを入れたとき、v2.9.2〜）なら true</summary>
    public static bool IsSlideShowPath(string? path) =>
        !string.IsNullOrEmpty(path) && System.IO.Directory.Exists(path);

    /// <summary>パッドのファイル（またはスライドショーのフォルダ）があるか</summary>
    public static bool PathExists(string? path) =>
        !string.IsNullOrEmpty(path) && (System.IO.File.Exists(path) || System.IO.Directory.Exists(path));

    public static bool IsVideoPath(string? path) =>
        !string.IsNullOrEmpty(path) && VideoExts.Contains(System.IO.Path.GetExtension(path));

    /// <summary>動画パッド（MOV、または PIC＝音無し動画）なら true。静止画は含まない。</summary>
    public bool IsVideo =>
        !IsImagePath(FilePath) && (Category == AudioCategory.Movie || Category == AudioCategory.Picture);

    /// <summary>「動画を静止画にする」の PIC の動画＝開始位置のフレームで止めて静止画のように見せる。
    /// 中では終了位置を開始位置と同じにして持つ（先頭（0:00.00）で止めるときは StillFrameAtZeroEndSec。終了位置 0 は「終了位置なし」のため、v3.0.9〜）。
    /// 「最後まで再生した後」は最終フレームで止める固定。v3.2.13〜 作れるのはチェックボックスだけ（開始位置と終了位置を手で同じにしても静止画にはしない）・PIC だけ</summary>
    public bool IsStillFrame => IsStillFramePos(StartPositionSec, EndPositionSec) && IsVideo && Category == AudioCategory.Picture;

    /// <summary>先頭（0:00.00）で止める静止画の終了位置（v3.0.9〜）。表示は 0:00.00</summary>
    public const float StillFrameAtZeroEndSec = 0.001f;

    public static bool IsStillFramePos(float startSec, float endSec) =>
        endSec > 0f && Math.Abs(endSec - startSec) < 0.005f;

    /// <summary>静止画ファイルは PIC、動画・静止画以外のファイルが PIC になっていれば MOV に補正する。
    /// 動画ファイルは PIC（音無し動画）も可。</summary>
    public void NormalizeCategory()
    {
        if (IsImagePath(FilePath))
        {
            Category = AudioCategory.Picture;
            // スライドショーには開始位置・表示時間がない（v2.9.4〜）。終わり方は「再生終了位置での挙動」で決まる（v2.9.5〜）
            // （ループ＝止めるまで繰り返す、そのまま終了・次のPICを再生＝1 周で終わる）
            if (IsSlideShowPath(FilePath))
            {
                StartPositionSec = 0f;
                EndPositionSec   = -1f;
            }
        }
        else if (Category == AudioCategory.Picture && !string.IsNullOrEmpty(FilePath) && !IsVideoPath(FilePath))
            Category = AudioCategory.Movie;
    }

    // カテゴリ切り替え時に、切り替え前カテゴリの「最後まで再生した後」「再生中タップ」を覚えておく（保存しない）。
    // 一周して戻ってきたときに元の状態を復元するため。
    private Dictionary<AudioCategory, (AfterPlaybackBehavior after, TapBehavior tap)>? _categoryMemory;

    /// <summary>カテゴリを切り替え、カテゴリごとの再生設定を保存・復元する。
    /// 初めてのカテゴリでは、そのカテゴリで使えない設定のみ既定値に補正する（v2.3.16〜 PIC 動画もループを既定にしない）。</summary>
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
        // 開始位置＝終了位置（動画を静止画にする）は PIC の動画のみ。それ以外になったら終了位置を外す（v3.2.13〜 MOV も）。静止画なら最終フレームで止める固定
        if ((!isVideo || Category != AudioCategory.Picture) && EndPositionSec > 0f && EndPositionSec <= StartPositionSec + 0.005f)
            EndPositionSec = -1f;
        if (IsStillFrame)
            AfterPlayback = AfterPlaybackBehavior.FreezeLastFrame;
        if (AfterPlayback == AfterPlaybackBehavior.FreezeLastFrame && !isVideo)
            AfterPlayback = AfterPlaybackBehavior.Stop;
        // 静止画にループはない（v2.3.16〜。空の PIC パッドに静止画を入れたときなど）
        if (AfterPlayback == AfterPlaybackBehavior.Loop && IsImagePath(FilePath) && !IsSlideShowPath(FilePath))
            AfterPlayback = AfterPlaybackBehavior.Stop;
        if ((AfterPlayback is AfterPlaybackBehavior.Loop or AfterPlaybackBehavior.PlayNext) && Category == AudioCategory.SE)
            AfterPlayback = AfterPlaybackBehavior.Stop;
        if (TapBehavior == TapBehavior.PauseResume && (Category == AudioCategory.SE || IsImagePath(FilePath)))
            TapBehavior = TapBehavior.Stop;
    }

    /// <summary>映像の回転（時計回り 0 / 90 / 180 / 270。MOV・PIC の動画と静止画、v3.0.2〜）。静止画は EXIF の向きを直した上に足す</summary>
    public int RotationDeg { get; set; }

    /// <summary>0 / 90 / 180 / 270 にそろえる</summary>
    public static int NormalizeRotation(int deg) => ((int)Math.Round(deg / 90.0) * 90 % 360 + 360) % 360;

    /// <summary>ほかの設定の中身をそのまま写す（詳細設定の試聴で仮に入れた値を戻す、v3.0.13〜）</summary>
    public void CopyFrom(PadSettings o)
    {
        FilePath = o.FilePath;
        Category = o.Category;
        PadGain = o.PadGain;
        CustomLabel = o.CustomLabel;
        StartPositionSec = o.StartPositionSec;
        EndPositionSec = o.EndPositionSec;
        AfterPlayback = o.AfterPlayback;
        PadBackgroundColor = o.PadBackgroundColor;
        TapBehavior = o.TapBehavior;
        LoopStartSec = o.LoopStartSec;
        FadeIn = o.FadeIn;
        FadeOut = o.FadeOut;
        RotationDeg = o.RotationDeg;
        _categoryMemory = o._categoryMemory == null ? null : new(o._categoryMemory);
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
        RotationDeg = RotationDeg,
        _categoryMemory = _categoryMemory == null ? null : new(_categoryMemory),
    };
}
