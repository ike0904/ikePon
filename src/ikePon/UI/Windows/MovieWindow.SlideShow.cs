using System.IO;
using System.Windows;
using System.Windows.Controls;
using IkeSlideShow;

namespace ikePon.UI.Windows;

// スライドショー（v2.9.2〜）。スタンバイ画像にフォルダを指定したとき・フォルダのパッドで、
// 静止画の代わりにイケスライドショーの再生部品（SlideShowView）を _fgStandbyLayer の一番下に表示する。
// ikePon では PIC 扱い（動画の音は出さない）。フェードは静止画と同じく SetStandbyImageOpacity で行う
public partial class MovieWindow
{
    /// <summary>「続きから」のために取っておくスライドショーの数（フォルダごと）</summary>
    private const int MaxKeptSlideShows = 4;

    private readonly Dictionary<string, SlideShowView> _slideShows = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _slideShowRecent = new(); // 古い順
    private SlideShowView? _slide;
    private string? _slideFolder;

    /// <summary>表示中のスライドショーの番目が変わった（フォルダ, 番目, 枚数）。表示をやめたときは (null, 0, 0)</summary>
    public event Action<string?, int, int>? SlideShowPositionChanged;

    /// <summary>表示中のスライドショーのフォルダ（表示していなければ null）</summary>
    public string? CurrentSlideShowFolder => _slideFolder;

    public static bool IsSlideShowFolder(string? path) => !string.IsNullOrEmpty(path) && Directory.Exists(path);

    private Panel SlideShowHost => (Panel?)_fgStandbyLayer ?? StandbyLayer;

    /// <summary>
    /// フォルダのスライドショーを表示する。「続きから」なら前回の続き、「最初から」なら 1 枚目から。
    /// 写真・動画が 1 つもなければ false
    /// </summary>
    private bool ShowSlideShow(string folder)
    {
        StandbyImage.Source = null;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = null;

        // 同じフォルダを表示中ならそのまま（スタンバイ画像の読み直しなど）
        if (_slide != null && string.Equals(_slideFolder, folder, StringComparison.OrdinalIgnoreCase))
        {
            _slide.Resume();
            return true;
        }
        HideSlideShow();

        if (!_settings.SlideShow.Resume || !_slideShows.TryGetValue(folder, out var view))
        {
            DropSlideShow(folder);
            var items = MediaScanner.Scan(folder, _settings.SlideShow.IncludeSubfolders);
            if (items.Count == 0)
            {
                Logger.Log($"[SlideShow] no photos/videos: {folder}");
                return false;
            }
            view = new SlideShowView(_settings.SlideShow.ToOptions(), items);
            // 1 周したらフォルダを読み直す（再生中に追加・削除した写真を次の周から反映）
            bool sub = _settings.SlideShow.IncludeSubfolders;
            view.Rescan = () => MediaScanner.Scan(folder, sub);
            var v = view;
            v.PositionChanged += pos =>
            {
                if (_slide == v) SlideShowPositionChanged?.Invoke(_slideFolder, pos, v.Count);
            };
            _slideShows[folder] = view;
            Logger.Log($"[SlideShow] new: {folder} items={items.Count} shuffle={_settings.SlideShow.Shuffle}");
        }
        _slideShowRecent.Remove(folder);
        _slideShowRecent.Add(folder);
        while (_slideShowRecent.Count > MaxKeptSlideShows) DropSlideShow(_slideShowRecent[0]);

        _slide = view;
        _slideFolder = folder;
        view.Opacity = _fgStandbyImage?.Opacity ?? StandbyImage.Opacity;
        if (view.Parent is Panel old && old != SlideShowHost) old.Children.Remove(view);
        if (view.Parent == null) SlideShowHost.Children.Insert(0, view); // 静止画（_fgStandbyImage）より下
        view.Start();
        view.Resume();
        SlideShowPositionChanged?.Invoke(folder, view.Position, view.Count);
        return true;
    }

    /// <summary>スライドショーを隠して一時停止する（「続きから」のために取っておく）</summary>
    private void HideSlideShow()
    {
        if (_slide == null) return;
        _slide.Pause();
        if (_slide.Parent is Panel p) p.Children.Remove(_slide);
        _slide = null;
        _slideFolder = null;
        SlideShowPositionChanged?.Invoke(null, 0, 0);
    }

    private void DropSlideShow(string folder)
    {
        _slideShowRecent.Remove(folder);
        if (!_slideShows.Remove(folder, out var view)) return;
        if (view == _slide) HideSlideShow();
        view.Stop();
        if (view.Parent is Panel p) p.Children.Remove(view);
    }

    /// <summary>
    /// 取っておいたスライドショーをすべて止める（設定を変えたとき・窓を閉じるとき）。
    /// reshow なら表示中だったフォルダを新しい設定で出し直す
    /// </summary>
    public void ResetSlideShows(bool reshow = true)
    {
        string? showing = _slideFolder;
        foreach (var folder in _slideShows.Keys.ToList()) DropSlideShow(folder);
        if (reshow && showing != null && IsLoaded) ShowSlideShow(showing);
    }

    /// <summary>表示中のスライドショーを index 番目（1〜）から再生する</summary>
    public void SlideShowJumpTo(int index) => _slide?.JumpTo(index);

    /// <summary>CacheFgWin で _fgStandbyLayer ができたら、WPF 側の StandbyLayer にあったスライドショーを移す</summary>
    private void MoveSlideShowToFgLayer()
    {
        if (_slide == null || _fgStandbyLayer == null || _slide.Parent == _fgStandbyLayer) return;
        if (_slide.Parent is Panel p) p.Children.Remove(_slide);
        _fgStandbyLayer.Children.Insert(0, _slide);
    }
}
