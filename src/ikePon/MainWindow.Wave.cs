using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ikePon.Audio;
using ikePon.Controller;
using ikePon.Model;
using ikePon.UI.Controls;

namespace ikePon;

/// <summary>
/// 波形表示（v2.5.3〜）。最後に再生した、または右クリック・設定を変えた BGM / MOV のパッドを出し続ける（PIC・SE では変えない）。
/// 起動直後・新規・読み込みの直後は何も出さない。再生中は再生位置の線と残り時間を出し、線が画面の外に出たらページを送る。
/// </summary>
public partial class MainWindow
{
    private int _waveKey = -1;              // 波形に出しているパッド（全バンク通しの key）。-1 = なし
    private float[]? _waveSamples;          // 出しているサンプル（読み直し・ファイルの入れ替えを見分ける）
    private string? _waveTitleKey;          // タイトルの描き直しを減らす
    private readonly ConditionalWeakTable<float[], WavePeaks> _wavePeaks = new(); // サンプルが消えればピークも消える

    private static readonly SolidColorBrush BrushWaveCatBgm   = Frozen(Color.FromRgb(0x3A, 0x7F, 0xC1)); // パッドの BGM バッジと同じ
    private static readonly SolidColorBrush BrushWaveCatMovie = Frozen(Color.FromRgb(0x9A, 0x4A, 0xCC)); // パッドの MOV バッジと同じ

    private static bool IsWaveTarget(PadSettings? pad) =>
        pad != null && !string.IsNullOrEmpty(pad.FilePath) && !PadSettings.IsImagePath(pad.FilePath)
        && pad.Category is AudioCategory.BGM or AudioCategory.Movie;

    private void WireWave()
    {
        WaveView.SeekRequested += (_, sec) => SeekWave(sec);
        WaveView.ViewChanged   += (_, _) => { if (WaveView.IsMouseOver) ShowPadHint(WaveHint()); };
        WaveView.MouseEnter    += (_, _) => ShowPadHint(WaveHint());
        WaveView.MouseLeave    += (_, _) => ShowPadHint(null);
        WaveScrollLeft.Click  += (_, _) => WaveView.ScrollBy(-0.5);
        WaveScrollRight.Click += (_, _) => WaveView.ScrollBy(0.5);
        WaveZoomOut.Click     += (_, _) => WaveView.ZoomBy(0.5, WavePlayAnchor());
        WaveZoomIn.Click      += (_, _) => WaveView.ZoomBy(2, WavePlayAnchor());
        // ◀ ▶ − + の説明（v2.5.6〜。押せないときのボタンはマウスを受けないので、並びの UniformGrid で位置から判断する）
        WaveButtons.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(WaveButtons);
            bool right = p.X >= WaveButtons.ActualWidth / 2, bottom = p.Y >= WaveButtons.ActualHeight / 2;
            ShowPadHint(L.S((bottom, right) switch
            {
                (false, false) => "Str_Hint_WaveLeft",
                (false, true)  => "Str_Hint_WaveRight",
                (true, false)  => "Str_Hint_WaveZoomOut",
                _              => "Str_Hint_WaveZoomIn",
            }));
        };
        WaveButtons.MouseLeave += (_, _) => ShowPadHint(null);
        WaveView.MarkerChanged       += (_, a) => ApplyWaveMarker(a.marker, a.sec);
        WaveView.MarkerMenuRequested += (_, sec) => ShowWaveMarkerMenu(sec);
    }

    private string? WaveHint() =>
        WaveView.HasData ? L.F("Str_Hint_Wave", FormatZoom(WaveView.ZoomFactor)) : null;

    private static string FormatZoom(double z) => z < 9.95 ? $"×{z:0.#}" : $"×{z:0}";

    /// <summary>拡大・縮小の中心（再生中で線が見えていれば線、そうでなければ画面の真ん中）。</summary>
    private double? WavePlayAnchor()
    {
        if (_waveKey < 0) return null;
        var src = SrcAt(_waveKey);
        return src.State != PadPlayState.Idle ? WavePlaySec(src) : null;
    }

    /// <summary>このパッドを波形に出す（BGM / MOV だけ。PIC・SE・空のパッドでは変えない）。</summary>
    private void NoteWavePad(int key)
    {
        if (key < 0 || !IsWaveTarget(PadAt(key)) || key == _waveKey) return;
        _waveKey = key;
        _waveSamples = null;
        _waveTitleKey = null;
        UpdateWave();
    }

    private void NoteWavePadIndex(int padIndex) => NoteWavePad(ViewKey(padIndex));

    private void ClearWave()
    {
        _waveKey = -1;
        _waveSamples = null;
        _waveTitleKey = null;
        WaveView.SetData(null, 0, null, true);
        WaveView.SetPlayhead(double.NaN, false);
        WaveTitle.Inlines.Clear();
        WaveRemainPanel.Visibility = Visibility.Hidden;
        SetWaveButtons(false);
    }

    private void SetWaveButtons(bool on)
    {
        if (WaveZoomIn.IsEnabled == on) return;
        WaveScrollLeft.IsEnabled = WaveScrollRight.IsEnabled = WaveZoomOut.IsEnabled = WaveZoomIn.IsEnabled = on;
    }

    /// <summary>再生位置（秒）。出力の遅れ（バッファの分）を差し引いて、聞こえている位置に合わせる。</summary>
    private double WavePlaySec(PadAudioSource src)
    {
        double sec = src.PlaybackPosition * src.FileTotalSec;
        if (src.State == PadPlayState.Playing || src.State == PadPlayState.FadingOut)
            sec -= _settings.AudioBufferMs / 1000.0;
        return Math.Max(0, sec);
    }

    /// <summary>UI タイマーから毎回呼ぶ（33ms）。</summary>
    private void UpdateWave()
    {
        if (_waveKey < 0) return;
        var pad = PadAt(_waveKey);
        if (!IsWaveTarget(pad)) { ClearWave(); return; } // 削除・カテゴリを PIC / SE に変えた

        var src = SrcAt(_waveKey);
        UpdateWaveTitle(pad!);

        var samples = src.Samples;
        if (!ReferenceEquals(samples, _waveSamples))
        {
            _waveSamples = samples;
            if (samples == null)
                WaveView.SetData(null, 0, L.S("Str_Wave_Loading"), true);
            else if (src.IsSilentVideo)
                WaveView.SetData(null, 0, L.S("Str_Wave_NoAudio"), true);
            else if (_wavePeaks.TryGetValue(samples, out var cached))
                WaveView.SetData(cached, src.FileTotalSec, null, true);
            else
            {
                WaveView.SetData(null, 0, L.S("Str_Wave_Loading"), true);
                int ch = src.WaveFormat.Channels;
                double total = src.FileTotalSec;
                Task.Run(() => WavePeaks.Build(samples, ch)).ContinueWith(t =>
                {
                    if (t.Status != TaskStatus.RanToCompletion) return;
                    Dispatcher.BeginInvoke(() =>
                    {
                        _wavePeaks.AddOrUpdate(samples, t.Result);
                        if (ReferenceEquals(_waveSamples, samples)) WaveView.SetData(t.Result, total, null, true);
                    });
                });
            }
        }
        SetWaveButtons(WaveView.HasData);

        // マーカー（v2.5.4〜）。ループ開始は「再生終了位置での挙動」がループのときだけ（未設定なら開始位置）
        double fileSec = src.FileTotalSec;
        double endSec = pad!.EndPositionSec > 0 ? Math.Min(pad.EndPositionSec, fileSec) : fileSec;
        double loopSec = pad.AfterPlayback == AfterPlaybackBehavior.Loop
            ? (pad.LoopStartSec >= 0 ? pad.LoopStartSec : pad.StartPositionSec) : double.NaN;
        WaveView.SetMarkers(pad.StartPositionSec, endSec, loopSec, editable: !_isLocked);

        bool playing = src.State != PadPlayState.Idle;
        WaveView.CanSeek = playing;
        if (playing)
        {
            double sec = WavePlaySec(src);
            WaveView.SetPlayhead(sec, follow: true);
            double end = pad!.EndPositionSec > 0 ? Math.Min(pad.EndPositionSec, src.FileTotalSec) : src.FileTotalSec;
            int remain = (int)Math.Ceiling(Math.Max(0, end - sec));
            WaveRemain.Text = $"{remain / 60}:{remain % 60:00}";
            WaveRemainPanel.Visibility = Visibility.Visible;
        }
        else
        {
            WaveView.SetPlayhead(double.NaN, false);
            WaveRemainPanel.Visibility = Visibility.Hidden;
        }
    }

    private void UpdateWaveTitle(PadSettings pad)
    {
        int bank = _waveKey / BankData.PadCount, padIdx = _waveKey % BankData.PadCount;
        string name = pad.CustomLabel ?? System.IO.Path.GetFileNameWithoutExtension(pad.FilePath ?? "");
        // 表示していないバンクのパッドなら、バンク名（A〜H）を前に付ける
        string prefix = bank != _playback.ActiveBank ? $"[{BankNames[bank]}] " : "";
        string key = $"{pad.Category}|{prefix}|{padIdx}|{name}";
        if (key == _waveTitleKey) return;
        _waveTitleKey = key;
        bool mov = pad.Category == AudioCategory.Movie;
        WaveTitle.Inlines.Clear();
        WaveTitle.Inlines.Add(new Run(mov ? "MOV" : "BGM")
        {
            Foreground = mov ? BrushWaveCatMovie : BrushWaveCatBgm,
            FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 11
        });
        WaveTitle.Inlines.Add(new Run($"  {prefix}{KeyboardMapper.PadLabels[padIdx]}  {name}"));
    }

    /// <summary>右クリック: 開始 / 終了 / ループ開始をその位置に（ループ開始はループ設定のときだけ選べる）。LOCK 中は出さない。</summary>
    private void ShowWaveMarkerMenu(double sec)
    {
        if (_isLocked || _waveKey < 0) return;
        var pad = PadAt(_waveKey);
        if (pad == null) return;
        var cm = new System.Windows.Controls.ContextMenu();
        void Item(string key, WaveformView.Marker m, bool enabled = true)
        {
            var mi = new System.Windows.Controls.MenuItem { Header = L.S(key), IsEnabled = enabled };
            mi.Click += (_, _) => ApplyWaveMarker(m, sec);
            cm.Items.Add(mi);
        }
        Item("Str_Wave_SetStart", WaveformView.Marker.Start);
        Item("Str_Wave_SetEnd",   WaveformView.Marker.End);
        Item("Str_Wave_SetLoop",  WaveformView.Marker.Loop, pad.AfterPlayback == AfterPlaybackBehavior.Loop);
        cm.Closed += (_, _) => WaveView.SetMenuLine(double.NaN);
        cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        WaveView.SetMenuLine(sec);
        ikePon.UI.MenuCancel.Add(cm); // 一番下に「キャンセル」（v2.5.11〜）
        cm.IsOpen = true;
    }

    /// <summary>開始・終了・ループ開始を変える（Undo 可）。開始と終了は 0.1 秒以上あける。
    /// 終了をファイルの最後に置いたら「終了位置なし」、ループ開始を開始位置に置いたら「開始位置から」に戻す。
    /// 今の再生には効かない（次に出したときから。詳細設定と同じ）。</summary>
    private void ApplyWaveMarker(WaveformView.Marker m, double sec)
    {
        if (_isLocked || _waveKey < 0) return;
        var pad = PadAt(_waveKey);
        if (pad == null) return;
        var src = SrcAt(_waveKey);
        float total = src.FileTotalSec;
        if (total <= 0) return;
        float s = pad.StartPositionSec, e = pad.EndPositionSec, l = pad.LoopStartSec;
        float v = (float)Math.Round(Math.Clamp(sec, 0, total), 2);
        float endEff = e > 0 ? Math.Min(e, total) : total;
        switch (m)
        {
            case WaveformView.Marker.Start:
                if (v > endEff - 0.1f) { SetInfo2Warning(L.S("Str_Info_WaveStartAfterEnd")); return; }
                s = v; break;
            case WaveformView.Marker.End:
                if (v < s + 0.1f) { SetInfo2Warning(L.S("Str_Info_WaveStartAfterEnd")); return; }
                e = v >= total - 0.05f ? -1f : v; break;
            case WaveformView.Marker.Loop:
                if (pad.AfterPlayback != AfterPlaybackBehavior.Loop) return;
                if (v > endEff - 0.1f) { SetInfo2Warning(L.S("Str_Info_WaveLoopAfterEnd")); return; }
                l = Math.Abs(v - s) < 0.01f ? -1f : v; break;
            default: return;
        }
        // 「そのまま終了」でのフェードアウトが開始位置・フェードインと重なるなら変えない（バッジの ON と同じ判定）
        var tmp = pad.Clone();
        tmp.StartPositionSec = s; tmp.EndPositionSec = e; tmp.LoopStartSec = l;
        if (tmp.FadeOut && tmp.StopsAtEnd && !_playback.FadeOutFits(tmp, tmp.FadeIn, total))
        {
            SetInfo2Warning(L.S("Str_Info_FadeOutOverlap"));
            return;
        }
        if (s == pad.StartPositionSec && e == pad.EndPositionSec && l == pad.LoopStartSec) return;
        PushUndo();
        pad.StartPositionSec = s;
        pad.EndPositionSec   = e;
        pad.LoopStartSec     = l;
        int bank = _waveKey / BankData.PadCount, padIdx = _waveKey % BankData.PadCount;
        if (bank == _playback.ActiveBank) ApplyAfterPlaybackToSource(padIdx, pad); // 終了位置のフェードアウトを反映
        MarkDirty();
        UpdateWave();
        Logger.Log($"[MW] Wave marker {m} -> {v:F2}s (key={_waveKey})");
    }

    /// <summary>波形のクリック（再生中だけ）: その位置へシーク。</summary>
    private void SeekWave(double sec)
    {
        if (_waveKey < 0) return;
        var src = SrcAt(_waveKey);
        if (src.State == PadPlayState.Idle || src.FileTotalSec <= 0) return;
        SeekKey(_waveKey, (float)Math.Clamp(sec / src.FileTotalSec, 0, 1));
    }

    /// <summary>波形にマウスが乗っているときの ↑↓（拡大・縮小、Shift で大きく）・←→（スクロール、Shift で大きく）。</summary>
    private bool HandleWaveArrow(Key key, bool shift)
    {
        if (!WaveView.IsMouseOver) return false;
        switch (key)
        {
            case Key.Up:    WaveView.ZoomBy(shift ? 4 : 1.5, WavePlayAnchor()); break;
            case Key.Down:  WaveView.ZoomBy(shift ? 0.25 : 1 / 1.5, WavePlayAnchor()); break;
            case Key.Left:  WaveView.ScrollBy(shift ? -0.5 : -0.1); break;
            case Key.Right: WaveView.ScrollBy(shift ? 0.5 : 0.1); break;
            default: return false;
        }
        return true;
    }
}
