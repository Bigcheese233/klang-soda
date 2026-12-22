using System.Runtime.InteropServices;

namespace Klang_WinUI.Services;

// Windows may assign the driving controller to any XInput slot, even when slot 0 is idle.
internal sealed class HorizonGamepads
{
    private const int SlotCount = 4;
    private readonly Func<int, HorizonDirection?> _read;
    private readonly HorizonButtons[] _buttons = [new(), new(), new(), new()];
    private readonly long[] _retryAt = new long[SlotCount];
    public HorizonDirection Pressed { get; private set; }
    public int PressedSlots { get; private set; }

    public HorizonGamepads(Func<int, HorizonDirection?>? read = null) => _read = read ?? ReadDirection;

    public void Reset()
    {
        Pressed = HorizonDirection.None;
        PressedSlots = 0;
        foreach (var buttons in _buttons)
            buttons.Read(false, HorizonDirection.None, HorizonDirection.None);
    }

    public int Read(long now, bool eligible, HorizonDirection enabled, bool diagnostics = false)
    {
        if (!eligible && !diagnostics) { Reset(); return 0; }
        var previous = Pressed;
        Pressed = HorizonDirection.None;
        PressedSlots = 0;
        int step = 0;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (now < _retryAt[slot]) continue;
            var input = _read(slot);
            // Poll connected pads at the normal cadence, but avoid probing absent devices every frame.
            if (!input.HasValue) _retryAt[slot] = now + 1000;
            var direction = input.GetValueOrDefault();
            Pressed |= direction;
            if (direction != HorizonDirection.None) PressedSlots |= 1 << slot;
            int edge = _buttons[slot].Read(eligible && input.HasValue, direction, enabled);
            if (edge != 0 && (previous & direction) == 0) step = edge;
        }
        // A physical controller and its virtual copy can report the same press on adjacent ticks.
        return Pressed == (HorizonDirection.Left | HorizonDirection.Right) ? 0 : step;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint index, out PadState state);

    private static HorizonDirection? ReadDirection(int slot)
    {
        if (XInputGetState((uint)slot, out var state) != 0) return null;
        return (HorizonDirection)state.Buttons & (HorizonDirection.Left | HorizonDirection.Right);
    }
}
