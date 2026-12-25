using System;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace DualScreen;

/// <summary>Droid Deck's screen: a web page on the bottom panel, fed frames over a loopback socket.</summary>
public partial class ModEntry
{
    // The Retroid Pocket Duo layout; the page scales it to whatever panel Droid Deck gives it.
    const int CanvasW = 640, CanvasH = 480, StatsTicks = 60 * 10;

    public static bool SystemNightMode { get; private set; }

    PageLink link;
    bool pageOpen;

    bool ScreenReady => pageOpen && link.Connected;

    void OpenScreen(ModConfig config)
    {
        var port = Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_PORT");
        if (port == null) { Monitor.Log("Not started by Droid Deck; bottom screen disabled.", LogLevel.Warn); return; }
        SetCanvas(CanvasW, CanvasH);
        link = new PageLink(int.Parse(port), Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_TOKEN"));
        Helper.Events.GameLoop.UpdateTicked += ReadPage;
    }

    void ReadPage(object sender, UpdateTickedEventArgs e)
    {
        while (link.Inbox.TryDequeue(out var message))
        {
            var part = message.Split(' ');
            switch (part[0])
            {
                // "t action x y"
                case "t":
                    touches.Enqueue(((TouchAction)int.Parse(part[1]), int.Parse(part[2]), int.Parse(part[3])));
                    break;
                // "hello width height density dark"
                case "hello":
                    Monitor.Log($"Page open: {part[1]}x{part[2]} CSS px at {part[3]}x density.", LogLevel.Info);
                    SystemNightMode = part[4] == "1";
                    pageOpen = true;
                    pendingRedraws = 2;
                    // A new page has no care state yet, and opening it counts as activity.
                    careOrbit = -1;
                    lastShowing = null;
                    break;
            }
        }
        if (e.IsMultipleOf(StatsTicks) && link.TakeStats() is { } stats) Monitor.Log(stats, LogLevel.Info);
    }

    void ShowFrame(int flip) => link.SendFrame(bytes[flip], W, H);

    void ShowCare() => link.Send(FormattableString.Invariant($"care {careAlpha} {Orbit[careOrbit].X} {Orbit[careOrbit].Y}"));

    void CloseScreen() => link.Dispose();
}
