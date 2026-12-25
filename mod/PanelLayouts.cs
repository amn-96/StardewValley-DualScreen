using System;
using Microsoft.Xna.Framework;
using static DualScreen.Layout;

namespace DualScreen;

// Every rect is in screen coordinates of the (w, h) canvas.

/// <summary>All panel layouts for one canvas size, built once.</summary>
public sealed class Layouts
{
    public readonly Rectangle Canvas, Page, Takeover;
    public readonly HeaderLayout Header;
    public readonly TodayLayout Today;
    public readonly SkillsLayout Skills;
    public readonly GiftsLayout Gifts;
    public readonly HereLayout Here;
    public readonly PeopleLayout People;
    public readonly CraftLayout Craft;
    public readonly TabSettingsLayout TabSettings;
    public readonly BagLayout Bag;
    public readonly StorageLayout Storage;
    public readonly ShopLayout Shop;
    public readonly BundleLayout Bundle;
    public readonly NumpadLayout Numpad;
    public readonly FinaleLayout Finale;
    public readonly TitleLayout Title;
    public readonly LogoLayout Logo;
    public readonly ChoiceLayout Choice;
    public readonly AimLayout Aim;

    public Layouts(int w, int h, int tabSettingRows, int saveSlots)
    {
        var screen = BottomScreenLayout.ForCanvas(w, h);
        Canvas = new(0, 0, w, h);
        Page = Layout.Page(w, h);
        Takeover = Layout.Takeover(w, h);
        Header = new(w);
        Today = new(screen);
        Skills = new(screen);
        Gifts = new(screen);
        Here = new(w, h);
        People = new(w, h);
        Craft = new(screen);
        TabSettings = new(w, h, tabSettingRows);
        Bag = new(screen);
        Storage = new(screen);
        Shop = new(screen);
        Bundle = new(screen);
        Numpad = new(screen);
        Finale = new(w, h);
        Title = new(w, h, saveSlots);
        Logo = new(w);
        Choice = new(w, h);
        Aim = new(w, h);
    }
}

public static class Grids
{
    /// <summary>Where a 12-column slot grid starts in a card: centred, <paramref name="top"/> below the card's top.</summary>
    public static Point Origin(Rectangle card, int top) => new(CenterIn(card, Cols * SlotW, 0).X, card.Y + top);

    /// <summary>The scrolling recipe/shop window inside its card, lined up with the slot grids.</summary>
    public static Rectangle RecipeView(Rectangle card, int rows) =>
        new(Origin(card, 10).X, card.Y + 10, RecipeCols * RecipeStep, rows * RecipeStep);
}

public sealed class HeaderLayout
{
    public const int TabW = 140, TabGap = 4;
    public readonly Rectangle Bar;

    public HeaderLayout(int w) => Bar = new(0, 0, w, TabH);

    /// <summary>Tab i unscrolled and not open.</summary>
    public Rectangle Tab(int i) => new(TabGap + i * (TabW + TabGap), 2, TabW, TabH - 6);

    public static int TabAt(int x, int scroll) => (x + scroll - TabGap) / (TabW + TabGap);

    public int MaxScroll(int count) => Math.Max(0, TabGap + count * (TabW + TabGap) - Bar.Width);

    /// <summary>The least scroll change that shows all of tab i.</summary>
    public int Reveal(int i, int scroll, int count) =>
        Math.Clamp(Math.Clamp(scroll, Tab(i).Right + TabGap - Bar.Width, Tab(i).X - TabGap), 0, MaxScroll(count));

    /// <summary>Scroll that centres tab i in the strip.</summary>
    public int ScrollTo(int i, int count) => Math.Clamp(Tab(i).Center.X - Bar.Width / 2, 0, MaxScroll(count));

    public const int PickW = 200, PickRowMax = 44, PickInset = 8;

    /// <summary>Hold-to-pick list dropped under the strip at the finger's x: one row per tab, kept on the canvas.</summary>
    public Rectangle Picker(int count, int x, int canvasH)
    {
        int rowH = Math.Min(PickRowMax, (canvasH - TabH - Pad - 2 * PickInset) / count);
        return new(Math.Clamp(x - PickW / 2, Pad, Bar.Width - PickW - Pad), TabH, PickW, rowH * count + 2 * PickInset);
    }

    public static Rectangle PickRow(Rectangle picker, int count, int i)
    {
        int rowH = (picker.Height - 2 * PickInset) / count;
        return new(picker.X + PickInset, picker.Y + PickInset + i * rowH, picker.Width - 2 * PickInset, rowH);
    }

    /// <summary>Row under y, clamped to the list; -1 while the finger is still on the strip.</summary>
    public static int PickAt(Rectangle picker, int count, int y) =>
        y < picker.Y ? -1 : Math.Clamp((y - picker.Y - PickInset) / ((picker.Height - 2 * PickInset) / count), 0, count - 1);
}

public sealed class TodayLayout
{
    public const int BirthdayRowH = 34, BirthdayTop = TextTop + 28;
    // Second line of a stat card; the font's ink sits ~3 px below the draw point.
    public const int StatLine2 = TextTop + 24;
    public readonly Rectangle Coming, Birthdays;
    public readonly int EventTop, EventStep, EventCount;
    readonly Point statOrigin, birthdayOrigin;
    readonly int statW, statH, birthdayW;

    public TodayLayout(BottomScreenLayout screen)
    {
        var area = Page(screen.Width, screen.Height);
        area.Height -= Pad;
        statW = (area.Width - 2 * Pad) / 3;
        statH = screen.StatH;
        statOrigin = TakeTop(ref area, statH, Pad).Location;
        // Birthdays: a label and two rows of two; Coming up gets everything else.
        Birthdays = TakeBottom(ref area, BirthdayTop + 2 * BirthdayRowH + 14, Pad);
        Coming = area;
        EventTop = screen.EventTop;
        EventStep = screen.EventStep;
        EventCount = (Coming.Height - EventTop - 10) / EventStep;
        birthdayOrigin = new(Birthdays.X + TextInset, Birthdays.Y + BirthdayTop);
        birthdayW = (Birthdays.Width - 2 * TextInset - Pad) / 2;
    }

    /// <summary>Luck, player, tomorrow's weather.</summary>
    public Rectangle Stat(int i) => Cell(statOrigin, 3, i, statW, statH, Pad);

    /// <summary>Birthday i: head, name, when, and the gift / checkmark at the right end.</summary>
    public Rectangle Birthday(int i) => Cell(birthdayOrigin, 2, i, birthdayW, BirthdayRowH, Pad);

    public Rectangle Mark(int i)
    {
        var row = Birthday(i);
        return new(row.Right - 28, row.Y + 2, 28, 28);
    }
}

/// <summary>The Skills overlay over Today: the game's skills page at 2x, with the portrait frame at its native 1x.</summary>
public sealed class SkillsLayout
{
    public const int RowW = 376, LabelW = 108, IconX = 112, IconSize = 20, BarsX = 138, BarStep = 18, BlockGap = 12, SegH = 18,
        PortraitW = 128, PortraitH = 192, LeftW = 148, CounterW = 74, CCW = 102, CCH = 96;
    public readonly Rectangle Card, Close, Portrait, Name, Title, Divider, CC, Mastery, Profession;
    readonly Point rowOrigin, counterOrigin, houseOrigin;
    readonly int rowH, houseW;

    public SkillsLayout(BottomScreenLayout screen)
    {
        Card = Page(screen.Width, screen.Height);
        rowH = screen.SkillRowH;
        Card.Height -= Pad;
        Close = new(Card.Right - 48, Card.Y + 4, 44, 44);
        var inner = Card;
        inner.Inflate(-TextInset, -TextInset);
        var left = TakeLeft(ref inner, LeftW, 12);
        Portrait = new(left.X + (LeftW - PortraitW) / 2, left.Y, PortraitW, PortraitH);
        Name = new(left.X, Portrait.Bottom + 2, LeftW, 30);
        Title = new(left.X, Name.Bottom, LeftW, 30);
        counterOrigin = new(left.X, Title.Bottom + 4);
        rowOrigin = inner.Location;
        Divider = new(inner.X, Row(4).Bottom + 6, inner.Width, 4);
        // A tapped profession covers everything under the skill rows.
        Profession = new(inner.X, Divider.Y, inner.Width, Card.Bottom - Pad - Divider.Y);
        CC = new(inner.X, Divider.Bottom + 8, CCW, CCH);
        var right = new Rectangle(CC.Right + 12, CC.Y, inner.Right - CC.Right - 12, CCH);
        Mastery = TakeTop(ref right, 28, 12);
        houseOrigin = right.Location;
        houseW = right.Width / 4;
    }

    public Rectangle Row(int i) => new(rowOrigin.X, rowOrigin.Y + i * rowH, RowW, rowH);

    /// <summary>Walnut count, Qi gem count: whichever are non-zero, packed from the left.</summary>
    public Rectangle Counter(int i) => Cell(counterOrigin, 2, i, CounterW, 32);

    /// <summary>House level (half the strip: "Level N" is the widest), then Skull Cavern depth and stardrops (a quarter each).</summary>
    public Rectangle CounterCell(int i) => i == 0
        ? new(houseOrigin.X, houseOrigin.Y, houseW * 2, 32)
        : new(houseOrigin.X + houseW * (i + 1), houseOrigin.Y, houseW, 32);

    /// <summary>Level block i (0-9) of a skill row; every fifth is wider.</summary>
    public static Rectangle Segment(Rectangle row, int i) =>
        new(row.X + BarsX + i * BarStep + (i >= 5 ? BlockGap : 0), row.Y + (row.Height - SegH) / 2, i % 5 == 4 ? 28 : 16, SegH);

    /// <summary>Where the level number sits, right of the last block; digits grow leftwards from its right edge.</summary>
    /// <summary>Touch target for the level-5 (tier 0) or level-10 (tier 1) block: the block widened to the row's height.</summary>
    public static Rectangle ProfessionHit(Rectangle row, int tier)
    {
        var hit = Segment(row, tier * 5 + 4);
        hit.Inflate(6, (row.Height - SegH) / 2);
        return hit;
    }

    public static Rectangle Level(Rectangle row) => new(row.Right - 30, row.Y + (row.Height - SegH) / 2, 30, SegH);
}

public sealed class GiftsLayout
{
    // Heads stay at a crisp 2x (32 px); the 40 px cell is the touch target and room for the selection frame.
    public const int HeadCell = 40, HeadsPerRow = 6, HeadRows = 2;
    public readonly Rectangle Held, Nearest;
    public readonly Point VillagerAt, Content;

    public GiftsLayout(BottomScreenLayout screen)
    {
        var area = Page(screen.Width, screen.Height);
        area.Height -= Pad;
        Held = TakeLeft(ref area, 296, 12);
        Nearest = area;
        VillagerAt = new(Nearest.X + TextInset, Nearest.Y + TextTop);
        Content = new(Held.X + TextInset, Held.Y + screen.GiftsContentTop);
    }

    /// <summary>Height of a loves/likes block: label, then the heads' rows (or one "Nobody" line).</summary>
    public static int HeadsHeight(int count) => 26 + (count == 0 ? 30 : (Math.Min(count, HeadsPerRow * HeadRows) + HeadsPerRow - 1) / HeadsPerRow * HeadCell);

    /// <summary>Head i of a loves/likes row whose label is at <paramref name="label"/>.</summary>
    public static Rectangle Head(Point label, int i) => Cell(new Point(label.X - 4, label.Y + 26), HeadsPerRow, i, HeadCell, HeadCell);
}

public sealed class HereLayout
{
    public const int RowH = 36, HeaderH = 30, HeartsW = 88, SectionGap = 8, IconW = 40, ColW = 72, FishCell = 44, FishGap = 4;
    public readonly Rectangle Card, View;
    public readonly int FishCols;

    public HereLayout(int w, int h)
    {
        Card = Page(w, h);
        Card.Height -= Pad;
        View = new(Card.X + TextInset, Card.Y + TextTop, Card.Width - 2 * TextInset, Card.Height - TextTop - TextInset);
        FishCols = View.Width / (FishCell + FishGap);
    }

    /// <summary>A full-width row whose top is at <paramref name="y"/>.</summary>
    public Rectangle Row(int y) => new(View.X, y, View.Width, RowH);

    /// <summary>Column i of <paramref name="cols"/> equal columns packed against a row's right edge.</summary>
    public static Rectangle Col(Rectangle row, int cols, int i) => new(row.Right - (cols - i) * ColW, row.Y, ColW, row.Height);

    /// <summary>What's left of a row for a name after its icon, <paramref name="cols"/> columns and <paramref name="extra"/> px more.</summary>
    public static int NameW(Rectangle row, int cols, int extra = 0) => row.Width - IconW - cols * ColW - extra;

    /// <summary>Fish i of a grid whose top is at <paramref name="y"/>.</summary>
    public Rectangle Fish(int y, int i) => Cell(new Point(View.X, y), FishCols, i, FishCell, FishCell, FishGap, FishGap);

    /// <summary>Villager i of three columns of rows, the first row's top at <paramref name="y"/>.</summary>
    public Rectangle Villager(int y, int i) => Cell(new Point(View.X, y), 3, i, View.Width / 3, RowH);
}

public sealed class PeopleLayout
{
    public const int RowH = 48;
    public readonly Rectangle ListCard, List, Detail, MapTab, GiftsTab, Map, Villager;

    public PeopleLayout(int w, int h)
    {
        var area = Page(w, h);
        ListCard = TakeLeft(ref area, 236, Pad);
        Detail = area;
        List = new(ListCard.X + 6, ListCard.Y + 8, ListCard.Width - 12, ListCard.Height - 16);
        var tabs = new Point(Detail.X + 10, Detail.Y + 8);
        MapTab = Cell(tabs, 2, 0, 168, 52, 6);
        GiftsTab = Cell(tabs, 2, 1, 168, 52, 6);
        var below = new Rectangle(Detail.X + 12, MapTab.Bottom + 10, Detail.Width - 24, Detail.Bottom - MapTab.Bottom - 22);
        // Portrait beside the name plus up to two lines of location.
        Villager = TakeBottom(ref below, 88);
        Map = below;
    }

    public Rectangle Row(int i, int scroll) => new(List.X, List.Y + i * RowH - scroll, List.Width, RowH - 4);
}

public sealed class CraftLayout
{
    public readonly Rectangle GridCard, Grid, Detail, CraftButton;
    readonly Point ingredients;

    public CraftLayout(BottomScreenLayout screen)
    {
        var area = Page(screen.Width, screen.Height);
        GridCard = TakeTop(ref area, screen.GridRows * RecipeStep + 22, Pad);
        Grid = Grids.RecipeView(GridCard, screen.GridRows);
        Detail = area;
        CraftButton = new(Detail.Right - 16 - 152, Detail.Bottom - 72, 152, 60);
        ingredients = new(Detail.X + 16, Detail.Y + 94);
    }

    /// <summary>Icon and have/need count, 3 per row so the last row clears the Craft button.</summary>
    public Rectangle Ingredient(int k) => Cell(ingredients, 3, k, 140, 32, 6, 14);
}

public sealed class TabSettingsLayout
{
    readonly Rectangle page;
    readonly int step, rowH;

    public TabSettingsLayout(int w, int h, int rows)
    {
        page = Page(w, h);
        step = Math.Min(76, page.Height / (rows + 1));
        // The gap between rows gives way before a row drops under a 40 px touch target.
        rowH = step - Math.Min(6, step - 40);
    }

    public Rectangle Theme => new(page.X, page.Y, page.Width, rowH);

    public Rectangle Row(int i) => new(page.X, page.Y + (i + 1) * step, page.Width, rowH);

    public Rectangle Down(int i)
    {
        var row = Row(i);
        return new(row.Right - 92, row.Y, 84, row.Height);
    }

    public Rectangle Up(int i)
    {
        var down = Down(i);
        return new(down.X - 90, down.Y, 84, down.Height);
    }

    public Rectangle Show(int i)
    {
        var up = Up(i);
        return new(up.X - 130, up.Y, 120, up.Height);
    }
}

public sealed class BagLayout
{
    public readonly Rectangle Slots, Stack, Held, Trash;
    public readonly int DescLines;
    readonly Point hotbar, backpack;
    readonly int slotH;

    public BagLayout(BottomScreenLayout screen)
    {
        var area = Page(screen.Width, screen.Height);
        slotH = screen.BagSlotH;
        Slots = TakeTop(ref area, 24 + 3 * slotH, Pad);
        Stack = TakeTop(ref area, screen.StackH, Pad);
        Held = area;
        DescLines = screen.DescLines;
        int x = Grids.Origin(Slots, 8).X;
        hotbar = new(x, Slots.Y + 8);
        backpack = new(x, hotbar.Y + slotH + 8);
        int trash = screen.TrashSize;
        Trash = CenterIn(new Rectangle(0, Slots.Bottom + 18, screen.Width, trash), trash, trash);
    }

    public Rectangle Slot(int i) => i < Cols
        ? Cell(hotbar, Cols, i, SlotW, slotH)
        : Cell(backpack, Cols, i - Cols, SlotW, slotH);
}

/// <summary>Amount picker (- / + / Max and a button) in the right of a card, from a top edge; item on its left.</summary>
public sealed class PickerLayout
{
    public readonly Rectangle Region, Icon, Minus, Amount, Plus, Max, Button;
    public readonly int TextX;

    public PickerLayout(Rectangle card, int top)
    {
        Region = new(card.Right - 322, top, 320, 130);
        Icon = new(card.X + 14, top + 12, 64, 64);
        TextX = card.X + 90;
        Minus = new(Region.X + 6, top + 8, 56, 52);
        Amount = new(Region.X + 66, top + 8, 76, 52);
        Plus = new(Region.X + 146, top + 8, 56, 52);
        Max = new(Region.X + 210, top + 8, 100, 52);
        Button = new(Region.X + 6, top + 66, 304, 58);
    }
}

/// <summary>Chest, shipping bin, geodes and other menus with your bag: two cards and a button row.</summary>
public sealed class StorageLayout
{
    public const int PageSize = 36;
    public readonly Rectangle Chest, Bag, Actions, Fill, Organize, Prev, Next, Minus, Amount, Plus, Max, Trash;
    public readonly PickerLayout BinPicker;
    readonly int slotH;

    public StorageLayout(BottomScreenLayout screen)
    {
        var area = Takeover(screen.Width, screen.Height);
        slotH = screen.SlotH;
        // A 36 px title row above three slot rows.
        Chest = TakeTop(ref area, 36 + 3 * slotH + 10, 4);
        Bag = TakeTop(ref area, 36 + 3 * slotH + 12, 4);
        Actions = TakeTop(ref area, 56);
        var buttons = Actions;
        Fill = TakeLeft(ref buttons, (Actions.Width - Pad) / 2, Pad);
        Organize = buttons;
        // Taller than the arrows drawn in them, to be easy to hit; they reach above the card edge.
        Next = new(Chest.Right - 52, Chest.Y - 4, 40, 40);
        Prev = new(Next.X - 60, Next.Y, 40, 40);
        // The button row turns into the amount picker for a long-pressed slot; Organize becomes its Go button.
        Minus = new(Fill.X + 60, Fill.Y + 2, 48, 52);
        Amount = new(Fill.X + 110, Fill.Y + 2, 52, 52);
        Plus = new(Fill.X + 164, Fill.Y + 2, 48, 52);
        Max = new(Fill.Right - 80, Fill.Y + 2, 80, 52);
        Trash = CenterIn(new Rectangle(0, Chest.Bottom + 20, screen.Width, 180), 180, 180);
        BinPicker = new(Chest, Chest.Y + 34);
    }

    public Rectangle ChestSlot(int i) => Cell(Grids.Origin(Chest, 36), Cols, i, SlotW, slotH);

    public Rectangle BagSlot(int i) => Cell(Grids.Origin(Bag, 36), Cols, i, SlotW, slotH);
}

public sealed class ShopLayout
{
    public readonly Rectangle GridCard, Grid, Info, InfoTap, Bag, RowPrev, RowNext;
    public readonly PickerLayout Picker;
    readonly Point buyOrigin;

    public ShopLayout(BottomScreenLayout screen)
    {
        var area = Takeover(screen.Width, screen.Height);
        GridCard = TakeTop(ref area, screen.GridRows * RecipeStep + 22, Pad);
        Info = TakeTop(ref area, 132, Pad);
        Bag = TakeTop(ref area, screen.ShopBagH);
        Grid = Grids.RecipeView(GridCard, screen.GridRows);
        InfoTap = new(Info.X, Info.Y, 260, Info.Height);
        Picker = new(Info, Info.Y);
        buyOrigin = new(Info.Right - 10 - 330, Info.Y + 68);
        // Taller than the arrows drawn in them, to be easy to hit; they reach above the card edge.
        RowNext = new(Bag.Right - 72, Bag.Y - 6, 60, 40);
        RowPrev = new(RowNext.X - 80, RowNext.Y, 60, 40);
    }

    /// <summary>Buy 1 / 5 / 25.</summary>
    public Rectangle Buy(int i) => Cell(buyOrigin, 3, i, 106, 56, 6);

    public Rectangle BagSlot(int c) => Cell(Grids.Origin(Bag, 34), Cols, c, SlotW, 58);
}

public sealed class BundleLayout
{
    public readonly Rectangle Top, Bag, Back, Reward;
    public readonly Point PickTitle;
    readonly Point roomOrigin, ingredientOrigin;
    readonly int roomCardW, slotH;

    public BundleLayout(BottomScreenLayout screen)
    {
        var area = Takeover(screen.Width, screen.Height);
        slotH = screen.SlotH;
        PickTitle = new(area.X + 14, area.Y + 6);
        roomOrigin = new(area.X, area.Y + 40);
        roomCardW = (area.Width - Pad) / 2;
        // Both cards fit a title row and three slot rows; the ingredient grid above needs no more.
        Top = TakeTop(ref area, 46 + 3 * slotH, 4);
        Bag = TakeTop(ref area, 46 + 3 * slotH);
        var backRow = TakeTop(ref area, 62);
        Back = TakeLeft(ref backRow, 200, Pad);
        Reward = backRow;
        ingredientOrigin = new(Top.X + 14, Top.Y + 38);
    }

    /// <summary>The room overview: up to 10 bundles, two across.</summary>
    public Rectangle Room(int i) => Cell(roomOrigin, 2, i, roomCardW, 66, Pad, 6);

    public Rectangle Ingredient(int i) => Cell(ingredientOrigin, 10, i, 54, 54, 4, 18);

    public Rectangle BagSlot(int i) => Cell(Grids.Origin(Bag, 36), Cols, i, SlotW, slotH);
}

public sealed class NumpadLayout
{
    public readonly Rectangle Card, Field;
    readonly Point keys;
    readonly int keyH;

    public NumpadLayout(BottomScreenLayout screen)
    {
        keyH = screen.NumpadKeyH;
        Card = new((screen.Width - 308) / 2, 24, 308, 96 + 4 * keyH + 3 * 8 + 20);
        Field = new(Card.X + 16, Card.Y + 16, 280, 64);
        keys = new(Card.X + 16, Card.Y + 96);
    }

    public Rectangle Key(int i) => Cell(keys, 3, i, 88, keyH, 8, 8);
}

/// <summary>End of day and level up: one big button, and the level-up profession choices.</summary>
public sealed class FinaleLayout
{
    public readonly Rectangle Continue, Total;
    /// <summary>Level up, from the top: banner, skill icon and title, all riding above the professions.</summary>
    public readonly int BannerY, SkillIconY, TitleY;
    readonly Point professions;

    public FinaleLayout(int w, int h)
    {
        Continue = CenterIn(new Rectangle(0, Math.Min(328, h - 126), w, 110), 400, 110);
        Total = CenterIn(new Rectangle(0, 150, w, 104), 512, 104);
        professions = new((w - 580) / 2, Math.Min(278, h - 182));
        TitleY = professions.Y - 18;
        SkillIconY = TitleY - 80;
        BannerY = Math.Min(30, SkillIconY - 136);
    }

    public Rectangle Profession(int k) => Cell(professions, 2, k, 280, 180, 20);
}

/// <summary>Title screen buttons and the save list. Slots shrink (up to 96 px) so the Back row fits the bottom.</summary>
public sealed class TitleLayout
{
    public readonly Rectangle Back, SaveUp, SaveDown, Notice;
    readonly Point buttonOrigin, slotOrigin;
    readonly int slotW, slotH;

    public TitleLayout(int w, int h, int saveSlots)
    {
        buttonOrigin = CenterIn(new Rectangle(0, 0, w, h), 456, 360).Location;
        var area = new Rectangle(Pad, 16, w - 2 * Pad, h - 16 - 12);
        var bottomRow = TakeBottom(ref area, 76, Pad);
        Back = TakeLeft(ref bottomRow, 200);
        SaveDown = TakeRight(ref bottomRow, 44, 4);
        SaveUp = TakeRight(ref bottomRow, 44);
        slotOrigin = area.Location;
        slotW = area.Width;
        slotH = Math.Min(96, (area.Height - (saveSlots - 1) * Pad) / saveSlots);
        Notice = CenterIn(new Rectangle(0, 200, w, 80), 400, 80);
    }

    /// <summary>The 2x2 grid of title buttons.</summary>
    public Rectangle Button(int i) => Cell(buttonOrigin, 2, i, 222, 174, 12, 12);

    public Rectangle SaveSlot(int k) => Cell(slotOrigin, 1, k, slotW, slotH, 0, Pad);
}

/// <summary>Cutscene and loading screens: the logo and the Skip sign under it.</summary>
public sealed class LogoLayout
{
    public readonly Rectangle Image, Skip;

    public LogoLayout(int w)
    {
        Image = CenterIn(new Rectangle(0, 40, w, 187), 398, 187);
        Skip = CenterIn(new Rectangle(0, 320, w, 120), 88, 60);
    }
}

/// <summary>The dialogue box's content box: room around it for the frame's 44 px left and 28-32 px other borders.</summary>
public sealed class ChoiceLayout
{
    public readonly Rectangle Box;

    public ChoiceLayout(int w, int h) => Box = new(48, 36, w - 48 - 32, h - 36 - 40);
}

public sealed class AimLayout
{
    public readonly Rectangle Map, Bar, Rotate;
    readonly Point slotOrigin;

    public AimLayout(int w, int h)
    {
        Bar = new(Pad, h - 64, w - 2 * Pad, 64);
        Map = new(0, TabH, w, Bar.Y - TabH);
        Rotate = new(w - Pad - 156, Bar.Y - 70, 156, 64);
        slotOrigin = Grids.Origin(Bar, 8);
    }

    public Rectangle Slot(int c) => Cell(slotOrigin, Cols, c, SlotW, 52);
}
