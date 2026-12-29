using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ikePon;

/// <summary>
/// 出力メーター（v2.5.5〜）。最終出力の L / R を -48 dB〜0 dB で表示する。
/// 上がるときはすぐ、下がるときは 1 秒で 24 dB。一番大きかった所に細い線を 1.5 秒残す。0 dBFS に届いたら上端を赤く点け、メーターのクリックで消す。
/// PA セパレートモードのときは L = BGM・MOV、R = SE なので、下の表示を「BGM」「SE」にする。
/// </summary>
public partial class MainWindow
{
    private const double MeterRangeDb   = 48;            // 下端 = -48 dB
    private const double MeterFallPerSec = 24 / MeterRangeDb; // 1 秒で 24 dB 下がる（0〜1 の単位で）
    private const long   MeterHoldMs    = 1500;

    private readonly double[] _meterLevel = new double[2];
    private readonly double[] _meterHold  = new double[2];
    private readonly long[]   _meterHoldTick = new long[2];
    private long _meterLastTick;
    private bool? _meterPaLabels;

    private void WireMeter()
    {
        OutMeterBorder.MouseLeftButtonDown += (_, e) =>
        {
            OutClipL.Visibility = OutClipR.Visibility = Visibility.Hidden;
            e.Handled = true;
        };
        OutMeterBorder.MouseEnter += (_, _) => ShowPadHint(L.S("Str_Hint_OutMeter")); // v2.5.6〜
        OutMeterBorder.MouseLeave += (_, _) => ShowPadHint(null);
    }

    private static double PeakToLevel(float peak)
    {
        if (peak <= 0f) return 0;
        double db = 20 * Math.Log10(peak);
        return Math.Clamp((db + MeterRangeDb) / MeterRangeDb, 0, 1);
    }

    /// <summary>UI タイマーから毎回呼ぶ（33ms）。</summary>
    private void UpdateMeters()
    {
        long now = Environment.TickCount64;
        double dt = _meterLastTick == 0 ? 0.033 : Math.Clamp((now - _meterLastTick) / 1000.0, 0, 0.5);
        _meterLastTick = now;

        var (pl, pr) = _engine.TakeMeterPeaks();
        float[] peaks = [pl, pr];
        Grid[] bars = [OutBarL, OutBarR];
        Rectangle[] covers = [OutCoverL, OutCoverR];
        Rectangle[] holds = [OutPeakL, OutPeakR];
        Rectangle[] clips = [OutClipL, OutClipR];

        for (int i = 0; i < 2; i++)
        {
            double target = PeakToLevel(peaks[i]);
            _meterLevel[i] = Math.Max(target, _meterLevel[i] - MeterFallPerSec * dt);
            if (_meterLevel[i] >= _meterHold[i]) { _meterHold[i] = _meterLevel[i]; _meterHoldTick[i] = now; }
            else if (now - _meterHoldTick[i] > MeterHoldMs) _meterHold[i] = Math.Max(_meterLevel[i], _meterHold[i] - MeterFallPerSec * dt);
            if (peaks[i] >= 0.999f) clips[i].Visibility = Visibility.Visible;

            double h = bars[i].ActualHeight;
            if (h <= 0) continue;
            covers[i].Height = Math.Round(h * (1 - _meterLevel[i]));
            bool showHold = _meterHold[i] > 0.01;
            holds[i].Visibility = showHold ? Visibility.Visible : Visibility.Hidden;
            if (showHold) holds[i].Margin = new Thickness(0, Math.Max(0, Math.Round(h * (1 - _meterHold[i])) - 1), 0, 0);
        }

        // PA セパレートモードなら L = BGM・MOV、R = SE
        bool pa = _engine.PaSeparate;
        if (_meterPaLabels != pa)
        {
            _meterPaLabels = pa;
            OutLabelL.Text = pa ? "BGM" : "L";
            OutLabelR.Text = pa ? "SE" : "R";
            OutLabelL.Foreground = pa ? MixerLabelColors[1] : BrushMeterLabel;
            OutLabelR.Foreground = pa ? MixerLabelColors[2] : BrushMeterLabel;
        }
    }

    private static readonly SolidColorBrush BrushMeterLabel = Frozen(Color.FromRgb(0xAA, 0xAA, 0xAA));
}
