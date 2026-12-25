using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using Stopwatch = System.Diagnostics.Stopwatch;
using XColor = Microsoft.Xna.Framework.Color;

namespace DualScreen;

public enum TouchAction { Down, Move, Up, Cancel }

/// <summary>Draws the panels offscreen with the game's own SpriteBatch and handles their touches. Each build adds
/// the screen that shows them: ModEntry.Cinderbox.cs or droiddeck/mod/ModEntry.DroidDeck.cs.</summary>
public partial class ModEntry : Mod
{
    // The canvas, shown scaled with no filtering so pixel art stays crisp.
    public static int W, H;

    readonly RenderTarget2D[] targets = new RenderTarget2D[2];
    SpriteBatch batch;
    Panels panels;
    byte[][] bytes;
    readonly ConcurrentQueue<(TouchAction action, int x, int y)> touches = new();
    int flip, frames;
    int pendingRedraws, lastKey;
    long drawTicks, readTicks;
    readonly Stopwatch timer = new();
    Action<RenderTarget2D, byte[]> readPixels = (target, pixels) => target.GetData(pixels);

    public override void Entry(IModHelper helper)
    {
        panels = new Panels(helper, Monitor);
        var config = helper.ReadConfig<ModConfig>();
        diagnostics = panels.diagnostics = config.Diagnostics;
        helper.Events.GameLoop.GameLaunched += (_, _) => OpenScreen(config);
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.GameLoop.DayStarted += (_, _) => panels.Crops.Invalidate();
        // Picking a crop by hand isn't a tool swing, but it lands in the bag; planting takes a seed out of it.
        helper.Events.Player.InventoryChanged += (_, e) => { if (e.IsLocalPlayer) panels.Crops.Invalidate(); };
    }

    void SetCanvas(int w, int h)
    {
        W = w;
        H = h;
        bytes = new[] { new byte[w * h * 4], new byte[w * h * 4] };
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i]?.Dispose();
            targets[i] = null;
        }
        panels.Resize(w, h);
    }

    void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
    {
        if (!ScreenReady) return;
        if (!diagnostics) { Update(e); return; }
        long a0 = GC.GetAllocatedBytesForCurrentThread(), t0 = Stopwatch.GetTimestamp();
        try { Update(e); }
        finally
        {
            modBytes += GC.GetAllocatedBytesForCurrentThread() - a0;
            modTicks += Stopwatch.GetTimestamp() - t0;
        }
    }

    bool diagnostics;
    long modBytes, modTicks;

    int renders, keyChanges;

    void Update(UpdateTickedEventArgs e)
    {
        if (Game1.quit) { CloseScreen(); return; }
        if (diagnostics) TrackFrame();
        panels.Tick();
        bool dark = careAlpha == 0;
        CareForPanel(!touches.IsEmpty);

        while (touches.TryDequeue(out var t))
        {
            // The touch that wakes a dark screen only wakes it: nothing was visible to aim at.
            if (dark) continue;
            panels.Touch(t.action, t.x, t.y);
            // Two renders: readback lags one frame behind the draw.
            pendingRedraws = 2;
        }

        if (pendingRedraws > 0) { pendingRedraws--; Render(); return; }
        // Redraw as soon as what the screen shows changes (two renders, as readback lags a frame): checked
        // every other tick so switching items with the triggers tracks smoothly, even on animated screens.
        if (e.IsMultipleOf(2))
        {
            int key = panels.StateKey();
            if (key != lastKey)
            {
                lastKey = key;
                keyChanges++;
                pendingRedraws = 1;
                Render();
                return;
            }
        }
        int interval = panels.AnimationInterval;
        if (interval > 0 ? e.IsMultipleOf((uint)interval) : e.IsMultipleOf(600)) Render();
    }

    // OLED care: the picture walks a 3x3 orbit one canvas pixel at a time, a step every 2 minutes; the screen
    // dims after 2 idle minutes and goes dark after 10. Idle = no touch and no change of panel.
    static readonly (int X, int Y)[] Orbit = { (0, 0), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    const int OrbitStepTicks = 60 * 120, DimTicks = 60 * 120, DarkTicks = 60 * 600;
    const float DimAlpha = 0.4f;
    int idleSince;
    string lastShowing;
    volatile float careAlpha = 1;
    volatile int careOrbit;

    void CareForPanel(bool touched)
    {
        string showing = panels.ShowingName;
        if (touched || showing != lastShowing) { idleSince = Game1.ticks; lastShowing = showing; }
        int idle = Game1.ticks - idleSince;
        float alpha = idle >= DarkTicks ? 0 : idle >= DimTicks ? DimAlpha : 1;
        int orbit = Game1.ticks / OrbitStepTicks % Orbit.Length;
        if (alpha == careAlpha && orbit == careOrbit) return;
        careAlpha = alpha;
        careOrbit = orbit;
        ShowCare();
    }

    void Render()
    {
        var gd = Game1.graphics.GraphicsDevice;
        batch ??= new SpriteBatch(gd);
        // Draw into one target while reading back the other: the previous frame is already
        // finished on the GPU, so the readback doesn't stall on this frame's draws.
        flip ^= 1;
        var draw = targets[flip] ??= new RenderTarget2D(gd, W, H);
        var read = targets[flip ^ 1] ??= new RenderTarget2D(gd, W, H);

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        timer.Restart();
        var oldTargets = gd.GetRenderTargets();
        var oldViewport = gd.Viewport;
        try { panels.PrepareOffscreen(gd, batch); }
        catch (Exception ex) { Monitor.LogOnce($"Item info failed: {ex}", LogLevel.Error); }
        gd.SetRenderTarget(draw);
        gd.Clear(new XColor(0, 0, 0));
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        try { panels.Draw(batch); }
        catch (Exception ex) { Monitor.LogOnce($"Panel draw failed: {ex}", LogLevel.Error); }
        batch.End();
        gd.SetRenderTargets(oldTargets);
        gd.Viewport = oldViewport;
        long drawn = timer.Elapsed.Ticks;

        int f = flip;
        var buf = bytes[f];
        readPixels(read, buf);
        long readDone = timer.Elapsed.Ticks;

        ShowFrame(f);

        drawTicks += drawn; readTicks += readDone - drawn;
        allocBytes += GC.GetAllocatedBytesForCurrentThread() - allocBefore;
        maxUpdate = Math.Max(maxUpdate, readDone);
        maxDraw = Math.Max(maxDraw, drawn);
        maxRead = Math.Max(maxRead, readDone - drawn);
        renderedThisTick = true;
        renders++;
        if (diagnostics && ++frames % 300 == 0)
        {
            Monitor.Log($"Bottom screen ms/update: draw {drawTicks / frames / 1e4:0.00}, read {readTicks / frames / 1e4:0.00}, worst {maxUpdate / 1e4:0.0} (draw {maxDraw / 1e4:0.0}, read {maxRead / 1e4:0.0}) on {panels.ShowingName}; mod allocates {allocBytes / frames / 1024.0:0.0} KB/update", LogLevel.Trace);
            drawTicks = readTicks = frames = 0;
            allocBytes = 0;
            maxUpdate = maxDraw = maxRead = 0;
        }
    }

    // Stutter diagnostics: every game frame over 50 ms (with what was in it), and the game's allocation rate.
    readonly Stopwatch frameClock = Stopwatch.StartNew(), rateClock = Stopwatch.StartNew();
    long maxUpdate, maxDraw, maxRead, allocBytes, rateBytes;
    bool renderedThisTick;
    int slowFrames, lastG0, lastG1, lastG2, rateG0, rateG1, rateG2;

    void TrackFrame()
    {
        double ms = frameClock.Elapsed.TotalMilliseconds;
        frameClock.Restart();
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        if (ms > 50)
        {
            slowFrames++;
            string gc = g2 != lastG2 ? "full" : g1 != lastG1 ? "gen1" : g0 != lastG0 ? "gen0" : "none";
            Monitor.Log($"Slow frame {ms:0} ms on {panels.ShowingName}: bottom-screen update {(renderedThisTick ? "yes" : "no")}, GC {gc}", LogLevel.Trace);
        }
        lastG0 = g0; lastG1 = g1; lastG2 = g2;
        renderedThisTick = false;

        if (rateClock.Elapsed.TotalSeconds >= 10)
        {
            long total = GC.GetTotalAllocatedBytes();
            double secs = rateClock.Elapsed.TotalSeconds;
            Monitor.Log($"[{panels.ShowingName}] mod: {modBytes / secs / 1024:0.0} KB/s, {modTicks * 1000.0 / Stopwatch.Frequency / secs:0.00} ms/s on the game thread, " +
                $"{renders / secs:0.0} renders/s ({keyChanges} from changes) | game: {(total - rateBytes) / secs / 1048576:0.00} MB/s, GCs gen0 {g0 - rateG0} gen1 {g1 - rateG1} full {g2 - rateG2}, slow frames {slowFrames}", LogLevel.Trace);
            rateBytes = total; rateG0 = g0; rateG1 = g1; rateG2 = g2; slowFrames = 0;
            modBytes = modTicks = 0; renders = keyChanges = 0;
            rateClock.Restart();
        }
    }

}

/// <summary>Saved to config.json: tab order, hidden tabs and the tab last open.</summary>
public class ModConfig
{
    public List<string> TabOrder { get; set; } = new() { "Today", "Gifts", "Here", "People", "Bag", "Craft", "Aim" };
    public List<string> HiddenTabs { get; set; } = new();
    /// <summary>"Auto" follows the Android night mode; otherwise "Light" or "Dark".</summary>
    public string Theme { get; set; } = "Auto";
    public string LastTab { get; set; } = "Today";
    /// <summary>Write performance numbers to the SMAPI log every 10 s (for troubleshooting stutter).</summary>
    public bool Diagnostics { get; set; } = false;
    /// <summary>Put the game on the second screen and the panels on the built-in one. Takes effect at launch.</summary>
    public bool SwapScreens { get; set; } = false;
    /// <summary>Leave New, Load, Co-op and Exit on the game's title screen too.</summary>
    public bool KeepStartupButtons { get; set; } = false;
}
