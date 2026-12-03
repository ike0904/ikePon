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
    public bool PaSeparateMode { get; set; } = false;
    public MovieDisplayMode MovieMode { get; set; } = MovieDisplayMode.Window;
    public int MovieMonitorIndex { get; set; } = 1;
    public bool DisplayOutputActive { get; set; } = false;
    public string MovieStandbyImagePath { get; set; } = "";
    public float StandbyFadeInDuration { get; set; } = 1.0f;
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

public enum MidiInputMode
{
    Pad,       // パッドコントローラ（従来のノート/CC マッピング）
    Keyboard   // MIDI キーボード（次フェーズで実装予定）
}

public enum MovieDisplayMode
{
    AudioOnly,
    Window,
    FullScreen
}
