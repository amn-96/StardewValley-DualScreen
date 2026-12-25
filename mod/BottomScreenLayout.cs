using System;
using System.Linq;

namespace DualScreen;

/// <summary>A bottom screen: its canvas and the sizes that differ between screens. Everything else is
/// carved from the canvas by <see cref="Layouts"/>.</summary>
public sealed record BottomScreenLayout(int Width, int Height)
{
    public int StatH { get; init; }
    public int EventTop { get; init; }
    public int EventStep { get; init; }
    public int SkillRowH { get; init; }
    public int GiftsContentTop { get; init; }
    /// <summary>Visible rows of the Craft and Shop grids.</summary>
    public int GridRows { get; init; }
    public int ShopBagH { get; init; }
    public int BagSlotH { get; init; }
    public int StackH { get; init; }
    public int DescLines { get; init; }
    public int TrashSize { get; init; }
    /// <summary>Slot height in the cards that show two grids at once: storage and bundles.</summary>
    public int SlotH { get; init; }
    public int NumpadKeyH { get; init; }

    public static readonly BottomScreenLayout Thor = new(620, 540)
    {
        StatH = 84, EventTop = 48, EventStep = 32, SkillRowH = 44, GiftsContentTop = 86, GridRows = 3, ShopBagH = 126,
        BagSlotH = 60, StackH = 76, DescLines = 3, TrashSize = 180, SlotH = 52, NumpadKeyH = 76,
    };

    public static readonly BottomScreenLayout Duo = new(640, 480)
    {
        StatH = 80, EventTop = 44, EventStep = 30, SkillRowH = 40, GiftsContentTop = 86, GridRows = 3, ShopBagH = 126,
        BagSlotH = 52, StackH = 72, DescLines = 2, TrashSize = 150, SlotH = 52, NumpadKeyH = 76,
    };

    /// <summary>The Duo's screen below Droid Deck's top bar.</summary>
    public static readonly BottomScreenLayout DuoUnderBar = Duo with
    {
        Height = 417, GiftsContentTop = 80, GridRows = 2, ShopBagH = 124,
        BagSlotH = 42, StackH = 64, DescLines = 1, TrashSize = 130, SlotH = 42, NumpadKeyH = 62,
    };

    /// <summary>The screen closest in shape to a page of this size.</summary>
    public static BottomScreenLayout ForShape(int width, int height) =>
        new[] { Thor, Duo, DuoUnderBar }.MinBy(s => Math.Abs((double)s.Width / s.Height - (double)width / height));

    /// <summary>A canvas of any size, with the sizes of the tallest screen that fits in it.</summary>
    public static BottomScreenLayout ForCanvas(int width, int height) =>
        (height >= Thor.Height ? Thor : height >= Duo.Height ? Duo : DuoUnderBar) with { Width = width, Height = height };
}
