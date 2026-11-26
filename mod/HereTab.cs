using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using SObject = StardewValley.Object;

namespace DualScreen;

/// <summary>The Here tab: what's specific to the location you're standing in, as sections stacked in one scrolling card.</summary>
public partial class Panels
{
    // Height of everything the last draw laid out, which bounds the scroll.
    int hereHeight;

    static string Fit(string s, int width)
    {
        if (Game1.smallFont.MeasureString(s).X <= width) return s;
        while (s.Length > 1 && Game1.smallFont.MeasureString(s + "...").X > width) s = s[..^1];
        return s + "...";
    }

    /// <summary>Text centred in a column, <paramref name="dy"/> below its top.</summary>
    static void TextIn(SpriteBatch b, string s, Rectangle col, int dy, Color c) =>
        Text(b, s, new Vector2(col.Center.X - Game1.smallFont.MeasureString(s).X / 2, col.Y + dy), c);

    void AddHereKey(ref HashCode h)
    {
        var here = Game1.currentLocation;
        h.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(here)); h.Add(Game1.timeOfDay); h.Add(Game1.player.fishCaught.Length);
        if (here.GetData()?.FishAreas.Count > 0) h.Add(Game1.player.TilePoint);
        foreach (var villager in People()) h.Add(villager.currentLocation == here);
    }

    void DrawHere(SpriteBatch b)
    {
        var here = L.Here;
        Card(b, here.Card.X, here.Card.Y, here.Card.Width, here.Card.Height);
        DrawScrolled(b, here.View, () =>
        {
            int top = here.View.Y - gridScroll, y = top;
            y = DrawFish(b, y);
            if (y == top) y = DrawVillagers(b, y);
            hereHeight = y - top;
            gridScroll = Math.Min(gridScroll, MaxGridScroll);
        });
    }

    (GameLocation where, string area, int time, uint day, int caught) fishKey;
    List<(SObject fish, bool isNew, bool bundle)> fishHere = new();

    void RefreshFish()
    {
        var where = Game1.currentLocation;
        where.TryGetFishAreaForTile(Game1.player.Tile, out var area, out _);
        var key = (where, area, Game1.timeOfDay, Game1.stats.DaysPlayed, Game1.player.fishCaught.Length);
        if (key == fishKey) return;
        fishKey = key;
        fishHere = FishHere.Now(where, area)
            .Select(f => (f, !Game1.player.fishCaught.ContainsKey(f.QualifiedItemId), BundlesNeeding(f).Count > 0)).ToList();
    }

    int DrawFish(SpriteBatch b, int y)
    {
        RefreshFish();
        if (fishHere.Count == 0) return y;
        var here = L.Here;
        Text(b, "Fish biting now", new Vector2(here.View.X, y), Faint);
        y += HereLayout.HeaderH;
        for (int i = 0; i < fishHere.Count; i++)
        {
            var cell = here.Fish(y, i);
            SlotFrame(b, cell.X, cell.Y, HereLayout.FishCell);
            Item(b, fishHere[i].fish, cell.X + 2, cell.Y + 2, HereLayout.FishCell - 4);
            if (fishHere[i].bundle) b.Draw(Game1.mouseCursors, cell, new Rectangle(194, 388, 16, 16), Color.LimeGreen);
            if (fishHere[i].isNew) Icon(b, Game1.mouseCursors, FishIcon, cell.Right - 14, cell.Y - 2, 0.875f);
        }
        y += (fishHere.Count + here.FishCols - 1) / here.FishCols * (HereLayout.FishCell + HereLayout.FishGap) + 4;
        Icon(b, Game1.mouseCursors, FishIcon, here.View.X, y + 4, 1);
        Text(b, "Not caught", new Vector2(here.View.X + 20, y), Faint);
        b.Draw(Game1.mouseCursors, new Rectangle(here.View.X + 128, y + 4, 18, 18), new Rectangle(194, 388, 16, 16), Color.LimeGreen);
        Text(b, "Bundle", new Vector2(here.View.X + 152, y), Faint);
        return y + HereLayout.RowH + HereLayout.SectionGap;
    }

    int DrawVillagers(SpriteBatch b, int y)
    {
        var here = L.Here;
        var villagers = People().Where(v => v.currentLocation == Game1.currentLocation).ToList();
        if (villagers.Count == 0)
        {
            Text(b, "Nothing special here.", new Vector2(here.View.X, y), Faint);
            return y + HereLayout.HeaderH;
        }
        Text(b, "Here with you", new Vector2(here.View.X, y), Faint);
        y += HereLayout.HeaderH;
        for (int i = 0; i < villagers.Count; i++)
        {
            var cell = here.Villager(y, i);
            Head(b, villagers[i], cell.X, cell.Y + 2);
            Text(b, Fit(villagers[i].displayName, cell.Width - 44), new Vector2(cell.X + 40, cell.Y + 4));
        }
        return y + (villagers.Count + 2) / 3 * HereLayout.RowH;
    }
}
