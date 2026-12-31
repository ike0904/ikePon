using System.IO;
using System.Text.Json;

namespace ikePon.Model;

public class AppSettings
{
    private static readonly string SettingsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ikePon", "settings.json");

    public float LongFadeDuration { get; set; } = 2.0f;
    public int PreloadThresholdSeconds { get; set; } = 10;
    // 音声出力: true = WASAPI 排他モード、false = 共有モード（Windows のミキサー経由）
    // 音声出力ドライバ: 空 = WASAPI、それ以外 = その名前の ASIO ドライバ（v3.2.9〜）
    public string AudioOutputDriver { get; set; } = "";
    public bool AudioOutputExclusive { get; set; } = true;
    // 音声出力のバッファ長（ms）。短いほど反応が速いが、USB DAC などでは音が途切れやすい
    public int AudioBufferMs { get; set; } = 30;
    // 排他モードの駆動方式: true = ドライバの合図（イベント）を待つ、false = 一定間隔で空きを確認（ポーリング）
    public bool AudioEventSync { get; set; } = true;
    public bool PaSeparateMode { get; set; } = false;
    // MOV・PIC のパッドにマウスを乗せたら中身を小窓で見せる。パッド詳細設定を開いている間も横に出す（v3.2.16〜）
    public bool PadHoverPreview { get; set; } = true;
    public MovieDisplayMode MovieMode { get; set; } = MovieDisplayMode.Window;
    public int MovieMonitorIndex { get; set; } = 1;
    public bool DisplayOutputActive { get; set; } = false;
    public string MovieStandbyImagePath { get; set; } = "";
    // スタンバイ画像（静止画・動画）の回転（0 / 90 / 180 / 270、右回り。v3.2.11〜、動画は v3.2.12〜。フォルダのスライドショーには効かない）
    public int StandbyRotationDeg { get; set; } = 0;
    // フェードイン時間（パッドのフェードイン・スタンバイ画像のフェードイン共通）。旧スタンバイ画像フェードイン時間の保存値を引き継ぐ
    [System.Text.Json.Serialization.JsonPropertyName("StandbyFadeInDuration")]
    public float FadeInDuration { get; set; } = 1.0f;
    public bool StandbyFadeIn { get; set; } = true;
    // STANDBY PIC を OFF にしたとき、スタンバイ画像をフェードアウトで消す（時間は全体設定のフェードアウト時間、v2.9.3〜）
    public bool StandbyFadeOut { get; set; } = true;
    // スライドショー（スタンバイ画像のフォルダ・パッドのフォルダで共通、v2.9.2〜）
    public SlideShowSettings SlideShow { get; set; } = new();
    public double? MovieWindowX { get; set; }
    public double? MovieWindowY { get; set; }
    public double? MovieWindowWidth { get; set; }
    public double? MovieWindowHeight { get; set; }
    public double InterLockMs { get; set; } = 100;
    public double? WindowWidth { get; set; } = null;
    public double? WindowHeight { get; set; } = null;
    public string LastSelectedResourceDirectory { get; set; } = "";
    public string SelectedMidiDeviceName { get; set; } = "";
    public MidiInputMode MidiInputMode { get; set; } = MidiInputMode.Pad;
    public int MidiOctaveOffset { get; set; } = 0;  // キーボードモード: 受信ノートに加算するオクターブ数（-2〜+2）
    public TalkButtonMode TalkButtonMode { get; set; } = TalkButtonMode.Toggle;  // M キー・フットスイッチ(CC64) 共通
    public List<string> RecentProjectFiles { get; set; } = [];

    public const int MaxRecentProjectFiles = 10;

    /// <summary>最近使ったファイルの先頭に追加する（重複は除去、最大 10 件）。</summary>
    public void AddRecentProjectFile(string path)
    {
        RecentProjectFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentProjectFiles.Insert(0, path);
        if (RecentProjectFiles.Count > MaxRecentProjectFiles)
            RecentProjectFiles.RemoveRange(MaxRecentProjectFiles, RecentProjectFiles.Count - MaxRecentProjectFiles);
    }
    public string Language { get; set; } = "ja";
    // 設定画面の前回の位置（キー: 画面の名前。メインウィンドウのモニターの作業領域からのずれ、v3.2.2〜）
    public Dictionary<string, DialogPosition> DialogPositions { get; set; } = [];

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public class DialogPosition
{
    public int X { get; set; }
    public int Y { get; set; }
}

public enum MidiInputMode
{
    Pad,       // パッドコントローラ（従来のノート/CC マッピング）
    Keyboard,       // MIDI キーボード（C3〜C7 マッピング）
    KeyboardSimple  // MIDI キーボード（シンプル）: パッド 1〜16 と ALL CUT/ALL FADE/PAUSE のみ。CC 無効
}

public enum TalkButtonMode
{
    Toggle,    // 押すたびに TALK ON/OFF 切り替え
    Momentary  // 押している間だけ TALK ON（M キー・フットスイッチ）
}

public enum MovieDisplayMode
{
    AudioOnly,
    Window,
    FullScreen
}
