using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Hardware.Display;
using Android.Views;
using Android.Widget;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using Stopwatch = System.Diagnostics.Stopwatch;
using XColor = Microsoft.Xna.Framework.Color;

namespace DualScreen;

/// <summary>Hosts the bottom-screen window: draws panels offscreen with the game's own
/// SpriteBatch, copies the pixels into an Android ImageView, and routes touches back.</summary>
public class ModEntry : Mod
{
    // Half the bottom display's real size (Thor 1240x1080 -> 620x540, Duo 1280x960 -> 640x480), set when the
    // window opens; shown at 2x with no filtering so pixel art stays crisp.
    public static int W, H;

    Activity activity;
    Dialog window;
    bool swapScreens;
    ImageView view;
    readonly RenderTarget2D[] targets = new RenderTarget2D[2];
    SpriteBatch batch;
    Panels panels;
    byte[][] bytes;
    readonly Bitmap[] bitmaps = new Bitmap[2];
    readonly BitmapDrawable[] drawables = new BitmapDrawable[2];
    readonly Java.Nio.ByteBuffer[] pixels = new Java.Nio.ByteBuffer[2];
    readonly ConcurrentQueue<(MotionEventActions action, int x, int y)> touches = new();
    int flip, frames;
    int pendingRedraws, lastKey;
    long drawTicks, readTicks;
    readonly Stopwatch timer = new();

    public override void Entry(IModHelper helper)
    {
        panels = new Panels(helper, Monitor);
        var config = helper.ReadConfig<ModConfig>();
        diagnostics = panels.diagnostics = config.Diagnostics;
        swapScreens = config.SwapScreens;
        helper.Events.GameLoop.GameLaunched += (_, _) => OpenWindow();
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.GameLoop.DayStarted += (_, _) => panels.Crops.Invalidate();
        // Picking a crop by hand isn't a tool swing, but it lands in the bag; planting takes a seed out of it.
        helper.Events.Player.InventoryChanged += (_, e) => { if (e.IsLocalPlayer) panels.Crops.Invalidate(); };
    }

    void OpenWindow()
    {
        activity = Microsoft.Xna.Framework.Game.Activity;
        if (activity == null) { Monitor.Log("No Android activity; bottom screen disabled.", LogLevel.Warn); return; }

        activity.RunOnUiThread(() =>
        {
            try
            {
                var dm = (DisplayManager)activity.GetSystemService(Android.Content.Context.DisplayService);
                var displays = dm.GetDisplays(DisplayManager.DisplayCategoryPresentation);
                if (displays.Length == 0) { Monitor.Log("No second screen found.", LogLevel.Warn); return; }

                // Presentation displays never include the built-in one, so a game launched on the second
                // screen gets the panels on the built-in screen rather than on top of itself.
                bool gameOnBuiltIn = activity.WindowManager.DefaultDisplay.DisplayId == Display.DefaultDisplay;
                // Android won't give the game a window on the built-in screen from the second one, so a swap keeps
                // the activity where it is and trades views: the game's GL view moves into the Presentation.
                bool swap = swapScreens && gameOnBuiltIn;
                var panelDisplay = gameOnBuiltIn && !swap ? displays[0] : dm.GetDisplay(Display.DefaultDisplay);

                var displaySize = new Point();
                panelDisplay.GetRealSize(displaySize);
                W = displaySize.X / 2;
                H = displaySize.Y / 2;
                bytes = new[] { new byte[W * H * 4], new byte[W * H * 4] };
                panels.Resize(W, H);
                Monitor.Log($"Panel screen {displaySize.X}x{displaySize.Y}{(swap ? " (swapped)" : "")}: drawing a {W}x{H} canvas.", LogLevel.Info);

                // Before the view exists: Render posts to these as soon as it sees the view.
                ui = new Android.OS.Handler(Android.OS.Looper.MainLooper!);
                pushFrame = new Java.Lang.Runnable(PushFrame);
                exitCheck = new Java.Lang.Runnable(CheckExit);
                applyCare = new Java.Lang.Runnable(ApplyCare);
                window = new Presentation(activity, displays[0]);
                // Never take key focus: the pad must keep driving the game.
                (swap ? activity.Window : window.Window).AddFlags(WindowManagerFlags.NotFocusable);
                view = new ImageView(activity);
                view.SetScaleType(ImageView.ScaleType.FitXy);
                view.SetBackgroundColor(Android.Graphics.Color.Black);
                // Black behind the view too: the orbit uncovers the window's edge and dimming fades to it.
                window.Window.SetBackgroundDrawable(new ColorDrawable(Android.Graphics.Color.Black));
                view.Touch += (_, e) =>
                {
                    // Consumed here, so the game never sees it and keeps its controller prompts.
                    e.Handled = true;
                    if (view.Width > 0)
                        touches.Enqueue((e.Event.ActionMasked, (int)(e.Event.GetX() * W / view.Width), (int)(e.Event.GetY() * H / view.Height)));
                };
                if (swap)
                {
                    var content = activity.FindViewById<ViewGroup>(Android.Resource.Id.Content);
                    var gameView = content.GetChildAt(0);
                    content.RemoveView(gameView);
                    window.SetContentView(gameView);
                    // The Presentation now has key focus, and its views don't handle D-pad keys (the stick comes as
                    // motion events, which the game view does take); hand keys to the activity as before the swap.
                    window.KeyPress += (_, e) => e.Handled = activity.DispatchKeyEvent(e.Event);
                    content.AddView(view);
                }
                else window.SetContentView(view);
                window.Show();
                ui.PostDelayed(exitCheck, 500);
            }
            catch (Exception ex) { Monitor.Log($"Couldn't open the bottom screen: {ex}", LogLevel.Error); }
        });

        // Hide while the app is paused or the Thor sleeps, so the panel never keeps it awake.
        Microsoft.Xna.Framework.AndroidGameActivity.Paused += (_, _) => window?.Hide();
        Microsoft.Xna.Framework.AndroidGameActivity.Resumed += (_, _) => window?.Show();
    }

    /// <summary>The game is quitting (title screen Exit): close the bottom window too, or it outlives the game.</summary>
    void CloseWindow()
    {
        if (window == null) return;
        var w = window;
        window = null;
        view = null;
        Monitor.Log("Game is exiting; closing the bottom screen.", LogLevel.Trace);
        activity.RunOnUiThread(() => w.Dismiss());
        // Title-screen Exit only closes the game's screen; Cinderbox keeps the process (and its music) running.
        // Nothing is in progress on the title, so end the app once SMAPI has had a moment to flush its log.
        if (Game1.quit)
        {
            Monitor.Log("Exit pressed; ending the app.", LogLevel.Trace);
            // A plain background timer: Android's main thread stops running posted work once the game screen closes.
            System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ => Android.OS.Process.KillProcess(Android.OS.Process.MyPid()));
        }
    }

    /// <summary>The game loop stops when the game exits, so also watch from Android's side: once the game's
    /// activity is finishing, close the bottom window.</summary>
    void CheckExit()
    {
        if (window == null) return;
        if (activity.IsFinishing || activity.IsDestroyed) { CloseWindow(); return; }
        ui.PostDelayed(exitCheck, 500);
    }

    // One Java Runnable each, made once: a new one per frame (RunOnUiThread) meant ~30 new Java objects a
    // second for the garbage collector to cross-check, which costs pauses.
    Android.OS.Handler ui;
    Java.Lang.Runnable pushFrame, exitCheck;
    volatile int readyFlip = -1;

    /// <summary>UI thread: copy the latest read-back frame into its bitmap and show it.</summary>
    void PushFrame()
    {
        var v = view;
        int f = readyFlip;
        if (v == null || f < 0) return;
        var buf = bytes[f];
        var direct = pixels[f] ??= Java.Nio.ByteBuffer.AllocateDirect(buf.Length);
        Marshal.Copy(buf, 0, Android.Runtime.JNIEnv.GetDirectBufferAddress(direct.Handle), buf.Length);
        direct.Rewind();
        var bmp = bitmaps[f] ??= Bitmap.CreateBitmap(W, H, Bitmap.Config.Argb8888);
        bmp.CopyPixelsFromBuffer(direct);
        v.SetImageDrawable(drawables[f] ??= NewDrawable(bmp));
        v.Invalidate();
    }

    void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
    {
        if (view == null) return;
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
        if (Game1.quit) { CloseWindow(); return; }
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
    Java.Lang.Runnable applyCare;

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
        ui.Post(applyCare);
    }

    /// <summary>UI thread. Touch coordinates stay right: Android maps them into the moved view.</summary>
    void ApplyCare()
    {
        var v = view;
        if (v == null) return;
        v.Alpha = careAlpha;
        v.TranslationX = Orbit[careOrbit].X * v.Width / W;
        v.TranslationY = Orbit[careOrbit].Y * v.Height / H;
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
        read.GetData(buf);
        long readDone = timer.Elapsed.Ticks;

        // The Java-side copy runs on the UI thread so the game thread only pays for draw + readback.
        // Each flip has its own byte array, bitmap and drawable, so the next readback can't race it.
        readyFlip = f;
        ui.Post(pushFrame);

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

    BitmapDrawable NewDrawable(Bitmap bmp)
    {
        var d = new BitmapDrawable(activity.Resources, bmp);
        d.SetFilterBitmap(false);
        return d;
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
}
