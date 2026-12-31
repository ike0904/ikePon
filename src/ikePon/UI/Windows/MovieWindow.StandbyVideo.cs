using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ikePon.Model;

namespace ikePon.UI.Windows;

// スタンバイ動画（v3.2.12〜）。全体設定のスタンバイ画像に動画ファイルを入れたとき、音を出さずにループで流す。
// パッドの動画（VLC の映像面）とは別に、スライドショーと同じく WPF の MediaElement を _fgStandbyLayer の一番下に置く
// （映像面を取り合わないので、パッドの動画が終わればそのままスタンバイ動画に戻る）。フェードは静止画と同じく SetStandbyImageOpacity で行う
public partial class MovieWindow
{
    private MediaElement? _standbyVideo;
    private string? _standbyVideoPath;
    // 隠すときは止めて閉じ、戻るときに開き直して続きの位置から流す（v3.2.27〜。一時停止して隠したものを再開すると、
    // パッドの映像のあと止まった絵のままになることがあった）
    private bool _standbyNeedsOpen;
    private TimeSpan _standbyResumePos;
    private readonly RotateTransform _standbyVideoRotate = new();

    /// <summary>スタンバイ動画を出す。同じ動画を出し直すときは止めたところから続ける</summary>
    private void ShowStandbyVideo(string path)
    {
        StandbyImage.Source = null;
        if (_fgStandbyImage != null) _fgStandbyImage.Source = null;

        // 動画の回転指定（iPhone の縦動画など。MediaElement は無視するため自前で回す）＋全体設定の回転
        _standbyVideoRotate.Angle = (IkeSlideShow.VideoRotation.Read(path) + PadSettings.NormalizeRotation(_settings.StandbyRotationDeg)) % 360;

        if (_standbyVideo == null)
        {
            _standbyVideo = new MediaElement
            {
                LoadedBehavior   = MediaState.Manual,
                UnloadedBehavior = MediaState.Manual,
                Stretch          = Stretch.Uniform,
                IsMuted          = true, // PIC 扱い（音は出さない）
                LayoutTransform  = _standbyVideoRotate,
                IsHitTestVisible = false,
            };
            // ループ: 終わったら頭に戻す
            _standbyVideo.MediaEnded  += (_, _) => { if (_standbyVideo == null) return; _standbyVideo.Position = TimeSpan.Zero; _standbyVideo.Play(); };
            _standbyVideo.MediaFailed += (_, e) => Logger.Log($"[MW] Standby video failed: {_standbyVideoPath} ({e.ErrorException?.Message})");
            // 開き直したときは続きの位置から
            _standbyVideo.MediaOpened += (_, _) =>
            {
                if (_standbyVideo == null) return;
                if (_standbyResumePos > TimeSpan.Zero) _standbyVideo.Position = _standbyResumePos;
                _standbyVideo.Play();
            };
        }
        if (!string.Equals(_standbyVideoPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _standbyVideoPath = path;
            _standbyResumePos = TimeSpan.Zero;
            _standbyNeedsOpen = false;
            _standbyVideo.Source = new Uri(path);
            Logger.Log($"[MW] Standby video: {path} rotation={_standbyVideoRotate.Angle}");
        }
        else if (_standbyNeedsOpen)
        {
            _standbyNeedsOpen = false;
            _standbyVideo.Source = new Uri(path); // 閉じてあるので開き直す（MediaOpened で続きの位置へ）
            Logger.Log($"[MW] Standby video reopen at {_standbyResumePos.TotalSeconds:F1}s");
        }
        _standbyVideo.Opacity = _fgStandbyImage?.Opacity ?? StandbyImage.Opacity;
        if (_standbyVideo.Parent is Panel old && old != SlideShowHost) old.Children.Remove(_standbyVideo);
        if (_standbyVideo.Parent == null) SlideShowHost.Children.Insert(0, _standbyVideo); // 静止画（_fgStandbyImage）より下
        _standbyVideo.Visibility = Visibility.Visible;
        _standbyVideo.Play();
    }

    /// <summary>スタンバイ動画を隠して止める（位置を覚えて閉じる。次に出すときは開き直して続きから）</summary>
    private void HideStandbyVideo()
    {
        if (_standbyVideo == null || _standbyVideo.Visibility != Visibility.Visible) return;
        _standbyResumePos = _standbyVideo.Position;
        _standbyVideo.Stop();
        _standbyVideo.Close();
        _standbyVideo.Source = null;
        _standbyNeedsOpen = true;
        _standbyVideo.Visibility = Visibility.Collapsed;
    }

    /// <summary>スタンバイ動画をやめて片付ける（別のスタンバイにしたとき・窓を閉じるとき）</summary>
    private void StopStandbyVideo()
    {
        if (_standbyVideo == null) return;
        _standbyVideo.Stop();
        _standbyVideo.Close();
        if (_standbyVideo.Parent is Panel p) p.Children.Remove(_standbyVideo);
        _standbyVideo = null;
        _standbyVideoPath = null;
        _standbyNeedsOpen = false;
        _standbyResumePos = TimeSpan.Zero;
    }

    private bool StandbyVideoShown => _standbyVideo != null && _standbyVideo.Visibility == Visibility.Visible;

    /// <summary>CacheFgWin で _fgStandbyLayer ができたら、WPF 側の StandbyLayer にあったスタンバイ動画を移す</summary>
    private void MoveStandbyVideoToFgLayer()
    {
        if (_standbyVideo == null || _fgStandbyLayer == null || _standbyVideo.Parent == _fgStandbyLayer) return;
        if (_standbyVideo.Parent is Panel p) p.Children.Remove(_standbyVideo);
        _fgStandbyLayer.Children.Insert(0, _standbyVideo);
    }
}
