using Microsoft.Xna.Framework;

namespace DualScreen;

/// <summary>Rectangle carving for the panel layouts, plus the two areas panels are laid out in.
/// Only Rectangle/Point, so the layouts can be unit-tested without the game.</summary>
public static class Layout
{
    public const int TabH = 64, Pad = 8, Cols = 12, SlotW = 49;
    // Card borders are ~12 px thick at 2x; text closer than this reads as touching the frame.
    public const int TextInset = 16, TextTop = 14;
    // Craft and Shop scroll a 10-wide grid of 56 px slots on a 58 px step.
    public const int RecipeCols = 10, RecipeStep = 58, RecipeSize = 56;
    // Page height of the Thor's 540 px canvas; shorter pages (the Duo's 480) get the compact variants.
    public const int RoomyPageH = 470;

    /// <summary>Below the tab strip, down to the bottom edge.</summary>
    public static Rectangle Page(int w, int h) => new(Pad, TabH + 6, w - 2 * Pad, h - TabH - 6);

    /// <summary>Menu takeovers hide the tab strip, so content starts near the top.</summary>
    public static Rectangle Takeover(int w, int h) => new(Pad, 6, w - 2 * Pad, h - 6);

    public static Rectangle TakeTop(ref Rectangle r, int h, int gap = 0)
    {
        var taken = new Rectangle(r.X, r.Y, r.Width, h);
        r.Y += h + gap;
        r.Height -= h + gap;
        return taken;
    }

    public static Rectangle TakeBottom(ref Rectangle r, int h, int gap = 0)
    {
        var taken = new Rectangle(r.X, r.Bottom - h, r.Width, h);
        r.Height -= h + gap;
        return taken;
    }

    public static Rectangle TakeLeft(ref Rectangle r, int w, int gap = 0)
    {
        var taken = new Rectangle(r.X, r.Y, w, r.Height);
        r.X += w + gap;
        r.Width -= w + gap;
        return taken;
    }

    public static Rectangle TakeRight(ref Rectangle r, int w, int gap = 0)
    {
        var taken = new Rectangle(r.Right - w, r.Y, w, r.Height);
        r.Width -= w + gap;
        return taken;
    }

    /// <summary>Cell i of a row-major grid with <paramref name="cols"/> columns, starting at <paramref name="origin"/>.</summary>
    public static Rectangle Cell(Point origin, int cols, int i, int cellW, int cellH, int gapX = 0, int gapY = 0) =>
        new(origin.X + i % cols * (cellW + gapX), origin.Y + i / cols * (cellH + gapY), cellW, cellH);

    public static Rectangle CenterIn(Rectangle outer, int w, int h) =>
        new(outer.X + (outer.Width - w) / 2, outer.Y + (outer.Height - h) / 2, w, h);
}
