// Throwaway probe for controller activation and focus isolation. Not part of Lexnip.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public sealed class ControllerIsolationProbe : Form
{
    const ushort B = 0x2000;
    static readonly string[] Names = { "Up", "Down", "Left", "Right", "Start", "Back", "L3", "R3", "LB", "RB", null, null, "A", "B", "X", "Y" };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 16 };
    readonly Label display = new Label { Dock = DockStyle.Fill, Padding = new Padding(12) };
    readonly ushort chord;
    readonly GuideButtonProbe guide;
    readonly int deadline, focusDelayMs;
    readonly bool useNativeWindow;
    IntPtr previousWindow, nativeWindow;
    IntPtr FocusWindow { get { return useNativeWindow ? nativeWindow : Handle; } }
    int focusDeadline;
    bool shortcutReady, controlsReady, closing, lastGuideDown, sawController;
    Phase phase;

    enum Phase { Waiting, Focusing, Active, Returning }

    ControllerIsolationProbe(ushort chord, GuideButtonProbe guide, int timeoutSeconds, bool useNativeWindow, int focusDelayMs)
    {
        this.useNativeWindow = useNativeWindow;
        this.focusDelayMs = focusDelayMs;
        this.chord = chord;
        this.guide = guide;
        deadline = unchecked(Environment.TickCount + timeoutSeconds * 1000);
        Text = "Lexnip controller isolation probe";
        ClientSize = new Size(390, 128);
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Controls.Add(display);
        timer.Tick += Tick;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    [STAThread]
    static int Main(string[] args)
    {
        using (var report = new StreamWriter(args[0]) { AutoFlush = true })
        {
            Console.SetOut(report);
            bool ownsConsole = false;
            try
            {
                var consoleMode = args[5];
                if (string.Equals(consoleMode, "AttachHost", StringComparison.OrdinalIgnoreCase))
                {
                    if (!AttachConsole(uint.Parse(args[6]))) throw new System.ComponentModel.Win32Exception();
                    ownsConsole = true;
                }
                else if (!string.Equals(consoleMode, "None", StringComparison.OrdinalIgnoreCase))
                {
                    bool hiddenWindow = string.Equals(consoleMode, "HiddenWindow", StringComparison.OrdinalIgnoreCase);
                    // ALLOC_CONSOLE_MODE_NEW_WINDOW with SW_HIDE, or ALLOC_CONSOLE_MODE_NO_WINDOW.
                    var options = new AllocConsoleOptions { Mode = hiddenWindow ? 1 : 2, UseShowWindow = hiddenWindow ? 1 : 0 };
                    Marshal.ThrowExceptionForHR(AllocConsoleWithOptions(ref options, IntPtr.Zero));
                    ownsConsole = true;
                }
                var consoleWindow = GetConsoleWindow();
                report.WriteLine("Console mode: {0}; window handle={1}; window visible={2}.", consoleMode,
                    consoleWindow != IntPtr.Zero, consoleWindow != IntPtr.Zero && IsWindowVisible(consoleWindow));
                bool onWorker = bool.Parse(args[7]);
                report.WriteLine("Focus request thread: {0}.", onWorker ? "worker STA" : "main STA");
                Action run = () => Run(args[1], int.Parse(args[2]), bool.Parse(args[3]), int.Parse(args[4]));
                if (onWorker)
                {
                    Exception workerError = null;
                    var thread = new Thread(() =>
                    {
                        try { run(); }
                        catch (Exception error) { workerError = error; }
                    });
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                    thread.Join();
                    if (workerError != null) throw workerError;
                }
                else run();
                return 0;
            }
            catch (Exception error)
            {
                report.WriteLine(error.Message);
                return 1;
            }
            finally { if (ownsConsole) FreeConsole(); }
        }
    }

    public static void Run(string buttons, int timeoutSeconds, bool useNativeWindow, int focusDelayMs)
    {
        bool useGuide = string.Equals(buttons, "Guide", StringComparison.OrdinalIgnoreCase);
        ushort chord = useGuide ? (ushort)0 : ParseChord(buttons);
        using (GuideButtonProbe guide = useGuide ? new GuideButtonProbe() : null)
        using (var probe = new ControllerIsolationProbe(chord, guide, timeoutSeconds, useNativeWindow, focusDelayMs))
        {
            Console.WriteLine("Waiting {0}s for {1}. Switch to the windowed game now.", timeoutSeconds, buttons);
            if (useNativeWindow) Console.WriteLine("Testing Lexnip's 1-pixel focus window. If it acquires focus, hold and release B to return.");
            probe.timer.Start();
            try { Application.Run(); }
            finally
            {
                probe.timer.Dispose();
                probe.HideFocusWindow();
            }
        }
    }

    public static void GrantFocusToDev(System.Diagnostics.Process dev, int timeoutSeconds)
    {
        using (var guide = new GuideButtonProbe())
        using (var timer = new System.Windows.Forms.Timer { Interval = 16 })
        {
            var deadline = unchecked(Environment.TickCount + timeoutSeconds * 1000);
            bool armed = false;
            timer.Tick += (sender, args) =>
            {
                if (dev.HasExited || Reached(deadline)) { Application.ExitThread(); return; }
                if (!guide.Down) { armed = true; return; }
                if (!armed) return;
                armed = false;
                var granted = AllowSetForegroundWindow((uint)dev.Id);
                var error = granted ? 0 : Marshal.GetLastWin32Error();
                Console.WriteLine("Guide pressed. Focus permission granted to Lexnip Dev: {0}; error={1}.", granted, error);
            };
            var consoleWindow = GetConsoleWindow();
            Console.WriteLine("Focus helper console: attached processes={0}; window={1}; visible={2}.", GetConsoleProcessList(new uint[1], 1),
                consoleWindow != IntPtr.Zero, consoleWindow != IntPtr.Zero && IsWindowVisible(consoleWindow));
            Console.WriteLine("Granting focus permission to Lexnip Dev on Guide for {0}s. Switch to the windowed game now.", timeoutSeconds);
            timer.Start();
            Application.Run();
        }
    }

    static ushort ParseChord(string buttons)
    {
        string[] parts = buttons.Split('+');
        if (parts.Length > 2) throw new ArgumentException("Choose one button or two distinct buttons.");
        ushort mask = 0;
        foreach (string part in parts)
        {
            int index = Array.FindIndex(Names, name => string.Equals(name, part.Trim(), StringComparison.OrdinalIgnoreCase));
            if (index < 0 || (mask & (1 << index)) != 0) throw new ArgumentException("Invalid button: " + part);
            mask |= (ushort)(1 << index);
        }
        return mask;
    }

    void Tick(object sender, EventArgs e)
    {
        IntPtr foreground = GetForegroundWindow();
        Pad pad;
        bool connected = ReadPad(out pad);
        bool guideDown = guide != null && guide.Down;
        if (guideDown != lastGuideDown) Console.WriteLine(guideDown ? "Guide pressed." : "Guide released.");
        lastGuideDown = guideDown;
        if (phase == Phase.Waiting)
        {
            if (Reached(deadline)) { Finish("No activation detected before the timeout."); return; }
            bool down = guide != null ? guideDown : connected && (pad.Buttons & chord) == chord;
            if (!down) { shortcutReady = true; return; }
            if (!shortcutReady || foreground == IntPtr.Zero) return;
            previousWindow = foreground;
            Console.WriteLine("Shortcut detected with another window in the foreground.");
            if (focusDelayMs != 0)
            {
                Thread.Sleep(focusDelayMs);
                Console.WriteLine("Waited {0} ms before requesting focus.", focusDelayMs);
                if (GetForegroundWindow() != previousWindow) { Finish("Foreground changed before the focus request."); return; }
            }
            display.Text = "Requesting focus...";
            if (useNativeWindow)
            {
                var monitor = Screen.FromHandle(foreground).Bounds;
                nativeWindow = CreateWindowEx(0x80, "Static", "Lexnip", 0x80000000,
                    monitor.Right - 1, monitor.Bottom - 1, 1, 1, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
                if (nativeWindow == IntPtr.Zero) { Finish("Could not create the native focus window."); return; }
                ShowWindow(nativeWindow, 8);
            }
            else Show();
            phase = Phase.Focusing;
            focusDeadline = unchecked(Environment.TickCount + 750);
            Console.WriteLine("After show: visible={0}; foreground={1}.", IsWindowVisible(FocusWindow), GetForegroundWindow() == FocusWindow);
            Console.WriteLine("SetForegroundWindow returned {0}.", SetForegroundWindow(FocusWindow));
            return;
        }
        if (phase == Phase.Focusing)
        {
            if (foreground == FocusWindow)
            {
                phase = Phase.Active;
                Console.WriteLine("Probe acquired focus. Check for game actions while moving the sticks and pressing A.");
            }
            else if (Reached(focusDeadline)) Finish("Probe did not acquire focus.");
            return;
        }
        if (phase == Phase.Returning)
        {
            if (foreground == previousWindow) Finish("Original window regained focus.");
            else if (Reached(focusDeadline)) Finish("Could not confirm focus returned to the original window.");
            return;
        }
        if (foreground != FocusWindow)
        {
            Finish(foreground == previousWindow
                ? "The game regained focus without a request from the probe."
                : "Another window took focus. The probe did not request focus for the original window.");
            return;
        }

        if (!connected && sawController)
        {
            Console.WriteLine("Controller disconnected.");
            closing = true;
        }
        bool neutral = !connected || (pad.Neutral && !guideDown);
        sawController = connected;
        if (connected && neutral) controlsReady = true;
        if (controlsReady && (pad.Buttons & B) != 0) closing = true;
        if (closing && neutral)
        {
            phase = Phase.Returning;
            focusDeadline = unchecked(Environment.TickCount + 750);
            if (GetForegroundWindow() != FocusWindow)
            {
                Finish("Probe lost focus. Did not request focus for the original window.");
                return;
            }
            SetForegroundWindow(previousWindow);
            if (GetForegroundWindow() == FocusWindow) HideFocusWindow();
            return;
        }
        display.Text = closing ? "Release the controls to return to the game."
            : connected ? string.Format("Probe has focus. Try the sticks and A. Press B to finish.\r\n\r\nButtons: {0:X4}\r\nLeft: {1}, {2}    Right: {3}, {4}", pad.Buttons, pad.LX, pad.LY, pad.RX, pad.RY)
            : "Probe has focus, but XInput reports no controller.\r\nPress Escape to finish.";
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) closing = true;
        base.OnKeyDown(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Application.ExitThread();
        base.OnFormClosed(e);
    }

    void Finish(string message)
    {
        Console.WriteLine(message);
        timer.Stop();
        Application.ExitThread();
    }

    void HideFocusWindow()
    {
        if (!useNativeWindow) { Hide(); return; }
        if (nativeWindow != IntPtr.Zero) DestroyWindow(nativeWindow);
        nativeWindow = IntPtr.Zero;
    }

    static bool Reached(int limit) { return unchecked(Environment.TickCount - limit) >= 0; }

    static bool ReadPad(out Pad pad)
    {
        for (uint slot = 0; slot < 4; slot++)
        {
            if (XInputGetState(slot, out pad) == 0) return true;
        }
        pad = new Pad();
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Pad
    {
        public uint Packet;
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;

        public bool Neutral
        {
            get
            {
                return Buttons == 0 && LT < 30 && RT < 30 && Math.Abs((int)LX) <= 7849 && Math.Abs((int)LY) <= 7849
                    && Math.Abs((int)RX) <= 8689 && Math.Abs((int)RY) <= 8689;
            }
        }
    }

    [DllImport("xinput1_4.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern uint XInputGetState(uint index, out Pad state);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] static extern bool AllowSetForegroundWindow(uint processId);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)]
    struct AllocConsoleOptions
    {
        public int Mode, UseShowWindow;
        public ushort ShowWindow;
    }
    [DllImport("kernel32.dll")] static extern int AllocConsoleWithOptions(ref AllocConsoleOptions options, IntPtr result);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll")] static extern uint GetConsoleProcessList([Out] uint[] processList, uint processCount);
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
}

sealed class GuideButtonProbe : IDisposable
{
    // GameInput v3 ABI from native/include/GameInput.h in Microsoft.GameInput 3.1.26100.6879.
    const uint Guide = 1, BackgroundGuide = 0x80;
    const int RegisterSystemButtonSlot = 9, UnregisterSlot = 12, SetFocusPolicySlot = 16;
    readonly SystemButtonCallback callback;
    IntPtr input;
    ulong token;
    int down;

    internal GuideButtonProbe()
    {
        callback = OnSystemButton;
        var iid = new Guid("20EFC1C7-5D9A-43BA-B26F-B807FA48609C");
        try
        {
            Marshal.ThrowExceptionForHR(GameInputInitialize(ref iid, out input));
            var setPolicy = (SetFocusPolicy)Method(SetFocusPolicySlot, typeof(SetFocusPolicy));
            var register = (RegisterSystemButton)Method(RegisterSystemButtonSlot, typeof(RegisterSystemButton));
            setPolicy(input, BackgroundGuide);
            Marshal.ThrowExceptionForHR(register(input, IntPtr.Zero, Guide, IntPtr.Zero, callback, out token));
            Console.WriteLine("GameInput v3 Guide callback registered.");
        }
        catch (Exception error)
        {
            Dispose();
            throw new InvalidOperationException("Could not start GameInput v3 Guide detection. Check the installed GameInput runtime or select an ordinary button with -Buttons.", error);
        }
    }

    internal bool Down { get { return Volatile.Read(ref down) != 0; } }

    void OnSystemButton(ulong callbackToken, IntPtr context, IntPtr device, ulong timestamp, uint current, uint previous)
    {
        Volatile.Write(ref down, (current & Guide) != 0 ? 1 : 0);
    }

    Delegate Method(int slot, Type type)
    {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(input), slot * IntPtr.Size), type);
    }

    public void Dispose()
    {
        if (input == IntPtr.Zero) return;
        if (token != 0) ((Unregister)Method(UnregisterSlot, typeof(Unregister)))(input, token);
        Marshal.Release(input);
        input = IntPtr.Zero;
        GC.KeepAlive(callback);
    }

    [DllImport("GameInputRedist.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int GameInputInitialize(ref Guid iid, out IntPtr input);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void SystemButtonCallback(ulong token, IntPtr context, IntPtr device, ulong timestamp, uint current, uint previous);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void SetFocusPolicy(IntPtr input, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int RegisterSystemButton(IntPtr input, IntPtr device, uint filter, IntPtr context, SystemButtonCallback callback, out ulong token);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    delegate bool Unregister(IntPtr input, ulong token);
}
