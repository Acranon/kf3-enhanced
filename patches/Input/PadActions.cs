using RecompOne.Runtime.Config;
using RecompOne.Runtime.Events;
using RecompOne.Runtime.Hardware;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Host.Window;

namespace KfIII;

/// <summary>
/// The port's own actions on controller buttons: the full map, quick save and quick
/// load, each bound on Settings > Input > Gamepad. Nothing is bound until the player
/// does it.
///
/// A bind is the controller's own button as the runtime numbers it (an SDL button, or
/// from 100 up a trigger or a stick direction), not a PlayStation button, so one the
/// game has no use for can be given to the port. While a button bound to an action is
/// held, the PlayStation button it is also mapped to is taken out of the game's pad
/// read, so one press does one thing.
///
/// The buttons are polled once a rendered frame, so they work wherever the keys do,
/// including the title screen and the full map, which holds the game.
/// </summary>
public static class PadActions
{
    /// A waiting bind button asks for every frame; this long without being asked and
    /// the settings page is taken to be closed.
    const long CaptureTimeoutMs = 500;

    /// Buttons pressed to make a bind: ignored by the game and the port until released.
    static readonly HashSet<int> _captured = [];
    static long _captureAt = -CaptureTimeoutMs;
    static bool _mapDown, _saveDown, _loadDown;

    /// <summary>Is a bind button on the settings page waiting for a press?</summary>
    public static bool Capturing => Environment.TickCount64 - _captureAt < CaptureTimeoutMs;

    public static void KeepCapturing() => _captureAt = Environment.TickCount64;

    public static void EndCapture() => _captureAt = -CaptureTimeoutMs;

    /// <summary>A button just taken for a bind, so that binding it does not also use it.</summary>
    public static void Capture(int button) => _captured.Add(button);

    public static void Install()
    {
        Event.AddListener<PadReadEvent>(TakeFromGame);
        // This arrives while the host is polled, ahead of the game's pad read in the
        // same frame, which is earlier than the settings page can see the press.
        Event.AddListener<ControllerEvent>(e => { if (e.Pressed && Capturing) Capture(e.Button); });
        PanelManager.Register(new FramePanel("kf3.padactions", Poll));
    }

    /// <summary>Is the bound button held, and free to act? Never for -1 (unbound).</summary>
    public static bool IsDown(int button) =>
        button >= 0 && !Capturing && !_captured.Contains(button) && HostWindow.IsPadButtonDown(button);

    /// <summary>True on the frame the bound button goes down; <paramref name="wasDown"/>
    /// is the caller's memory of the frame before.</summary>
    public static bool Pressed(int button, ref bool wasDown)
    {
        bool down = IsDown(button), pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    static void Poll()
    {
        ForgetReleased();
        if (Pressed(Controls.B.MapPad, ref _mapDown)) AutomapView.ToggleFull();
        if (Pressed(Controls.B.QuickSavePad, ref _saveDown)) SaveState.RequestSave();
        if (Pressed(Controls.B.QuickLoadPad, ref _loadDown)) SaveState.RequestLoad();
    }

    static void ForgetReleased() => _captured.RemoveWhere(b => !HostWindow.IsPadButtonDown(b));

    /// <summary>On the game's pad read: removes the buttons the port is using.</summary>
    static void TakeFromGame(PadReadEvent e)
    {
        if (e.Port != 0) return;
        ForgetReleased();
        int taken = HeldMask(Controls.B.QuickSavePad) | HeldMask(Controls.B.QuickLoadPad);
        if (Automap.Enabled) taken |= HeldMask(Controls.B.MapPad);
        foreach (int b in _captured) taken |= PsxMask(b);
        // The pad word is active low (a set bit is a released button), with its two
        // bytes swapped against Controller's layout.
        e.Buttons |= (ushort)((taken >> 8) | (taken << 8));
    }

    static int HeldMask(int button) => button >= 0 && HostWindow.IsPadButtonDown(button) ? PsxMask(button) : 0;

    /// <summary>The PlayStation buttons (<see cref="Controller"/> bits) a controller
    /// button is mapped to on the pad table.</summary>
    static int PsxMask(int button)
    {
        var pad = ConfigManager.Game.PadFor(0);
        int mask = 0;
        void Add(int[] mapped, int bit) { if (Array.IndexOf(mapped, button) >= 0) mask |= bit; }
        Add(pad.Cross, Controller.Cross);
        Add(pad.Circle, Controller.Circle);
        Add(pad.Square, Controller.Square);
        Add(pad.Triangle, Controller.Triangle);
        Add(pad.L1, Controller.L1);
        Add(pad.R1, Controller.R1);
        Add(pad.L2, Controller.L2);
        Add(pad.R2, Controller.R2);
        Add(pad.L3, Controller.L3);
        Add(pad.R3, Controller.R3);
        Add(pad.Start, Controller.Start);
        Add(pad.Select, Controller.Select);
        Add(pad.Up, Controller.Up);
        Add(pad.Down, Controller.Down);
        Add(pad.Left, Controller.Left);
        Add(pad.Right, Controller.Right);
        return mask;
    }

    /// <summary>A panel that draws nothing and runs once a rendered frame.</summary>
    public sealed class FramePanel(string name, Action tick) : IFloatingPanel
    {
        public string Name => name;
        public bool IsOpen { get => true; set { } }
        public void Draw() => tick();
    }
}
