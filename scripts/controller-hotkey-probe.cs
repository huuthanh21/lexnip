using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class FocusProbe
{
    const int WmKeyDown = 0x100, WmKeyUp = 0x101, WmInput = 0xff, WmHotKey = 0x312, PollF24 = 0x8000;
    const ushort F23 = 0x86, F24 = 0x87;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length < 2) return 2;
        if (args[0] == "shell-grant")
        {
            bool granted = AllowSetForegroundWindow(uint.Parse(args[2]));
            int error = granted ? 0 : Marshal.GetLastWin32Error();
            File.WriteAllText(Path.Combine(args[1], "shell.tmp"), "Explorer child focus grant: " + granted + "; error=" + error + "\n");
            File.Move(Path.Combine(args[1], "shell.tmp"), Path.Combine(args[1], "shell.txt"));
            return granted ? 0 : 1;
        }
        if (args[0] == "attach-grant") return AttachFromHelper(args);
        Application.EnableVisualStyles();
        if (args[0] == "fixture")
        {
            Application.Run(new Fixture(args[1], args[2] == "UnresponsiveSource"));
            return 0;
        }
        using (var candidate = new Candidate(args[1])) return candidate.Run(args[2], args.Length > 3 ? args[3] : null);
    }

    static int AttachFromHelper(string[] args)
    {
        var source = new IntPtr(long.Parse(args[1]));
        var target = new IntPtr(long.Parse(args[2]));
        uint pid;
        var sourceThread = GetWindowThreadProcessId(source, out pid);
        using (var form = new Form())
        {
            // A window handle gives this thread an input queue. The window is never shown.
            if (form.Handle == IntPtr.Zero || GetForegroundWindow() != source) return 2;
            var thread = GetCurrentThreadId();
            if (!AttachThreadInput(thread, sourceThread, true)) return 3;
            try { return GetForegroundWindow() == source && SetForegroundWindow(target) ? 0 : 1; }
            finally { AttachThreadInput(thread, sourceThread, false); }
        }
    }

    sealed class Fixture : Form
    {
        readonly string directory;
        readonly bool stopPumping;
        bool receivedControl, receivedRawControl;

        internal Fixture(string directory, bool stopPumping)
        {
            this.directory = directory;
            this.stopPumping = stopPumping;
            Text = "Lexnip focus test fixture";
            ClientSize = new Size(430, 80);
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Text = "Focus and keyboard test. No game or Lexnip instance is involved." });
            var keyboard = new RawKeyboardDevice { UsagePage = 1, Usage = 6, Target = Handle };
            if (!RegisterRawInputDevices(ref keyboard, 1, (uint)Marshal.SizeOf(keyboard)))
                throw new InvalidOperationException("Raw keyboard registration failed.");
            File.WriteAllText(Path.Combine(directory, "fixture.txt"), "Fixture registered for keyboard and raw input.\n");
            var timer = new Timer { Interval = 100 };
            timer.Tick += delegate
            {
                if (GetForegroundWindow() != Handle) return;
                timer.Stop();
                try { SendKey(Handle, F23); }
                finally { timer.Dispose(); }
            };
            Shown += delegate { SetForegroundWindow(Handle); timer.Start(); };
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == PollF24)
            {
                Log("Fixture polled F24 as " + (GetAsyncKeyState(F24) < 0 ? "down" : "up") + ".");
                return;
            }
            if (message.Msg == WmKeyDown || message.Msg == WmKeyUp)
                Received((ushort)message.WParam.ToInt32(), false, message.Msg == WmKeyUp);
            if (message.Msg == WmInput)
            {
                uint size = 0;
                uint headerSize = (uint)(8 + 2 * IntPtr.Size);
                if (GetRawInputData(message.LParam, 0x10000003, IntPtr.Zero, ref size, headerSize) == 0 && size >= headerSize + 16)
                {
                    var data = Marshal.AllocHGlobal((int)size);
                    try
                    {
                        if (GetRawInputData(message.LParam, 0x10000003, data, ref size, headerSize) == size && Marshal.ReadInt32(data) == 1)
                        {
                            int offset = (int)headerSize;
                            Received((ushort)Marshal.ReadInt16(data, offset + 6), true, (Marshal.ReadInt16(data, offset + 2) & 1) != 0);
                        }
                    }
                    finally { Marshal.FreeHGlobal(data); }
                }
            }
            base.WndProc(ref message);
        }

        void Received(ushort key, bool raw, bool released)
        {
            if (key == F24) Log("Fixture received F24 " + (raw ? "as raw input" : "as a key message") + (released ? " up." : " down."));
            if (key == F23 && raw && !receivedRawControl)
            {
                receivedRawControl = true;
                Log("Fixture received its F23 control as raw input.");
            }
            if (key != F23 || raw || !released || receivedControl) return;
            receivedControl = true;
            Log("Fixture received its F23 control as a key message.");
            var ready = Path.Combine(directory, "ready");
            File.WriteAllText(ready + ".tmp", Handle.ToInt64().ToString());
            File.Move(ready + ".tmp", ready);
            if (stopPumping) System.Threading.Thread.Sleep(1800);
        }

        void Log(string message) { File.AppendAllText(Path.Combine(directory, "fixture.txt"), message + "\n"); }
    }

    sealed class Candidate : Form
    {
        readonly string directory;
        bool hotkey, acquired, released, deferRelease;
        IntPtr fixtureWindow, candidateWindow;

        internal Candidate(string directory)
        {
            this.directory = directory;
            Text = "Lexnip candidate focus window";
            ClientSize = new Size(300, 60);
            StartPosition = FormStartPosition.CenterScreen;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        internal int Run(string method, string app)
        {
            Log("Method: " + method + "; candidate has console window: " + (GetConsoleWindow() != IntPtr.Zero));
            var path = Path.Combine(directory, "ready");
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (!File.Exists(path) && wait.ElapsedMilliseconds < 10000) System.Threading.Thread.Sleep(25);
            if (!File.Exists(path)) { Log("The fixture did not get focus or receive the F23 control."); return 2; }
            var fixture = new IntPtr(long.Parse(File.ReadAllText(path)));
            if (GetForegroundWindow() != fixture) { Log("The fixture lost focus before the test."); return 2; }
            Show();
            bool permitted = SetForegroundWindow(Handle);
            Log("Direct request: " + permitted + "; acquired: " + (GetForegroundWindow() == Handle));
            if (permitted || GetForegroundWindow() != fixture) return 2;
            if (method == "DesktopShell") return TestDesktopShell(fixture);
            if (method == "AttachQueues") return TestAttachedQueues(fixture);
            if (method == "AttachHelper" || method == "UnresponsiveSource")
                return TestAttachedHelper(fixture, app, method == "UnresponsiveSource");
            deferRelease = method == "DeferredKeyUp";
            fixtureWindow = fixture;
            candidateWindow = Handle;
            if (!RegisterHotKey(Handle, 1, 0x4000, F24))
            {
                Log("F24 registration failed: " + Marshal.GetLastWin32Error());
                return 2;
            }
            try
            {
                if (!(deferRelease ? SendKeyDown(fixture, F24) : SendKey(fixture, F24)))
                { Log("Could not send F24 to the fixture."); return 2; }
                try
                {
                    using (var timer = new Timer { Interval = 400 })
                    {
                        timer.Tick += delegate { timer.Stop(); Application.ExitThread(); };
                        timer.Start();
                        Application.Run();
                    }
                }
                finally
                {
                    if (deferRelease && !released) ReleaseTestKey();
                }
                Log("Hotkey received: " + hotkey + "; acquired: " + acquired + "; deferred release sent: " + released);
                return hotkey && acquired && (!deferRelease || released) ? 0 : 1;
            }
            finally { UnregisterHotKey(candidateWindow, 1); }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmHotKey && message.WParam.ToInt32() == 1)
            {
                hotkey = true;
                if (deferRelease && GetForegroundWindow() == fixtureWindow)
                    SendMessage(fixtureWindow, PollF24, IntPtr.Zero, IntPtr.Zero);
                bool permitted = SetForegroundWindow(Handle);
                acquired = GetForegroundWindow() == Handle;
                Log("Hotkey request: " + permitted + "; acquired: " + acquired);
                if (deferRelease && acquired) ReleaseTestKey();
            }
            base.WndProc(ref message);
        }

        void ReleaseTestKey()
        {
            var foreground = GetForegroundWindow();
            // Keep this experiment confined to its two windows, including the failure path.
            if (foreground != candidateWindow && foreground != fixtureWindow) return;
            released = SendInput(1, new[] { KeyEvent(F24, true) }, Marshal.SizeOf(typeof(Input))) == 1;
        }

        int TestAttachedHelper(IntPtr fixture, string app, bool expectUnresponsive)
        {
            var target = Handle;
            var args = (app == null ? "attach-grant " : "--gamepad-focus-handoff ") + fixture.ToInt64() + " " + target.ToInt64();
            if (app != null) args += " " + System.Diagnostics.Process.GetCurrentProcess().Id;
            using (var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app ?? Application.ExecutablePath, args) { UseShellExecute = false }))
            using (var timer = new Timer { Interval = 25 })
            {
                bool passed = false;
                var wait = System.Diagnostics.Stopwatch.StartNew();
                timer.Tick += delegate
                {
                    if (!child.HasExited && wait.ElapsedMilliseconds < 1200) return;
                    timer.Stop();
                    if (!child.HasExited) child.Kill();
                    else
                    {
                        bool tookFocus = GetForegroundWindow() == target;
                        Log("Attach helper exit code: " + child.ExitCode + "; acquired: " + tookFocus);
                        if (expectUnresponsive)
                            passed = child.ExitCode == 3 && GetForegroundWindow() == fixture;
                        else
                        {
                            passed = tookFocus && SetForegroundWindow(fixture);
                            Log("Return focus request: " + passed);
                        }
                    }
                    Application.ExitThread();
                };
                timer.Start();
                Application.Run();
                return passed ? 0 : 1;
            }
        }

        int TestAttachedQueues(IntPtr fixture)
        {
            uint pid;
            var foregroundThread = GetWindowThreadProcessId(fixture, out pid);
            var ownThread = GetCurrentThreadId();
            bool attached = AttachThreadInput(ownThread, foregroundThread, true);
            Log("Queues attached: " + attached + "; error=" + (attached ? 0 : Marshal.GetLastWin32Error()));
            if (!attached) return 2;
            bool detached;
            try
            {
                bool positioned = SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 3);
                Log("SetWindowPos: " + positioned + "; acquired: " + (GetForegroundWindow() == Handle));
                if (GetForegroundWindow() == fixture)
                    Log("Attached SetForegroundWindow: " + SetForegroundWindow(Handle) + "; acquired: " + (GetForegroundWindow() == Handle));
            }
            finally { detached = AttachThreadInput(ownThread, foregroundThread, false); }
            bool tookFocus = GetForegroundWindow() == Handle;
            Log("Queues detached: " + detached + "; acquired after detach: " + tookFocus);
            if (!tookFocus || !detached) return 1;
            bool restored = SetForegroundWindow(fixture);
            Log("Return focus request: " + restored);
            return restored ? 0 : 1;
        }

        int TestDesktopShell(IntPtr fixture)
        {
            try
            {
                var shellWindowsClass = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
                dynamic windows = Activator.CreateInstance(Type.GetTypeFromCLSID(shellWindowsClass));
                int hwnd;
                dynamic desktop = windows.FindWindowSW(0, null, 8, out hwnd, 1);
                var pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                var args = "shell-grant \"" + directory + "\" " + pid;
                desktop.Document.Application.ShellExecute(Application.ExecutablePath, args, directory, "open", 0);
            }
            catch (Exception error) { Log("Explorer launch failed: " + error.GetType().Name + ": " + error.Message); return 2; }

            var path = Path.Combine(directory, "shell.txt");
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (!File.Exists(path) && wait.ElapsedMilliseconds < 3000) System.Threading.Thread.Sleep(25);
            if (!File.Exists(path)) { Log("Explorer did not launch the focus grant helper."); return 2; }
            Log(File.ReadAllText(path).Trim());
            if (GetForegroundWindow() != fixture) { Log("The fixture lost focus before the shell retry."); return 2; }
            bool permitted = SetForegroundWindow(Handle);
            bool tookFocus = GetForegroundWindow() == Handle;
            Log("After Explorer launch: " + permitted + "; acquired: " + tookFocus);
            return tookFocus ? 0 : 1;
        }

        void Log(string message) { File.AppendAllText(Path.Combine(directory, "candidate.txt"), message + "\n"); }
    }

    static bool SendKey(IntPtr expectedForeground, ushort key)
    {
        if (GetForegroundWindow() != expectedForeground) return false;
        return SendInput(2, new[] { KeyEvent(key, false), KeyEvent(key, true) }, Marshal.SizeOf(typeof(Input))) == 2;
    }

    static bool SendKeyDown(IntPtr expectedForeground, ushort key)
    {
        return GetForegroundWindow() == expectedForeground &&
            SendInput(1, new[] { KeyEvent(key, false) }, Marshal.SizeOf(typeof(Input))) == 1;
    }

    static Input KeyEvent(ushort key, bool release)
    {
        return new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = key, Flags = release ? 2u : 0u } } };
    }

    [StructLayout(LayoutKind.Sequential)] struct Input { public uint Type; public InputData Data; }
    [StructLayout(LayoutKind.Explicit)] struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct MouseInput { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct RawKeyboardDevice { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }

    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", SetLastError = true)] static extern bool AttachThreadInput(uint thread, uint other, bool attach);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", SetLastError = true)] static extern bool AllowSetForegroundWindow(uint processId);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref RawKeyboardDevice device, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input, uint command, IntPtr data, ref uint size, uint headerSize);
}
