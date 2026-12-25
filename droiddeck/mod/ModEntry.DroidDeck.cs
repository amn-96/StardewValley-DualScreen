using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace DualScreen;

/// <summary>Droid Deck's screen: a web page on the bottom panel, fed frames over a loopback socket.</summary>
public partial class ModEntry
{
    const int StatsTicks = 60 * 10;

    // Each Aim frame is compressed and sent on the CPU, so 20/s while moving instead of 30.
    public const int AimBusyInterval = 3;

    public static bool SystemNightMode { get; private set; }

    PageLink link;
    bool pageOpen;

    bool ScreenReady => pageOpen && link.Connected;

    void OpenScreen(ModConfig config)
    {
        var port = Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_PORT");
        if (port == null) { Monitor.Log("Not started by Droid Deck; bottom screen disabled.", LogLevel.Warn); return; }
        // Until the page says what shape it is.
        SetCanvas(BottomScreenLayout.Duo.Width, BottomScreenLayout.Duo.Height);
        UseDirectReadback();
        link = new PageLink(int.Parse(port), Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_TOKEN"));
        Helper.Events.GameLoop.UpdateTicked += ReadPage;
    }

    delegate void GetIntegerv(uint name, out int value);
    delegate void BindTexture(uint target, int texture);
    delegate void GetTexImage(uint target, int level, uint format, uint type, byte[] pixels);

    [DllImport("SDL2")]
    static extern IntPtr SDL_GL_GetProcAddress(string name);

    static T Gl<T>(string name) => Marshal.GetDelegateForFunctionPointer<T>(SDL_GL_GetProcAddress(name));

    // MonoGame's GetData allocates a full-frame copy on every call, and the resulting GCs stall the game.
    void UseDirectReadback()
    {
        const uint Texture2D = 0x0DE1, TextureBinding2D = 0x8069, Rgba = 0x1908, UnsignedByte = 0x1401;
        var getInteger = Gl<GetIntegerv>("glGetIntegerv");
        var bindTexture = Gl<BindTexture>("glBindTexture");
        var getTexImage = Gl<GetTexImage>("glGetTexImage");
        readPixels = (target, pixels) =>
        {
            // MonoGame caches what is bound, so put it back.
            getInteger(TextureBinding2D, out int bound);
            bindTexture(Texture2D, Helper.Reflection.GetField<int>(target, "glTexture").GetValue());
            getTexImage(Texture2D, 0, Rgba, UnsignedByte, pixels);
            bindTexture(Texture2D, bound);
        };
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
                // "hello width height density dark", sent again whenever the page changes size.
                case "hello":
                    var screen = BottomScreenLayout.ForShape(int.Parse(part[1]), int.Parse(part[2]));
                    if (screen.Width != W || screen.Height != H) SetCanvas(screen.Width, screen.Height);
                    Monitor.Log($"Page open: {part[1]}x{part[2]} CSS px at {part[3]}x density, drawing {W}x{H}.", LogLevel.Info);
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
