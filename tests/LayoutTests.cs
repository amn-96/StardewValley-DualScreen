using System.Collections.Generic;
using System.Linq;
using DualScreen;
using Microsoft.Xna.Framework;
using Xunit;

namespace DualScreen.Tests;

public class LayoutTests
{
    const int MinTarget = 40, TabCount = 7;

    /// <summary>One screen's rects: blocks sit side by side, groups are children laid out inside a parent,
    /// targets are everything tappable. Blocks and group parents must fit the canvas; group kids stay inside their parent.</summary>
    sealed record Screen(string Name, Rectangle[] Blocks, (Rectangle Parent, Rectangle[] Kids)[] Groups, Rectangle[] Targets, bool UnderHeader = false);

    static Rectangle[] Range(int count, System.Func<int, Rectangle> rect) => Enumerable.Range(0, count).Select(rect).ToArray();

    static Screen[] Screens(Layouts l)
    {
        var today = l.Today;
        var skills = l.Skills;
        var people = l.People;
        var craft = l.Craft;
        var tabs = l.TabSettings;
        var bag = l.Bag;
        var storage = l.Storage;
        var shop = l.Shop;
        var bundle = l.Bundle;
        var numpad = l.Numpad;
        var title = l.Title;
        var aim = l.Aim;
        // Slots are inside the card; the trash's label sits under it.
        var trashWithLabel = new Rectangle(bag.Trash.X, bag.Trash.Y, bag.Trash.Width, bag.Trash.Height + 36);
        var storageTrashWithLabel = new Rectangle(storage.Trash.X, storage.Trash.Y, storage.Trash.Width, storage.Trash.Height + 36);

        return new[]
        {
            new Screen("Header", new[] { l.Header.Bar }, new (Rectangle, Rectangle[])[0], Range(3, l.Header.Tab)),
            new Screen("Tab picker", new[] { l.Header.Picker(TabCount, l.Canvas.Width, l.Canvas.Height) },
                new[] { (l.Header.Picker(TabCount, 0, l.Canvas.Height), Range(TabCount, i => HeaderLayout.PickRow(l.Header.Picker(TabCount, 0, l.Canvas.Height), TabCount, i))) },
                Range(TabCount, i => HeaderLayout.PickRow(l.Header.Picker(TabCount, 0, l.Canvas.Height), TabCount, i))),
            new Screen("Today",
                new[] { today.Stat(0), today.Stat(1), today.Stat(2), today.Coming, today.Birthdays },
                new[] { (today.Birthdays, Range(4, today.Birthday).ToArray()) },
                new[] { today.Stat(1) }, UnderHeader: true),
            new Screen("Skills", new[] { skills.Card },
                new[] { (skills.Card, new[] { skills.Portrait, skills.Name, skills.Title, skills.Divider, skills.CC, skills.Mastery, skills.Close }
                    .Concat(Range(2, skills.Counter)).Concat(Range(5, skills.Row)).Concat(Range(3, skills.CounterCell)).ToArray()),
                    (skills.Card, new[] { skills.Profession }) },
                new[] { skills.Close }.Concat(Range(10, p => SkillsLayout.ProfessionHit(skills.Row(p / 2), p % 2))).ToArray(), UnderHeader: true),
            new Screen("Gifts", new[] { l.Gifts.Held, l.Gifts.Nearest },
                new[] { (l.Gifts.Held, Range(12, i => GiftsLayout.Head(l.Gifts.Content, i)).Concat(Range(12, i => GiftsLayout.Head(new Point(l.Gifts.Content.X, l.Gifts.Content.Y + 34 + GiftsLayout.HeadsHeight(12) + 8), i))).ToArray()) },
                Range(12, i => GiftsLayout.Head(l.Gifts.Content, i)), UnderHeader: true),
            new Screen("Here", new[] { l.Here.Card },
                new[]
                {
                    (l.Here.Card, new[] { l.Here.View }),
                    (l.Here.View, Range(40, i => l.Here.Fish(l.Here.View.Y, i)).Where(r => l.Here.View.Contains(r)).ToArray()),
                    (l.Here.View, Range(9, i => l.Here.Villager(l.Here.View.Y, i))),
                    (l.Here.Row(l.Here.View.Y), AnimalRow(l.Here.Row(l.Here.View.Y))),
                    (l.Here.Row(l.Here.View.Y), TableRow(l.Here.Row(l.Here.View.Y), 5)),
                    (l.Here.Row(l.Here.View.Y), TableRow(l.Here.Row(l.Here.View.Y), 4)),
                    (l.Here.Row(l.Here.View.Y), TableRow(l.Here.Row(l.Here.View.Y), 2)),
                },
                new Rectangle[0], UnderHeader: true),
            new Screen("People",
                new[] { people.ListCard, people.Detail },
                new[] { (people.ListCard, new[] { people.List }), (people.Detail, new[] { people.MapTab, people.GiftsTab, people.Map, people.Villager }) },
                Range(3, i => people.Row(i, 0)).Concat(new[] { people.MapTab, people.GiftsTab }).ToArray(), UnderHeader: true),
            new Screen("Craft",
                new[] { craft.GridCard, craft.Detail },
                new[] { (craft.GridCard, new[] { craft.Grid }), (craft.Detail, Range(6, craft.Ingredient).Append(craft.CraftButton).ToArray()) },
                new[] { craft.CraftButton }, UnderHeader: true),
            new Screen("TabSettings",
                Range(TabCount, tabs.Row).Append(tabs.Theme).ToArray(),
                Enumerable.Range(0, TabCount).Select(i => (tabs.Row(i), new[] { tabs.Show(i), tabs.Up(i), tabs.Down(i) })).ToArray(),
                Range(TabCount, tabs.Show).Concat(Range(TabCount, tabs.Up)).Concat(Range(TabCount, tabs.Down)).Append(tabs.Theme).ToArray(), UnderHeader: true),
            new Screen("Bag",
                new[] { bag.Slots, bag.Stack, bag.Held },
                new[] { (bag.Slots, Range(36, bag.Slot)) },
                Range(36, bag.Slot).Concat(new[] { bag.Stack, bag.Held, bag.Trash }).ToArray(), UnderHeader: true),
            new Screen("BagTrash", new[] { trashWithLabel }, new (Rectangle, Rectangle[])[0], new Rectangle[0]),
            new Screen("Storage",
                new[] { storage.Chest, storage.Bag, storage.Actions },
                new[]
                {
                    (Rectangle.Union(storage.Chest, storage.Prev), Range(36, storage.ChestSlot).Append(storage.Prev).Append(storage.Next).ToArray()),
                    (storage.Bag, Range(36, storage.BagSlot)),
                    (storage.Actions, new[] { storage.Fill, storage.Organize }),
                    (storage.Fill, new[] { storage.Minus, storage.Amount, storage.Plus, storage.Max }),
                },
                Range(36, storage.ChestSlot).Concat(Range(36, storage.BagSlot))
                    .Concat(new[] { storage.Prev, storage.Next, storage.Fill, storage.Organize, storage.Minus, storage.Amount, storage.Plus, storage.Max, storage.Trash }).ToArray()),
            new Screen("StorageTrash", new[] { storageTrashWithLabel }, new (Rectangle, Rectangle[])[0], new Rectangle[0]),
            new Screen("Bin picker", new[] { storage.Chest }, PickerGroups(storage.BinPicker, storage.Chest), PickerTargets(storage.BinPicker)),
            new Screen("Shop",
                new[] { shop.GridCard, shop.Info, shop.Bag },
                new[]
                {
                    (shop.GridCard, new[] { shop.Grid }),
                    (shop.Info, new[] { shop.InfoTap, shop.Buy(0), shop.Buy(1), shop.Buy(2) }),
                    (Rectangle.Union(shop.Bag, shop.RowPrev), Range(12, shop.BagSlot).Append(shop.RowPrev).Append(shop.RowNext).ToArray()),
                },
                Range(12, shop.BagSlot).Concat(Range(3, shop.Buy)).Concat(new[] { shop.RowPrev, shop.RowNext, shop.InfoTap }).ToArray()),
            new Screen("Shop arrows", new[] { shop.Info, shop.RowPrev, shop.RowNext }, new (Rectangle, Rectangle[])[0], new Rectangle[0]),
            new Screen("Shop picker", new[] { shop.Info }, PickerGroups(shop.Picker, shop.Info), PickerTargets(shop.Picker)),
            new Screen("Bundle",
                new[] { bundle.Top, bundle.Bag, bundle.Back, bundle.Reward },
                new[] { (bundle.Top, Range(20, bundle.Ingredient)), (bundle.Bag, Range(36, bundle.BagSlot)) },
                Range(36, bundle.BagSlot).Concat(Range(20, bundle.Ingredient)).Append(bundle.Back).ToArray()),
            new Screen("Bundle rooms", Range(10, bundle.Room), new (Rectangle, Rectangle[])[0], Range(10, bundle.Room)),
            new Screen("Numpad",
                new[] { numpad.Card },
                new[] { (numpad.Card, Range(12, numpad.Key).Append(numpad.Field).ToArray()) },
                Range(12, numpad.Key)),
            new Screen("Shipped", new[] { l.Finale.Total, l.Finale.Continue }, new (Rectangle, Rectangle[])[0], new[] { l.Finale.Continue }),
            new Screen("Level up", Range(2, l.Finale.Profession), new (Rectangle, Rectangle[])[0], Range(2, l.Finale.Profession).Append(l.Finale.Continue).ToArray()),
            new Screen("Title buttons", Range(4, title.Button), new (Rectangle, Rectangle[])[0], Range(4, title.Button)),
            new Screen("Save list",
                Range(4, title.SaveSlot).Concat(new[] { title.Back, title.SaveUp, title.SaveDown }).ToArray(),
                new (Rectangle, Rectangle[])[0],
                Range(4, title.SaveSlot).Concat(new[] { title.Back, title.SaveUp, title.SaveDown }).ToArray()),
            new Screen("Title notice", new[] { title.Notice, title.Back }, new (Rectangle, Rectangle[])[0], new[] { title.Back }),
            new Screen("Logo", new[] { l.Logo.Image, l.Logo.Skip }, new (Rectangle, Rectangle[])[0], new[] { l.Logo.Skip }),
            new Screen("Choices", new[] { l.Choice.Box }, new (Rectangle, Rectangle[])[0], new Rectangle[0]),
            new Screen("Aim",
                new[] { l.Header.Bar, aim.Map, aim.Bar },
                new[] { (aim.Bar, Range(12, aim.Slot)), (aim.Map, new[] { aim.Rotate }) },
                Range(12, aim.Slot).Append(aim.Rotate).ToArray()),
        };
    }

    /// <summary>An animal row: type icon, name, hearts, then the pet, fed and item columns.</summary>
    static Rectangle[] AnimalRow(Rectangle row)
    {
        var pet = HereLayout.Col(row, 3, 0);
        return new[]
        {
            new Rectangle(row.X, row.Y, HereLayout.IconW, row.Height),
            new Rectangle(row.X + HereLayout.IconW, row.Y, HereLayout.NameW(row, 3, HereLayout.HeartsW), row.Height),
            new Rectangle(pet.X - HereLayout.HeartsW, row.Y, HereLayout.HeartsW, row.Height),
            pet, HereLayout.Col(row, 3, 1), HereLayout.Col(row, 3, 2),
        };
    }

    /// <summary>A crop (5 columns), tree (4) or slayer (2) row: icon, name, then the value columns.</summary>
    static Rectangle[] TableRow(Rectangle row, int cols) =>
        Range(cols, i => HereLayout.Col(row, cols, i)).Append(new Rectangle(row.X, row.Y, HereLayout.IconW, row.Height))
            .Append(new Rectangle(row.X + HereLayout.IconW, row.Y, HereLayout.NameW(row, cols), row.Height)).ToArray();

    // Pages as measured on Droid Deck: each bottom screen with its top bar hidden and shown.
    [Theory]
    [InlineData(620, 540, 620, 540)] // Thor
    [InlineData(538, 405, 640, 480)] // Thor under the bar
    [InlineData(640, 480, 640, 480)] // Duo
    [InlineData(640, 417, 640, 417)] // Duo under the bar
    public void A_page_gets_the_screen_closest_to_its_shape(int pageW, int pageH, int w, int h)
    {
        var screen = BottomScreenLayout.ForShape(pageW, pageH);
        Assert.Equal((w, h), (screen.Width, screen.Height));
    }

    [Theory]
    [InlineData(620, 540)]
    [InlineData(640, 480)]
    [InlineData(640, 417)]
    public void Here_rows_leave_room_for_a_full_length_name(int w, int h)
    {
        var here = new Layouts(w, h, TabCount, 4).Here;
        var row = here.Row(0);
        Assert.True(HereLayout.NameW(row, 3, HereLayout.HeartsW) >= 220, "animal name column");
        Assert.True(HereLayout.NameW(row, 5) >= 160, "crop name column");
    }

    static (Rectangle, Rectangle[])[] PickerGroups(PickerLayout picker, Rectangle card) => new[]
    {
        (card, new[] { picker.Icon, picker.Region }),
        (picker.Region, new[] { picker.Minus, picker.Amount, picker.Plus, picker.Max, picker.Button }),
    };

    static Rectangle[] PickerTargets(PickerLayout picker) => new[] { picker.Minus, picker.Amount, picker.Plus, picker.Max, picker.Button };

    public static IEnumerable<object[]> Cases() =>
        from size in new[] { (620, 540), (640, 480), (640, 417) }
        let screens = Screens(new Layouts(size.Item1, size.Item2, TabCount, 4))
        from screen in screens
        select new object[] { size.Item1, size.Item2, screen.Name };

    static Screen Find(int w, int h, string name) => Screens(new Layouts(w, h, TabCount, 4)).Single(s => s.Name == name);

    static void NoOverlaps(string where, IReadOnlyList<Rectangle> rects)
    {
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
                Assert.False(rects[i].Intersects(rects[j]), $"{where}: {rects[i]} overlaps {rects[j]}");
    }

    [Theory]
    [InlineData(620, 540)]
    [InlineData(640, 480)]
    [InlineData(640, 417)]
    public void Tapping_a_tab_scrolls_it_fully_into_view(int w, int h)
    {
        var header = new Layouts(w, h, 8, 4).Header;
        for (int i = 0; i < 8; i++)
            foreach (int scroll in new[] { 0, header.MaxScroll(8) })
            {
                var tab = header.Tab(i);
                int shown = header.Reveal(i, scroll, 8);
                Assert.InRange(tab.X - shown, 0, w);
                Assert.InRange(tab.Right - shown, 0, w);
            }
    }

    [Theory, MemberData(nameof(Cases))]
    public void Rects_are_inside_the_canvas(int w, int h, string name)
    {
        var canvas = new Rectangle(0, 0, w, h);
        var screen = Find(w, h, name);
        foreach (var rect in screen.Blocks.Concat(screen.Groups.SelectMany(g => g.Kids.Append(g.Parent))).Concat(screen.Targets))
            Assert.True(canvas.Contains(rect), $"{name} at {w}x{h}: {rect} leaves the canvas");
    }

    [Theory, MemberData(nameof(Cases))]
    public void Siblings_do_not_overlap_and_kids_stay_in_their_parent(int w, int h, string name)
    {
        var screen = Find(w, h, name);
        NoOverlaps($"{name} at {w}x{h}", screen.Blocks);
        foreach (var (parent, kids) in screen.Groups)
        {
            NoOverlaps($"{name} at {w}x{h} in {parent}", kids);
            foreach (var kid in kids) Assert.True(parent.Contains(kid), $"{name} at {w}x{h}: {kid} leaves {parent}");
        }
    }

    [Theory, MemberData(nameof(Cases))]
    public void Touch_targets_are_at_least_40_px(int w, int h, string name)
    {
        foreach (var target in Find(w, h, name).Targets)
            Assert.True(target.Width >= MinTarget && target.Height >= MinTarget, $"{name} at {w}x{h}: target {target} is too small");
    }

    [Theory, MemberData(nameof(Cases))]
    public void Content_pages_sit_below_the_header(int w, int h, string name)
    {
        var screen = Find(w, h, name);
        if (!screen.UnderHeader) return;
        foreach (var rect in screen.Blocks) Assert.True(rect.Y >= Layout.TabH, $"{name} at {w}x{h}: {rect} overlaps the tab strip");
    }

    [Theory, InlineData(620, 540), InlineData(640, 480), InlineData(640, 417)]
    public void Skills_segments_stay_inside_their_row(int w, int h)
    {
        var skills = new Layouts(w, h, TabCount, 4).Skills;
        for (int i = 0; i < 5; i++)
        {
            var row = skills.Row(i);
            foreach (var part in Range(10, s => SkillsLayout.Segment(row, s)).Append(SkillsLayout.Level(row)))
                Assert.True(row.Contains(part), $"{w}x{h}: {part} outside {row}");
            Assert.False(SkillsLayout.Segment(row, 9).Intersects(SkillsLayout.Level(row)));
        }
    }

    // Today's Shop rects, as they were with the content shifted up by 58 - 6 for a menu takeover.
    static Rectangle WasShop(int x, int y, int w, int h) => new(x, y - 52, w, h);

    [Fact]
    public void Shop_at_thor_size_matches_the_old_rects()
    {
        var shop = new Layouts(620, 540, TabCount, 4).Shop;
        Assert.Equal(WasShop(8, 58, 604, 196), shop.GridCard);
        Assert.Equal(WasShop(16, 68, 580, 174), shop.Grid);
        Assert.Equal(WasShop(8, 262, 604, 132), shop.Info);
        Assert.Equal(WasShop(8, 262, 260, 132), shop.InfoTap);
        Assert.Equal(WasShop(8, 402, 604, 126), shop.Bag);
        Assert.Equal(new[] { WasShop(272, 330, 106, 56), WasShop(384, 330, 106, 56), WasShop(496, 330, 106, 56) }, Range(3, shop.Buy));
        Assert.Equal(Range(12, c => WasShop(16 + c * 49, 436, 49, 58)), Range(12, shop.BagSlot));
        Assert.Equal(WasShop(290, 262, 320, 130), shop.Picker.Region);
        Assert.Equal(WasShop(296, 270, 56, 52), shop.Picker.Minus);
        Assert.Equal(WasShop(356, 270, 76, 52), shop.Picker.Amount);
        Assert.Equal(WasShop(436, 270, 56, 52), shop.Picker.Plus);
        Assert.Equal(WasShop(500, 270, 100, 52), shop.Picker.Max);
        Assert.Equal(WasShop(296, 328, 304, 58), shop.Picker.Button);
        // Row arrows were 60x28 at (460|540, 404); they now reach 12 px up and down to make a 40 px target.
        Assert.Equal(WasShop(460, 396, 60, 40), shop.RowPrev);
        Assert.Equal(WasShop(540, 396, 60, 40), shop.RowNext);
    }

    [Fact]
    public void Bag_and_storage_at_thor_size_match_the_old_rects()
    {
        var layouts = new Layouts(620, 540, TabCount, 4);
        // Bag lives under the header: content shifted down by 70 - 58.
        Rectangle WasBag(int x, int y, int w, int h) => new(x, y + 12, w, h);
        Assert.Equal(new[] { WasBag(16, 66, 49, 60), WasBag(16, 134, 49, 60), WasBag(16, 194, 49, 60) }, new[] { layouts.Bag.Slot(0), layouts.Bag.Slot(12), layouts.Bag.Slot(24) });
        Assert.Equal(WasBag(8, 58, 604, 204), layouts.Bag.Slots);
        Assert.Equal(WasBag(8, 270, 604, 76), layouts.Bag.Stack);
        Assert.Equal(WasBag(8, 354, 604, 174), layouts.Bag.Held);
        Assert.Equal(WasBag(220, 280, 180, 180), layouts.Bag.Trash);

        var storage = layouts.Storage;
        Assert.Equal(WasShop(16, 94, 49, 52), storage.ChestSlot(0));
        Assert.Equal(WasShop(16, 300, 49, 52), storage.BagSlot(0));
        Assert.Equal(WasShop(8, 472, 298, 56), storage.Fill);
        Assert.Equal(WasShop(314, 472, 298, 56), storage.Organize);
        Assert.Equal(WasShop(68, 474, 48, 52), storage.Minus);
        Assert.Equal(WasShop(226, 474, 80, 52), storage.Max);
    }
}
