using System;
using System.Runtime.InteropServices;
using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Hardware.Display;
using Android.Views;
using Android.Widget;
using StardewModdingAPI;
using StardewValley;

namespace DualScreen;

/// <summary>Cinderbox's screen: an Android ImageView in a window on the second display.</summary>
public partial class ModEntry
{
    Activity activity;
    Dialog window;
    ImageView view;
    readonly Bitmap[] bitmaps = new Bitmap[2];
    readonly BitmapDrawable[] drawables = new BitmapDrawable[2];
    readonly Java.Nio.ByteBuffer[] pixels = new Java.Nio.ByteBuffer[2];

    public const int AimBusyInterval = 2;

    public static bool SystemNightMode =>
        (Microsoft.Xna.Framework.Game.Activity.Resources.Configuration.UiMode & Android.Content.Res.UiMode.NightMask) == Android.Content.Res.UiMode.NightYes;

    bool ScreenReady => view != null;

    void OpenScreen(ModConfig config)
    {
        bool swapScreens = config.SwapScreens;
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
                SetCanvas(displaySize.X / 2, displaySize.Y / 2);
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
                    TouchAction? action = e.Event.ActionMasked switch
                    {
                        MotionEventActions.Down => TouchAction.Down,
                        MotionEventActions.Move => TouchAction.Move,
                        MotionEventActions.Up => TouchAction.Up,
                        MotionEventActions.Cancel => TouchAction.Cancel,
                        _ => null,
                    };
                    if (action is { } touch && view.Width > 0)
                        touches.Enqueue((touch, (int)(e.Event.GetX() * W / view.Width), (int)(e.Event.GetY() * H / view.Height)));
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
    void CloseScreen()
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
        if (activity.IsFinishing || activity.IsDestroyed) { CloseScreen(); return; }
        ui.PostDelayed(exitCheck, 500);
    }

    // One Java Runnable each, made once: a new one per frame (RunOnUiThread) meant ~30 new Java objects a
    // second for the garbage collector to cross-check, which costs pauses.
    Android.OS.Handler ui;
    Java.Lang.Runnable pushFrame, exitCheck, applyCare;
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

    // The Java-side copy runs on the UI thread so the game thread only pays for draw + readback.
    // Each flip has its own byte array, bitmap and drawable, so the next readback can't race it.
    void ShowFrame(int flip)
    {
        readyFlip = flip;
        ui.Post(pushFrame);
    }

    void ShowCare() => ui.Post(applyCare);

    /// <summary>UI thread. Touch coordinates stay right: Android maps them into the moved view.</summary>
    void ApplyCare()
    {
        var v = view;
        if (v == null) return;
        v.Alpha = careAlpha;
        v.TranslationX = Orbit[careOrbit].X * v.Width / W;
        v.TranslationY = Orbit[careOrbit].Y * v.Height / H;
    }

    BitmapDrawable NewDrawable(Bitmap bmp)
    {
        var d = new BitmapDrawable(activity.Resources, bmp);
        d.SetFilterBitmap(false);
        return d;
    }
}
