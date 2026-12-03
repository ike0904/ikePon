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
    private const int NoteLock       = 56;
    private const int NoteFullScr   = 57;
    private const int NoteDisplay   = 58;
    // BANK E/F/G/H: 60-63, BANK A/B/C/D: 64-67
    private const int BankBase  = 60; // 60→E(4), 61→F(5), 62→G(6), 63→H(7), 64→A(0), 65→B(1), 66→C(2), 67→D(3)
    private const int BankEnd   = 67;
    // Mixer MU/Memory: 68-83
    // 68-71: MU (TALK/MOV-BGM/SE/MASTER)  ※68 は TALK ボタンのトグル、72/76/80 (TALK の M1-M3) は無効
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
    // 25鍵 C3〜C5: パッド（白鍵）・ALL CUT/FADE/PAUSE・TALK・バンク前/次
    // 37鍵 +F5〜C6: バンク 1〜8
    // 49鍵 +C2〜B2: ミキサー M1/M2/M3/MU（MOV/BGM, SE, MASTER の順）
    private static readonly int[] KbPadNotes =
        [48, 50, 52, 53, 55, 57, 59, 60, 62, 64, 65, 67, 69, 71, 72]; // C3〜C5 白鍵 → パッド 1〜15
    private const int KbPad16A      = 70;  // A#4(Bb4) → パッド 16（25鍵用）
    private const int KbPad16B      = 74;  // D5       → パッド 16（37鍵以上）
    private const int KbTalk        = 49;  // C#3
    private const int KbAllCut      = 54;  // F#3
    private const int KbAllFade     = 56;  // G#3
    private const int KbPause       = 58;  // A#3
    private const int KbBankPrev    = 61;  // C#4
    private const int KbBankNext    = 63;  // D#4
    private const int KbBankBase    = 77;  // F5〜C6（黒鍵含む 8 鍵）→ バンク 1〜8
    private const int KbBankEnd     = 84;
    private const int KbMixerBase   = 36;  // C2〜B2（黒鍵含む 12 鍵）→ 4 鍵ずつ MOV/BGM, SE, MASTER
    private const int KbMixerEnd    = 47;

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
            if (InputMode == Model.MidiInputMode.Keyboard)
                DispatchKeyboardNote(noteOn.NoteNumber + OctaveOffset * 12);
            else
                DispatchNote(noteOn.NoteNumber);
        }
        else if (evt is ControlChangeEvent cc)
        {
            DispatchCC((int)cc.Controller, cc.ControllerValue);
        }
    }

    private void DispatchNote(int note)
    {
        if (note >= PadBase && note <= PadEnd)
        {
            // ノート36=底行、ノート48=上行。上行がPAD0-3なので行を反転する
            int n = note - PadBase;               // 0-15
            int padIndex = (3 - n / 4) * 4 + n % 4;
            PadTriggered?.Invoke(padIndex);
            return;
        }

        switch (note)
        {
            case NoteAllCut:  AllCutTriggered?.Invoke();     return;
            case NoteAllFade: AllFadeTriggered?.Invoke();    return;
            case NotePause:   PauseTriggered?.Invoke();      return;
            case NoteTalk:    TalkTriggered?.Invoke();       return;
            case NoteLock:    LockTriggered?.Invoke();       return;
            case NoteFullScr: FullScreenTriggered?.Invoke(); return;
            case NoteDisplay: DisplayTriggered?.Invoke();    return;
        }

        if (note >= BankBase && note <= BankEnd)
        {
            // 60-63 → bank index 4-7 (E/F/G/H), 64-67 → bank index 0-3 (A/B/C/D)
            int bankIndex = note < 64 ? (note - BankBase + 4) : (note - 64);
            BankTriggered?.Invoke(bankIndex);
            return;
        }

        if (note >= MixerBase && note <= MixerEnd)
        {
            int offset     = note - MixerBase; // 0-15
            int row        = offset / 4;       // 0=MU, 1=M3, 2=M2, 3=M1
            int faderIndex = offset % 4;       // 0=TALK, 1=MOV/BGM, 2=SE, 3=MASTER
            if (row == 0)
            {
                if (faderIndex == 0) TalkTriggered?.Invoke();  // 68 = TALK
                else MuTriggered?.Invoke(faderIndex);
            }
            else
            {
                int slot = 3 - row; // row1→slot2(M3), row2→slot1(M2), row3→slot0(M1)
                MemTriggered?.Invoke(faderIndex, slot);
            }
        }
    }

    private void DispatchKeyboardNote(int note)
    {
        int padIdx = Array.IndexOf(KbPadNotes, note);
        if (padIdx >= 0) { PadTriggered?.Invoke(padIdx); return; }

        switch (note)
        {
            case KbPad16A:
            case KbPad16B:   PadTriggered?.Invoke(15);       return;
            case KbTalk:     TalkTriggered?.Invoke();        return;
            case KbAllCut:   AllCutTriggered?.Invoke();      return;
            case KbAllFade:  AllFadeTriggered?.Invoke();     return;
            case KbPause:    PauseTriggered?.Invoke();       return;
            case KbBankPrev: BankStepTriggered?.Invoke(-1);  return;
            case KbBankNext: BankStepTriggered?.Invoke(+1);  return;
        }

        if (note >= KbBankBase && note <= KbBankEnd)
        {
            BankTriggered?.Invoke(note - KbBankBase);
            return;
        }

        if (note >= KbMixerBase && note <= KbMixerEnd)
        {
            int offset     = note - KbMixerBase;  // 0-11
            int faderIndex = offset / 4 + 1;      // 1=MOV/BGM, 2=SE, 3=MASTER
            int col        = offset % 4;          // 0=M1, 1=M2, 2=M3, 3=MU
            if (col == 3) MuTriggered?.Invoke(faderIndex);
            else MemTriggered?.Invoke(faderIndex, col);
        }
    }

    private void DispatchCC(int controller, int value)
    {
        if (controller == CcFootSwitch)
        {
            bool down = value >= 64;
            if (down == _footSwitchDown) return;  // 同値の連続送信は無視
            _footSwitchDown = down;
            FootSwitchChanged?.Invoke(down);
            return;
        }

        int faderIndex = controller switch
        {
            CcTalk or CcModWheel => 0,
            CcBgm                => 1,
            CcSe                 => 2,
            CcMaster or CcVolume => 3,
            _                    => -1
        };
        if (faderIndex >= 0)
            FaderCCReceived?.Invoke(faderIndex, value);
    }

    // ── IDisposable ───────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopDevice();
    }
}
