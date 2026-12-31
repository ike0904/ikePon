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
/// 波形表示（v2.5.3〜）。最後に再生した、または右クリック・設定を変えた BGM / MOV / SE のパッドを出し続ける（PIC では変えない。SE は v2.6.3〜）。
/// SE が鳴り終わったとき、その前に出していた BGM / MOV がまだ鳴っていれば、そちらに戻す（v2.6.3〜）。
/// 波形の高さはパッドの音量（0〜500%）に合わせる。100% を超えて音が割れる所はオレンジで出す（v2.6.3〜）。
/// 起動直後・新規・読み込みの直後は何も出さない。再生中は再生位置の線と残り時間を出し、線が画面の外に出たらページを送る。
/// </summary>
public partial class MainWindow
{
    private int _waveKey = -1;              // 波形に出しているパッド（全バンク通しの key）。-1 = なし
    private float[]? _waveSamples;          // 出しているサンプル（読み直し・ファイルの入れ替えを見分ける）
    private bool _waveShown;                // _waveSamples に合わせて表示したか（読み込み中＝null でも「読み込み中」を出すため、v3.0.5〜）
    private bool _waveStill;                // 静止画の動画で、波形の代わりに止める位置を出しているか（v3.0.9〜。v3.0.12〜 入力欄）
    private double _stillDragY = double.NaN; // 止める位置の欄のドラッグを始めた位置（NaN = 押していない）
    private float _stillDragStartSec;
    private bool _stillDragging;
    private long _stillUndoTick;            // 止める位置の変更の Undo をまとめる（続けて動かしたら 1 回分）
    private float _stillShownSec = float.NaN; // DISPLAY の静止画を合わせた位置
    private string? _waveTitleKey;          // タイトルの描き直しを減らす
    private int _waveReturnKey = -1;        // SE を出す前に出していた BGM / MOV（SE が鳴り終わったら戻す）。-1 = なし
    private bool _waveWasPlaying;           // 前回 UpdateWave したとき鳴っていたか（SE の鳴り終わりを見分ける）
    private readonly ConditionalWeakTable<float[], WavePeaks> _wavePeaks = new(); // サンプルが消えればピークも消える

    private static readonly SolidColorBrush BrushWaveCatBgm   = Frozen(Color.FromRgb(0x3A, 0x7F, 0xC1)); // パッドの BGM バッジと同じ
    private static readonly SolidColorBrush BrushWaveCatMovie = Frozen(Color.FromRgb(0x9A, 0x4A, 0xCC)); // パッドの MOV バッジと同じ
    private static readonly SolidColorBrush BrushWaveCatSe    = Frozen(Color.FromRgb(0x3A, 0xA0, 0x4A)); // パッドの SE バッジと同じ
    private static readonly SolidColorBrush BrushWaveCatPic   = Frozen(Color.FromRgb(0xB8, 0x30, 0x30)); // パッドの PIC バッジと同じ（v3.0.12〜）

    private static bool IsWaveTarget(PadSettings? pad) =>
        pad != null && !string.IsNullOrEmpty(pad.FilePath) && !PadSettings.IsImagePath(pad.FilePath)
        && (pad.Category is AudioCategory.BGM or AudioCategory.Movie or AudioCategory.SE || pad.IsStillFrame); // PIC の静止画の動画も（v3.0.12〜）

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
        // ◀ ▶ − + の説明（v2.5.6〜。押せないときのボタンはマウスを受けないので、並びの StackPanel で位置から判断する。v2.6.3〜 横一列）
        WaveButtons.MouseMove += (_, e) =>
        {
            int i = Math.Clamp((int)(e.GetPosition(WaveButtons).X * 4 / Math.Max(1, WaveButtons.ActualWidth)), 0, 3);
            ShowPadHint(L.S(i switch
            {
                0 => "Str_Hint_WaveLeft",
                1 => "Str_Hint_WaveRight",
                2 => "Str_Hint_WaveZoomOut",
                _ => "Str_Hint_WaveZoomIn",
            }));
        };
        WaveButtons.MouseLeave += (_, _) => ShowPadHint(null);
        WaveView.MarkerChanged       += (_, a) => ApplyWaveMarker(a.marker, a.sec);
        WaveView.MarkerMenuRequested += (_, sec) => ShowWaveMarkerMenu(sec);
        WireWaveStill();
    }

    // ------------------------------------------------------------------
    // 静止画の動画の止める位置（v3.0.12〜）。ドラッグ（上下 5px ごと）・ホイールで 1 秒、Shift で 10 秒、Ctrl で 0.1 秒。
    // クリックして直接入力（Enter で確定、Esc で取り消し）。DISPLAY に出していれば、その場でそのフレームに変える
    // ------------------------------------------------------------------
    private void WireWaveStill()
    {
        WaveStillPos.MouseEnter += (_, _) => ShowPadHint(L.S("Str_Hint_WaveStill"));
        WaveStillPos.MouseLeave += (_, _) => ShowPadHint(null);
        WaveStillPos.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (_isLocked || WaveStillPad() is not { } pad) return;
            _stillDragY = e.GetPosition(this).Y;
            _stillDragStartSec = pad.StartPositionSec;
            _stillDragging = false;
        };
        WaveStillPos.PreviewMouseMove += (_, e) =>
        {
            if (double.IsNaN(_stillDragY)) return;
            if (e.LeftButton != MouseButtonState.Pressed) { _stillDragY = double.NaN; return; }
            double dy = _stillDragY - e.GetPosition(this).Y; // 上へ = 増やす
            if (!_stillDragging && Math.Abs(dy) < 3) return;
            if (!_stillDragging) { _stillDragging = true; WaveStillPos.CaptureMouse(); }
            SetStillFrameSec(_stillDragStartSec + (int)(dy / 5) * StillStep());
            e.Handled = true;
        };
        WaveStillPos.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (_stillDragging)
            {
                WaveStillPos.ReleaseMouseCapture();
                Keyboard.ClearFocus();
                e.Handled = true; // ドラッグだけなら入力欄にしない
            }
            _stillDragY = double.NaN;
            _stillDragging = false;
        };
        WaveStillPos.PreviewMouseWheel += (_, e) =>
        {
            if (_isLocked || WaveStillPad() is not { } pad) return;
            SetStillFrameSec(pad.StartPositionSec + Math.Sign(e.Delta) * StillStep());
            e.Handled = true;
        };
        WaveStillPos.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Return or Key.Enter) { CommitStillText(); Keyboard.ClearFocus(); e.Handled = true; }
            else if (e.Key == Key.Escape) { RefreshStillText(force: true); Keyboard.ClearFocus(); e.Handled = true; }
        };
        WaveStillPos.LostKeyboardFocus += (_, _) => CommitStillText();
    }

    private static float StillStep() =>
        Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 0.1f : Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10f : 1f;

    private PadSettings? WaveStillPad() =>
        _waveKey >= 0 && _waveStill && PadAt(_waveKey) is { IsStillFrame: true } pad ? pad : null;

    private static string FormatStillSec(float sec) => ikePon.UI.Dialogs.PadDetailDialog.SecsToTimestamp(sec);

    private void CommitStillText()
    {
        if (WaveStillPad() == null) return;
        string text = ikePon.UI.Dialogs.PadDetailDialog.ToHalfWidth(WaveStillPos.Text.Trim());
        if (!_isLocked && ikePon.UI.Dialogs.PadDetailDialog.TryParseTimestampLenient(text, out float sec) && sec >= 0)
        {
            _stillUndoTick = 0; // 直接入力は 1 回ずつ Undo に入れる
            SetStillFrameSec(sec);
        }
        RefreshStillText(force: true);
    }

    /// <summary>止める位置を変える（開始位置＝終了位置のまま）。Undo は続けて動かしている間（1 秒以内）は 1 回分にまとめる</summary>
    private void SetStillFrameSec(float sec)
    {
        if (_isLocked || WaveStillPad() is not { } pad) return;
        float total = SrcAt(_waveKey).FileTotalSec;
        sec = (float)Math.Round(Math.Clamp(sec, 0f, total > 0 ? total : float.MaxValue), 2);
        if (Math.Abs(sec - pad.StartPositionSec) < 0.005f) { RefreshStillText(force: true); return; }
        long now = Environment.TickCount64;
        if (now - _stillUndoTick > 1000) PushUndo();
        _stillUndoTick = now;
        pad.StartPositionSec = sec;
        pad.EndPositionSec   = sec < 0.005f ? PadSettings.StillFrameAtZeroEndSec : sec; // 先頭で止めるときの終了位置（v3.0.9〜）
        MarkDirty();
        RefreshStillText(force: true);
        SyncStillFrameDisplay(pad);
        Logger.Log($"[MW] Still frame position -> {sec:F2}s (key={_waveKey})");
    }

    /// <summary>DISPLAY に出している静止画なら、止める位置のフレームに合わせる（波形の欄・Undo・詳細設定で変えたとき）</summary>
    private void SyncStillFrameDisplay(PadSettings pad)
    {
        if (_freezeLastFrameKey != _waveKey || Math.Abs(pad.StartPositionSec - _stillShownSec) < 0.005f) return;
        _stillShownSec = pad.StartPositionSec;
        _movieCtrl.SeekStillFrame(pad.StartPositionSec);
        _freezeLastFrameDisplayedSec = (int)pad.StartPositionSec; // パッドの時間の表示（止めている位置）も合わせる
    }

    private void RefreshStillText(bool force = false)
    {
        if (WaveStillPad() is not { } pad) return;
        if (!force && (WaveStillPos.IsKeyboardFocused || _stillDragging)) return; // 入力中・ドラッグ中は書き換えない
        string text = FormatStillSec(pad.StartPositionSec);
        if (WaveStillPos.Text != text) WaveStillPos.Text = text;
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

    /// <summary>このパッドを波形に出す（BGM / MOV / SE。PIC・空のパッドでは変えない）。</summary>
    private void NoteWavePad(int key)
    {
        if (key < 0 || !IsWaveTarget(PadAt(key)) || key == _waveKey) return;
        // SE に替えるときは、出していた BGM / MOV を覚えておく（SE から SE へは、最初の BGM / MOV を覚えたまま）
        if (PadAt(key)!.Category == AudioCategory.SE)
        {
            if (_waveKey >= 0 && PadAt(_waveKey)?.Category is AudioCategory.BGM or AudioCategory.Movie) _waveReturnKey = _waveKey;
        }
        else _waveReturnKey = -1;
        _waveKey = key;
        _waveWasPlaying = false;
        _waveSamples = null;
        _waveShown = false;
        _waveTitleKey = null;
        UpdateWave();
    }

    private void NoteWavePadIndex(int padIndex) => NoteWavePad(ViewKey(padIndex));

    private void ClearWave()
    {
        _waveKey = -1;
        _waveReturnKey = -1;
        _waveWasPlaying = false;
        _waveSamples = null;
        _waveShown = false;
        _waveStill = false;
        WaveStillPanel.Visibility = Visibility.Collapsed;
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
    // インフォメーションの欄のプレビュー（v3.2.15〜）
    private string? _infoPreviewKey; // 出しているコマ（null = 出していない）
    private bool _infoPreviewPending; // 撮ってもらっている途中

    /// <summary>
    /// WAVE に出している動画パッド（MOV・静止画にした動画）の開始位置（静止画は止める位置）のコマを、インフォメーションの欄の左に出す。
    /// 動画パッドでなければ隠して、文字を全幅に戻す。UI タイマーから呼ぶ
    /// </summary>
    private void UpdateInfoPreview()
    {
        var pad = _waveKey >= 0 ? PadAt(_waveKey) : null;
        bool video = pad != null && pad.IsVideo && !string.IsNullOrEmpty(pad.FilePath)
                     && System.IO.File.Exists(pad.FilePath);
        if (!video)
        {
            if (InfoPreviewBorder.Visibility != Visibility.Collapsed)
            {
                InfoPreviewBorder.Visibility = Visibility.Collapsed;
                InfoLine2.Margin = new Thickness(0, 0, 52, 0);
                InfoPreview.Source = null;
            }
            _infoPreviewKey = null;
            return;
        }
        if (InfoPreviewBorder.Visibility != Visibility.Visible)
        {
            InfoPreviewBorder.Visibility = Visibility.Visible;
            InfoLine2.Margin = new Thickness(66, 0, 52, 0);
        }
        string path = pad!.FilePath!;
        double sec  = pad.StartPositionSec;
        int    rot  = PadSettings.NormalizeRotation(pad.RotationDeg);
        string key  = ikePon.UI.Windows.StillFrameCache.KeyOf(path, sec, rot);
        if (key == _infoPreviewKey) return;
        if (ikePon.UI.Windows.StillFrameCache.TryGetPreview(path, sec, rot) is { } bmp)
        {
            InfoPreview.Source = bmp;
            _infoPreviewKey = key;
            _infoPreviewPending = false;
            return;
        }
        if (ikePon.UI.Windows.StillFrameCache.PreviewFailed(path, sec, rot))
        {
            InfoPreview.Source = null; // 撮れない動画（黒のまま）
            _infoPreviewKey = key;
            return;
        }
        // 撮れるまでは前のコマを出しておく（動かしている途中は、撮り終えるたびに今の位置を撮る）
        ikePon.UI.Windows.StillFrameCache.RequestPreview(path, sec, rot);
        _infoPreviewPending = true;
    }

    private void UpdateWave()
    {
        if (_waveKey < 0) return;
        var pad = PadAt(_waveKey);
        if (!IsWaveTarget(pad)) { ClearWave(); return; } // 削除・カテゴリを PIC / SE に変えた

        var src = SrcAt(_waveKey);
        UpdateWaveTitle(pad!);

        // 開始位置＝終了位置の動画（静止画として出す）は、波形の代わりに止める位置を出す（v3.0.9〜。先頭で止めるのと終了位置なしを見分けるため。
        // v3.0.12〜 入力欄にして、ドラッグ・ホイール・直接入力で変えられる。PIC の静止画の動画も出す）
        if (pad!.IsStillFrame)
        {
            if (!_waveStill)
            {
                _waveStill = true;
                WaveView.SetData(null, 0, null, true);
                WaveView.SetPlayhead(double.NaN, false);
                WaveRemainPanel.Visibility = Visibility.Hidden;
                SetWaveButtons(false);
                WaveView.CanSeek = false;
                WaveStillPanel.Visibility = Visibility.Visible;
            }
            string total = "/ " + FormatStillSec(src.FileTotalSec);
            if (WaveStillTotal.Text != total) WaveStillTotal.Text = total;
            if (WaveStillPos.IsReadOnly != _isLocked) WaveStillPos.IsReadOnly = _isLocked;
            RefreshStillText();
            SyncStillFrameDisplay(pad);
            _waveWasPlaying = src.State != PadPlayState.Idle;
            return;
        }
        if (_waveStill) // 静止画をやめたら波形を出し直す
        {
            _waveStill = false;
            _waveShown = false;
            WaveStillPanel.Visibility = Visibility.Collapsed;
        }

        var samples = src.Samples;
        if (!_waveShown || !ReferenceEquals(samples, _waveSamples))
        {
            _waveShown = true;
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
                int count = src.SampleCount;
                Task.Run(() => WavePeaks.Build(samples, ch, count)).ContinueWith(t =>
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
        WaveView.SetGain(pad.PadGain);

        bool playing = src.State != PadPlayState.Idle;
        // SE が鳴り終わったら、前に出していた BGM / MOV がまだ鳴っていればそちらに戻す
        bool seEnded = pad.Category == AudioCategory.SE && _waveWasPlaying && !playing;
        _waveWasPlaying = playing;
        if (seEnded && _waveReturnKey >= 0)
        {
            int back = _waveReturnKey;
            _waveReturnKey = -1;
            if (IsWaveTarget(PadAt(back)) && SrcAt(back).State != PadPlayState.Idle) { NoteWavePad(back); return; }
        }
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
        var (cat, catBrush) = pad.Category switch
        {
            AudioCategory.Movie => ("MOV", BrushWaveCatMovie),
            AudioCategory.SE    => ("SE",  BrushWaveCatSe),
            AudioCategory.Picture => ("PIC", BrushWaveCatPic),
            _                   => ("BGM", BrushWaveCatBgm),
        };
        WaveTitle.Inlines.Clear();
        WaveTitle.Inlines.Add(new Run(cat)
        {
            Foreground = catBrush,
            FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 12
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
        // リセット（v3.0.14〜）: 開始位置 = 0:00、終了位置 = なし（ファイルの最後）、ループ開始 = 開始位置から
        cm.Items.Add(new System.Windows.Controls.Separator());
        void Reset(string key, WaveformView.Marker m, bool enabled)
        {
            var mi = new System.Windows.Controls.MenuItem { Header = L.S(key), IsEnabled = enabled };
            mi.Click += (_, _) => ResetWaveMarker(m);
            cm.Items.Add(mi);
        }
        Reset("Str_Wave_ResetStart", WaveformView.Marker.Start, pad.StartPositionSec > 0f);
        Reset("Str_Wave_ResetEnd",   WaveformView.Marker.End,   pad.EndPositionSec > 0f);
        Reset("Str_Wave_ResetLoop",  WaveformView.Marker.Loop,
              pad.AfterPlayback == AfterPlaybackBehavior.Loop && pad.LoopStartSec >= 0f);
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
        SetWaveMarkers(pad, total, s, e, l, $"{m} -> {v:F2}s");
    }

    /// <summary>開始・終了・ループ開始を既定に戻す（波形の右クリック、v3.0.14〜。Undo 可）。開始 = 0:00、終了 = なし、ループ開始 = 開始位置から</summary>
    private void ResetWaveMarker(WaveformView.Marker m)
    {
        if (_isLocked || _waveKey < 0) return;
        var pad = PadAt(_waveKey);
        if (pad == null) return;
        float total = SrcAt(_waveKey).FileTotalSec;
        if (total <= 0) return;
        float s = pad.StartPositionSec, e = pad.EndPositionSec, l = pad.LoopStartSec;
        switch (m)
        {
            case WaveformView.Marker.Start:
                s = 0f;
                if (l >= 0f && l <= s) l = -1f;
                break;
            case WaveformView.Marker.End:   e = -1f; break;
            case WaveformView.Marker.Loop:  l = -1f; break;
            default: return;
        }
        SetWaveMarkers(pad, total, s, e, l, $"{m} reset");
    }

    /// <summary>開始・終了・ループ開始を入れる（フェードアウトが重なるなら変えない）</summary>
    private void SetWaveMarkers(PadSettings pad, float total, float s, float e, float l, string what)
    {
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
        Logger.Log($"[MW] Wave marker {what} (key={_waveKey})");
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
