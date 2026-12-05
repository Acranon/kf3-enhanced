using RecompOne.Runtime.Host.Window;

namespace KfIII;

/// <summary>
/// Hold to quit, for leaving without a keyboard: hold a controller button, or two
/// together, for three seconds and the game closes. Nothing is bound until the player
/// does it on Settings > Input > Gamepad, and binding is what turns it on.
///
/// The buttons stay in the game's pad read, so one the game uses can be held: Start
/// pauses the game and the count goes on, because it is taken on rendered frames and
/// not on the game's ticks.
/// </summary>
public static class QuitHold
{
    /// <summary>The bound button, and the second one of a combo; -1 is unbound.</summary>
    public sealed class Bind
    {
        public int Pad { get; set; } = -1;
        public int Pad2 { get; set; } = -1;
    }

    const long HoldMs = 3000, NoticeMs = 1000;
    static bool _enabled = true, _noticed;
    static long _since = -1;

    public static void Apply(bool on) => _enabled = on;

    public static void Install() => PanelManager.Register(new PadActions.FramePanel("kf3.quithold", Tick));

    static bool Held()
    {
        var bind = Controls.B.HoldQuit;
        return PadActions.IsDown(bind.Pad) && (bind.Pad2 < 0 || PadActions.IsDown(bind.Pad2));
    }

    static void Tick()
    {
        if (!_enabled || !Held()) { _since = -1; return; }
        long now = Environment.TickCount64;
        if (_since < 0) { _since = now; _noticed = false; }
        if (now - _since >= HoldMs) Quit();
        else if (now - _since >= NoticeMs && !_noticed)
        {
            _noticed = true;
            ToastNotifications.ShowText("Hold to quit", "Keep holding to quit...");
        }
    }

    // The same way out as closing the window.
    static void Quit()
    {
        Console.WriteLine("[KFIII] hold to quit: leaving");
        RecompOne.Runtime.Runtime.Shutdown();
        Environment.Exit(0);
    }
}
