using System.Windows.Threading;
using NAudio.Midi;

namespace ikePon.Controller;

/// <summary>
/// MIDI入力デバイスの監視とメッセージのディスパッチを担当する。
/// </summary>
public class MidiController : IDisposable
{
    // ── イベント ──────────────────────────────────────────────
    /// <summary>PADトリガー (padIndex: 0-15)</summary>
    public event Action<int>? PadTriggered;
    /// <summary>ALL CUT</summary>
    public event Action? AllCutTriggered;
    /// <summary>ALL FADE</summary>
    public event Action? AllFadeTriggered;
    /// <summary>PAUSE</summary>
    public event Action? PauseTriggered;
    /// <summary>ロックトグル</summary>
    public event Action? LockTriggered;
    /// <summary>全画面トグル</summary>
    public event Action? FullScreenTriggered;
    /// <summary>DISPLAY表示切り替え</summary>
    public event Action? DisplayTriggered;
    /// <summary>BANK切り替え (bankIndex: 0-7)</summary>
    public event Action<int>? BankTriggered;
    /// <summary>フェーダーMU (faderIndex: 0=TALK/1=MOV-BGM/2=SE/3=MASTER)</summary>
    public event Action<int>? MuTriggered;
    /// <summary>フェーダーメモリ (faderIndex, slot: 0-2)</summary>
    public event Action<int, int>? MemTriggered;
    /// <summary>フェーダーCC (faderIndex, value: 0-127)</summary>
    public event Action<int, int>? FaderCCReceived;
    /// <summary>TALK ボタンのトグル</summary>
    public event Action? TalkTriggered;
    /// <summary>フットスイッチ（CC64）の踏み込み/解放 (true = 踏み込み)</summary>
    public event Action<bool>? FootSwitchChanged;
    /// <summary>バンクの前/次 (delta: -1 / +1)</summary>
    public event Action<int>? BankStepTriggered;
    /// <summary>受信モニター (受信内容, 割り当て機能 or null=割り当てなし, CC のフェーダー番号 or -1)。ノートオフは通知しない</summary>
    public event Action<string, string?, int>? MessageMonitored;

    // ── 内部 ─────────────────────────────────────────────────
    private MidiIn? _midiIn;
    private readonly Dispatcher _dispatcher;
    private bool _disposed;

    /// <summary>入力モード（ノートの割り当てが変わる。CC はモード共通）</summary>
    public Model.MidiInputMode InputMode { get; set; } = Model.MidiInputMode.Pad;
    /// <summary>キーボードモード時に受信ノートへ加算するオクターブ数（-2〜+2）</summary>
    public int OctaveOffset { get; set; }
    private bool _footSwitchDown;

    // ── NOTE マッピング ───────────────────────────────────────
    // PAD: 36-51 → padIndex 0-15
    private const int PadBase   = 36;
    private const int PadEnd    = 51;
    // Global/Bank: 52-67
    private const int NoteAllCut    = 52;
    private const int NoteAllFade   = 53;
    private const int NotePause     = 54;
    private const int NoteTalk      = 55;  // TALK トグル（ノート 68 と同じ動作）
    // 56 は予備（LOCK/FULL SCR/DISPLAY は右寄せで 57〜59。v1.8.7〜）
    private const int NoteLock      = 57;
    private const int NoteFullScr   = 58;
    private const int NoteDisplay   = 59;
    // BANK E/F/G/H: 60-63, BANK A/B/C/D: 64-67
    private const int BankBase  = 60; // 60→E(4), 61→F(5), 62→G(6), 63→H(7), 64→A(0), 65→B(1), 66→C(2), 67→D(3)
    private const int BankEnd   = 67;
    // Mixer MU/Memory: 68-83
    // 68-71: MU (TALK/MOV-BGM/SE/MASTER)  ※68 は TALK ボタンのトグル
    // TALK 列の 80/76/72（上から）は ALL CUT / ALL FADE / PAUSE（v1.8.7〜）
    // 72-75: M3, 76-79: M2, 80-83: M1
    private const int MixerBase = 68;
    private const int MixerEnd  = 83;
    // CC フェーダー（パッド/キーボード両モード共通）
    private const int CcTalk   = 16;  // TALK フェーダー
    private const int CcBgm    = 17;  // MOV/BGM フェーダー
    private const int CcSe     = 18;
    private const int CcMaster = 19;
    private const int CcModWheel   = 1;   // TALK フェーダー（キーボード標準のモジュレーションホイール）
    private const int CcVolume     = 7;   // MASTER フェーダー（キーボード標準のボリューム）
    private const int CcFootSwitch = 64;  // TALK（サステインペダル）

    // ── キーボードモード NOTE マッピング（C4 = 60 表記）──────────
    // C3〜D5 白鍵: パッド 1〜16、C#3/D#3: バンク前/次、F#3/G#3/A#3: ALL CUT/FADE/PAUSE
    // C#4/D#4: FULL SCR/DISPLAY、F#4/E5: TALK
    // F5〜C7 白鍵: ミキサー M1/M2/M3/MU（MOV/BGM, SE, MASTER の順）、F#5〜A#6 黒鍵: バンク 1〜8
    private static readonly int[] KbPadNotes =
        [48, 50, 52, 53, 55, 57, 59, 60, 62, 64, 65, 67, 69, 71, 72, 74]; // C3〜D5 白鍵 → パッド 1〜16
    private const int KbPad16Alt    = 70;  // A#4 → パッド 16
    private const int KbBankPrev    = 49;  // C#3
    private const int KbBankNext    = 51;  // D#3
    private const int KbAllCut      = 54;  // F#3
    private const int KbAllFade     = 56;  // G#3
    private const int KbPause       = 58;  // A#3
    private const int KbFullScr     = 61;  // C#4
    private const int KbDisplay     = 63;  // D#4
    private const int KbTalkA       = 66;  // F#4
    private const int KbTalkB       = 76;  // E5
    private static readonly int[] KbMixerNotes =
        [77, 79, 81, 83, 84, 86, 88, 89, 91, 93, 95, 96]; // F5〜C7 白鍵 → 4 鍵ずつ MOV/BGM, SE, MASTER
    private static readonly int[] KbBankNotes =
        [78, 80, 82, 85, 87, 90, 92, 94];                 // F#5〜A#6 黒鍵 → バンク 1〜8

    public MidiController(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    // ── デバイス列挙 ─────────────────────────────────────────

    /// <summary>現在接続されているMIDI入力デバイス名の一覧を返す。</summary>
    public static IReadOnlyList<string> GetDeviceNames()
    {
        var list = new List<string>();
        for (int i = 0; i < MidiIn.NumberOfDevices; i++)
            list.Add(MidiIn.DeviceInfo(i).ProductName);
        return list;
    }

    // ── デバイス選択 / 切断 ───────────────────────────────────

    /// <summary>デバイス名でリスニング開始。空文字列または未発見なら無効化。</summary>
    public void SetDevice(string deviceName)
    {
        StopDevice();
        if (string.IsNullOrEmpty(deviceName)) return;

        int index = -1;
        for (int i = 0; i < MidiIn.NumberOfDevices; i++)
        {
            if (MidiIn.DeviceInfo(i).ProductName == deviceName)
            { index = i; break; }
        }
        if (index < 0) return;

        try
        {
            _midiIn = new MidiIn(index);
            _midiIn.MessageReceived += OnMessageReceived;
            _midiIn.ErrorReceived   += OnErrorReceived;
            _midiIn.Start();
        }
        catch
        {
            _midiIn?.Dispose();
            _midiIn = null;
        }
    }

    public void StopDevice()
    {
        if (_midiIn == null) return;
        try
        {
            _midiIn.Stop();
            _midiIn.MessageReceived -= OnMessageReceived;
            _midiIn.ErrorReceived   -= OnErrorReceived;
            _midiIn.Dispose();
        }
        catch { }
        _midiIn = null;
    }

    // ── メッセージ受信 ────────────────────────────────────────

    private void OnMessageReceived(object? sender, MidiInMessageEventArgs e)
    {
        var msg = e.MidiEvent;
        _dispatcher.BeginInvoke(() => Dispatch(msg));
    }

    private static void OnErrorReceived(object? sender, MidiInMessageEventArgs e) { }

    private void Dispatch(MidiEvent evt)
    {
        if (evt is NoteOnEvent noteOn && noteOn.Velocity > 0)
        {
            int raw = noteOn.NoteNumber;
            string src = $"{NoteName(raw)} ({raw})";
            string? func;
            if (InputMode is Model.MidiInputMode.Keyboard or Model.MidiInputMode.KeyboardSimple)
            {
                if (OctaveOffset != 0) src += $" {OctaveOffset:+0;-0}oct";
                func = DispatchKeyboardNote(raw + OctaveOffset * 12, InputMode == Model.MidiInputMode.KeyboardSimple);
            }
            else
            {
                func = DispatchNote(raw);
            }
            MessageMonitored?.Invoke(src, func, -1);
        }
        else if (evt is ControlChangeEvent cc)
        {
            int ctrl = (int)cc.Controller;
            // キーボード（シンプル）モードでは CC はすべて無視（フェーダー・フットスイッチとも）
            var (func, faderIndex) = InputMode == Model.MidiInputMode.KeyboardSimple
                ? (null, -1)
                : DispatchCC(ctrl, cc.ControllerValue);
            MessageMonitored?.Invoke($"CC{ctrl} = {cc.ControllerValue}", func, faderIndex);
        }
    }

    private static readonly string[] NoteNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    /// <summary>ノート名（C4 = 60 表記）</summary>
    public static string NoteName(int note) => $"{NoteNames[note % 12]}{note / 12 - 1}";

    private static readonly string[] FaderNames = ["TALK", "MOV/BGM", "SE", "MASTER"];
    private static readonly string[] BankLetters = ["A", "B", "C", "D", "E", "F", "G", "H"];
    private static string PadLabel(int padIndex)  => L.F("Str_Midi_Pad", padIndex + 1);
    private static string BankLabel(int bankIndex) => $"BANK {BankLetters[bankIndex]}";
    private static string MemLabel(int faderIndex, int slot) => $"{FaderNames[faderIndex]} M{slot + 1}";
    private static string MuLabel(int faderIndex) => $"{FaderNames[faderIndex]} MU";

    /// <returns>割り当て機能名（割り当てなしは null）</returns>
    private string? DispatchNote(int note)
    {
        if (note >= PadBase && note <= PadEnd)
        {
            // ノート36=底行、ノート48=上行。上行がPAD0-3なので行を反転する
            int n = note - PadBase;               // 0-15
            int padIndex = (3 - n / 4) * 4 + n % 4;
            PadTriggered?.Invoke(padIndex);
            return PadLabel(padIndex);
        }

        switch (note)
        {
            case NoteAllCut:  AllCutTriggered?.Invoke();     return "ALL CUT";
            case NoteAllFade: AllFadeTriggered?.Invoke();    return "ALL FADE";
            case NotePause:   PauseTriggered?.Invoke();      return "PAUSE";
            case NoteTalk:    TalkTriggered?.Invoke();       return "TALK";
            case NoteLock:    LockTriggered?.Invoke();       return "LOCK";
            case NoteFullScr: FullScreenTriggered?.Invoke(); return "FULL SCR";
            case NoteDisplay: DisplayTriggered?.Invoke();    return "DISPLAY";
        }

        if (note >= BankBase && note <= BankEnd)
        {
            // 60-63 → bank index 4-7 (E/F/G/H), 64-67 → bank index 0-3 (A/B/C/D)
            int bankIndex = note < 64 ? (note - BankBase + 4) : (note - 64);
            BankTriggered?.Invoke(bankIndex);
            return BankLabel(bankIndex);
        }

        if (note >= MixerBase && note <= MixerEnd)
        {
            int offset     = note - MixerBase; // 0-15
            int row        = offset / 4;       // 0=MU, 1=M3, 2=M2, 3=M1
            int faderIndex = offset % 4;       // 0=TALK, 1=MOV/BGM, 2=SE, 3=MASTER
            if (row == 0)
            {
                if (faderIndex == 0) { TalkTriggered?.Invoke(); return "TALK"; }  // 68 = TALK
                MuTriggered?.Invoke(faderIndex);
                return MuLabel(faderIndex);
            }
            if (faderIndex == 0)
            {
                // TALK 列（左端）は上から ALL CUT(80) / ALL FADE(76) / PAUSE(72)
                switch (row)
                {
                    case 3: AllCutTriggered?.Invoke();  return "ALL CUT";
                    case 2: AllFadeTriggered?.Invoke(); return "ALL FADE";
                    default: PauseTriggered?.Invoke();  return "PAUSE";
                }
            }
            int slot = 3 - row; // row1→slot2(M3), row2→slot1(M2), row3→slot0(M1)
            MemTriggered?.Invoke(faderIndex, slot);
            return MemLabel(faderIndex, slot);
        }
        return null;
    }

    /// <returns>割り当て機能名（割り当てなしは null）</returns>
    /// <param name="simple">true = キーボード（シンプル）: パッドと ALL CUT/ALL FADE/PAUSE のみ有効</param>
    private string? DispatchKeyboardNote(int note, bool simple)
    {
        int padIdx = Array.IndexOf(KbPadNotes, note);
        if (padIdx >= 0) { PadTriggered?.Invoke(padIdx); return PadLabel(padIdx); }

        if (simple)
        {
            switch (note)
            {
                case KbPad16Alt: PadTriggered?.Invoke(15);  return PadLabel(15);
                case KbAllCut:   AllCutTriggered?.Invoke(); return "ALL CUT";
                case KbAllFade:  AllFadeTriggered?.Invoke(); return "ALL FADE";
                case KbPause:    PauseTriggered?.Invoke();  return "PAUSE";
            }
            return null;
        }

        switch (note)
        {
            case KbPad16Alt: PadTriggered?.Invoke(15);       return PadLabel(15);
            case KbTalkA:
            case KbTalkB:    TalkTriggered?.Invoke();        return "TALK";
            case KbAllCut:   AllCutTriggered?.Invoke();      return "ALL CUT";
            case KbAllFade:  AllFadeTriggered?.Invoke();     return "ALL FADE";
            case KbPause:    PauseTriggered?.Invoke();       return "PAUSE";
            case KbFullScr:  FullScreenTriggered?.Invoke();  return "FULL SCR";
            case KbDisplay:  DisplayTriggered?.Invoke();     return "DISPLAY";
            case KbBankPrev: BankStepTriggered?.Invoke(-1);  return L.S("Str_Midi_BankPrev");
            case KbBankNext: BankStepTriggered?.Invoke(+1);  return L.S("Str_Midi_BankNext");
        }

        int bankIdx = Array.IndexOf(KbBankNotes, note);
        if (bankIdx >= 0)
        {
            BankTriggered?.Invoke(bankIdx);
            return BankLabel(bankIdx);
        }

        int mixIdx = Array.IndexOf(KbMixerNotes, note);
        if (mixIdx >= 0)
        {
            int faderIndex = mixIdx / 4 + 1;      // 1=MOV/BGM, 2=SE, 3=MASTER
            int col        = mixIdx % 4;          // 0=M1, 1=M2, 2=M3, 3=MU
            if (col == 3) { MuTriggered?.Invoke(faderIndex); return MuLabel(faderIndex); }
            MemTriggered?.Invoke(faderIndex, col);
            return MemLabel(faderIndex, col);
        }
        return null;
    }

    /// <returns>(割り当て機能名 or null, フェーダー番号 or -1)</returns>
    private (string? func, int faderIndex) DispatchCC(int controller, int value)
    {
        if (controller == CcFootSwitch)
        {
            bool down = value >= 64;
            string label = L.F("Str_Midi_FootSwitch", down ? "ON" : "OFF");
            if (down == _footSwitchDown) return (label, -1);  // 同値の連続送信は無視
            _footSwitchDown = down;
            FootSwitchChanged?.Invoke(down);
            return (label, -1);
        }

        int faderIndex = controller switch
        {
            CcTalk or CcModWheel => 0,
            CcBgm                => 1,
            CcSe                 => 2,
            CcMaster or CcVolume => 3,
            _                    => -1
        };
        if (faderIndex < 0) return (null, -1);
        FaderCCReceived?.Invoke(faderIndex, value);
        return (FaderNames[faderIndex], faderIndex);
    }

    // ── IDisposable ───────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopDevice();
    }
}
