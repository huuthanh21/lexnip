using System.Runtime.InteropServices;
using System.Threading;

namespace Lexnip.App.Platform;

[Flags]
internal enum GamepadButtons : ushort
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 4,
    Right = 8,
    Start = 0x10,
    Back = 0x20,
    L3 = 0x40,
    R3 = 0x80,
    LB = 0x100,
    RB = 0x200,
    Guide = 0x400,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000
}

internal readonly record struct GamepadReading(
    int Slot, GamepadButtons Buttons, double LeftX, double LeftY,
    double RightX, double RightY, double LeftTrigger, double RightTrigger);

internal sealed class GamepadInput : IDisposable
{
    const ushort XInputButtons = 0xF3FF;
    const uint GuideButton = 1;
    const uint BackgroundGuide = 0x80;
    const int RegisterSystemButtonSlot = 9;
    const int UnregisterSlot = 12;
    const int SetFocusPolicySlot = 16;

    readonly SystemButtonCallback? callback;
    IntPtr input;
    ulong token;
    int guideDown;

    internal GamepadInput(bool useGuide)
    {
        if (!useGuide) return;

        callback = OnSystemButton;
        var iid = new Guid("20EFC1C7-5D9A-43BA-B26F-B807FA48609C");
        try
        {
            Marshal.ThrowExceptionForHR(GameInputInitialize(ref iid, out input));
            var setPolicy = Method<SetFocusPolicy>(SetFocusPolicySlot);
            var register = Method<RegisterSystemButton>(RegisterSystemButtonSlot);
            setPolicy(input, BackgroundGuide);
            Marshal.ThrowExceptionForHR(register(input, IntPtr.Zero, GuideButton, IntPtr.Zero, callback, out token));
        }
        catch (Exception error)
        {
            Dispose();
            throw new InvalidOperationException("Could not start GameInput v3 Guide detection. Install the registered system GameInput runtime or select a regular gamepad button.", error);
        }
    }

    internal bool GuideDown => Volatile.Read(ref guideDown) != 0;

    internal GamepadReading? ReadSingleGamepad()
    {
        GamepadReading? reading = null;
        for (int slot = 0; slot < 4; slot++)
        {
            if (ReadGamepad(slot) is not { } connected) continue;
            if (reading is not null) return null;
            reading = connected;
        }
        return reading;
    }

    internal GamepadReading? ReadGamepad(int slot)
    {
        if (XInputGetState((uint)slot, out var state) != 0) return null;
        return new GamepadReading(slot, (GamepadButtons)(state.Buttons & XInputButtons),
            NormalizeStick(state.LeftX), NormalizeStick(state.LeftY),
            NormalizeStick(state.RightX), NormalizeStick(state.RightY),
            state.LeftTrigger / 255.0, state.RightTrigger / 255.0);
    }

    static double NormalizeStick(short value) => value < 0 ? value / 32768.0 : value / 32767.0;

    void OnSystemButton(ulong callbackToken, IntPtr context, IntPtr device, ulong timestamp, uint current, uint previous)
    {
        Volatile.Write(ref guideDown, (current & GuideButton) != 0 ? 1 : 0);
    }

    T Method<T>(int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(input), slot * IntPtr.Size));

    public void Dispose()
    {
        if (input == IntPtr.Zero) return;
        if (token != 0) Method<Unregister>(UnregisterSlot)(input, token);
        Marshal.Release(input);
        input = IntPtr.Zero;
        token = 0;
        Volatile.Write(ref guideDown, 0);
        GC.KeepAlive(callback);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [DllImport("xinput1_4.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern uint XInputGetState(uint index, out XInputState state);

    // GameInput v3 ABI from Microsoft.GameInput 3.1.26100.6879 native/include/GameInput.h.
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
