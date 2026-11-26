using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using StardewValley.TokenizableStrings;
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

    static readonly Dictionary<string, Item> itemCache = new();

    static Item Cached(string qualifiedId) => itemCache.TryGetValue(qualifiedId, out var cached) ? cached : itemCache[qualifiedId] = ItemRegistry.Create(qualifiedId);

    // A tab with something here pulses once a second; 10 redraws a second is smooth enough for a slow fade.
    const int GlowInterval = 6;
    static readonly Color IdleTab = new(200, 160, 120), GlowTab = new(255, 236, 150);

    static float Pulse => 0.5f + 0.5f * MathF.Sin(Game1.ticks / 60f * MathF.Tau);

    bool HereGlowing => hereHasContent && HeaderShown && Showing is Tab shown && shown != Tab.Here && !config.HiddenTabs.Contains(nameof(Tab.Here));

    // Sampled twice a second: what's here and a fingerprint of its state, so the key stays cheap.
    bool hereHasContent;
    int hereContentKey;

    void RefreshHereContent()
    {
        var h = new HashCode();
        var house = Game1.currentLocation as AnimalHouse;
        foreach (var animal in house?.animals.Values ?? Enumerable.Empty<FarmAnimal>())
        {
            h.Add(animal.myID.Value); h.Add(animal.friendshipTowardFarmer.Value / 200); h.Add(animal.wasPet.Value || animal.wasAutoPet.Value);
            h.Add(animal.fullness.Value >= 200); h.Add(ToolReady(animal) ? animal.currentProduce.Value : null);
        }
        if (house != null) { h.Add(OnFloor(house)); h.Add(Game1.getFarm().piecesOfHay.Value); }
        var crops = Crops.At(Game1.currentLocation);
        h.Add(crops.Key);
        RefreshFish();
        var goals = SlayerGoalsHere();
        foreach (var (id, goal) in goals) { h.Add(Killed(goal)); h.Add(AdventureGuild.HasCollectedReward(Game1.player, id)); }
        hereContentKey = h.ToHashCode();
        hereHasContent = house?.animals.Length > 0 || ShopDoors(Game1.currentLocation).Count > 0 || crops.Crops.Count + crops.Trees.Count > 0 || goals.Count > 0 || fishHere.Count > 0;
    }

    void AddHereKey(ref HashCode h)
    {
        var here = Game1.currentLocation;
        h.Add(hereContentKey);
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
            y = DrawAnimals(b, y);
            y = DrawCrops(b, y);
            y = DrawShops(b, y);
            y = DrawFish(b, y);
            y = DrawSlayer(b, y);
            if (y == top) y = DrawVillagers(b, y);
            hereHeight = y - top;
            gridScroll = Math.Min(gridScroll, MaxGridScroll);
        });
    }

    static bool ToolReady(FarmAnimal animal) =>
        animal.currentProduce.Value != null && animal.isAdult() && animal.GetAnimalData().HarvestTool != null;

    // Produce a coop or barn animal dropped overnight; it stays on the floor until picked up.
    static int OnFloor(AnimalHouse house) => house.objects.Values.Count(o => !o.CanBeSetDown);

    /// <summary>A faint section title with column labels over the right-hand columns; returns the y below it.</summary>
    int ColumnHeader(SpriteBatch b, int y, string title, string[] labels)
    {
        var row = L.Here.Row(y);
        Text(b, title, new Vector2(row.X, y), Faint);
        for (int i = 0; i < labels.Length; i++) TextIn(b, labels[i], HereLayout.Col(row, labels.Length, i), 0, Faint);
        return y + HereLayout.HeaderH;
    }

    static readonly string[] AnimalCols = { "Pet", "Fed", "Item" };

    int DrawAnimals(SpriteBatch b, int y)
    {
        if (Game1.currentLocation is not AnimalHouse { animals.Length: > 0 } house) return y;
        var here = L.Here;
        y = ColumnHeader(b, y, $"Animals {house.animals.Length}/{house.animalLimit.Value}", AnimalCols);
        foreach (var animal in house.animals.Values)
        {
            var row = here.Row(y);
            var (pet, fed, produce) = (HereLayout.Col(row, 3, 0), HereLayout.Col(row, 3, 1), HereLayout.Col(row, 3, 2));
            if (animal.GetAnimalData() is { ShopTexture: not null } data)
            {
                float scale = Math.Min(32f / data.ShopSourceRect.Width, 32f / data.ShopSourceRect.Height);
                Icon(b, Game1.content.Load<Texture2D>(data.ShopTexture), data.ShopSourceRect,
                    row.X + (32 - (int)(data.ShopSourceRect.Width * scale)) / 2, row.Y + (32 - (int)(data.ShopSourceRect.Height * scale)) / 2 + 2, scale);
            }
            Text(b, Fit(animal.displayName, HereLayout.NameW(row, 3, HereLayout.HeartsW)), new Vector2(row.X + HereLayout.IconW, row.Y + 4));
            Hearts(b, Math.Min(animal.friendshipTowardFarmer.Value / 200, 5), pet.X - HereLayout.HeartsW, row.Y + 12, 5);
            Icon(b, Game1.mouseCursors, animal.wasPet.Value || animal.wasAutoPet.Value ? CheckOn : CheckOff, pet.Center.X - 9, row.Y + 9, 2);
            Icon(b, Game1.mouseCursors, animal.fullness.Value >= 200 ? CheckOn : CheckOff, fed.Center.X - 9, row.Y + 9, 2);
            if (ToolReady(animal)) Item(b, Cached("(O)" + animal.currentProduce.Value), produce.Center.X - 16, row.Y + 2, 32);
            y += HereLayout.RowH;
        }
        var footer = here.Row(y);
        int floor = OnFloor(house);
        if (floor > 0) Text(b, $"{floor} on the floor to pick up", new Vector2(footer.X, y + 4), Faint);
        var farm = Game1.getFarm();
        string hayText = $"{farm.piecesOfHay.Value}/{farm.GetHayCapacity()}";
        float hayX = footer.Right - Game1.smallFont.MeasureString(hayText).X;
        Item(b, Cached("(O)178"), (int)hayX - 32, y + 2, 28);
        Text(b, hayText, new Vector2(hayX, y + 4), farm.piecesOfHay.Value > 0 ? Ink : Color.DarkRed);
        return y + HereLayout.RowH + HereLayout.SectionGap;
    }

    // The empty fifth tree column keeps both tables on one grid, so Total sits under Total.
    static readonly string[] CropCols = { "Total", "Ready", "Dry", "Next", "Dead" }, TreeCols = { "Total", "Fruit", "Young", "Days", "" };

    /// <summary>Monster Slayer goals that one of the monsters in this location counts toward.</summary>
    static List<KeyValuePair<string, MonsterSlayerQuestData>> SlayerGoalsHere()
    {
        var present = Game1.currentLocation.characters.OfType<Monster>().Select(m => m.Name).ToHashSet();
        return DataLoader.MonsterSlayerQuests(Game1.content).Where(g => g.Value.Targets?.Any(present.Contains) == true).ToList();
    }

    static int Killed(MonsterSlayerQuestData goal) => goal.Targets.Sum(t => Game1.stats.getMonstersKilled(t));

    static readonly string[] SlayerCols = { "Kills", "Reward" };

    int DrawSlayer(SpriteBatch b, int y)
    {
        var goals = SlayerGoalsHere();
        if (goals.Count == 0) return y;
        y = ColumnHeader(b, y, "Monster Slayer", SlayerCols);
        foreach (var (id, goal) in goals)
        {
            int killed = Killed(goal);
            bool done = killed >= goal.Count;
            DrawTableRow(b, y, goal.RewardItemId == null ? null : Cached(ItemRegistry.QualifyItemId(goal.RewardItemId)), TokenParser.ParseText(goal.DisplayName), SlayerCols.Length,
                ($"{Math.Min(killed, goal.Count)}/{goal.Count}", done ? Color.DarkGreen : Ink));
            if (done)
            {
                var reward = HereLayout.Col(L.Here.Row(y), SlayerCols.Length, 1);
                Icon(b, Game1.mouseCursors, AdventureGuild.HasCollectedReward(Game1.player, id) ? CheckOn : Gift, reward.Center.X - 9, reward.Y + 9, 2);
            }
            y += HereLayout.RowH;
        }
        return y + HereLayout.SectionGap;
    }

    static string NonZero(int n) => n > 0 ? n.ToString() : null;

    /// <summary>One row of a crop or tree table: icon, a name that fits, then a value per column (null leaves it empty). The icon may be null.</summary>
    void DrawTableRow(SpriteBatch b, int y, Item icon, string name, int cols, params (string text, Color color)[] values)
    {
        var row = L.Here.Row(y);
        if (icon != null) Item(b, icon, row.X, row.Y + 2, 32);
        Text(b, Fit(name, HereLayout.NameW(row, cols)), new Vector2(row.X + HereLayout.IconW, row.Y + 4));
        for (int i = 0; i < values.Length; i++)
            if (values[i].text != null) TextIn(b, values[i].text, HereLayout.Col(row, cols, i), 4, values[i].color);
    }

    int DrawCrops(SpriteBatch b, int y)
    {
        var summary = Crops.At(Game1.currentLocation);
        if (summary.Crops.Count > 0)
        {
            y = ColumnHeader(b, y, "Crops", CropCols);
            foreach (var group in summary.Crops)
            {
                var crop = Cached("(O)" + group.HarvestId);
                DrawTableRow(b, y, crop, crop.DisplayName, CropCols.Length, (group.Count.ToString(), Ink), (NonZero(group.Ready), Color.DarkGreen),
                    (NonZero(group.Dry), Color.DarkRed), (group.Days >= 0 ? group.Days + "d" : null, Ink), (NonZero(group.Dead), Faint));
                y += HereLayout.RowH;
            }
            y += HereLayout.SectionGap;
        }
        if (summary.Trees.Count > 0)
        {
            y = ColumnHeader(b, y, "Fruit trees", TreeCols);
            foreach (var group in summary.Trees)
            {
                DrawTableRow(b, y, Cached("(O)" + group.SaplingId), TokenParser.ParseText(Game1.fruitTreeData[group.SaplingId].DisplayName),
                    TreeCols.Length, (group.Count.ToString(), Ink), (NonZero(group.Fruit), Color.DarkGreen), (NonZero(group.Young), Ink), (group.Young > 0 ? group.Days + "d" : null, Ink));
                y += HereLayout.RowH;
            }
            y += HereLayout.SectionGap;
        }
        return y;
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
        int x = here.View.X;
        Icon(b, Game1.mouseCursors, FishIcon, x, y + 4, 1);
        x += 20;
        Text(b, "Not caught", new Vector2(x, y), Faint);
        x += (int)Game1.smallFont.MeasureString("Not caught").X + 24;
        b.Draw(Game1.mouseCursors, new Rectangle(x, y + 4, 18, 18), new Rectangle(194, 388, 16, 16), Color.LimeGreen);
        Text(b, "Bundle", new Vector2(x + 24, y), Faint);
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

    // Shop doors are map tile actions "LockedDoorWarp x y Location open close [npc minFriendship]"; homes set a friendship.
    readonly record struct ShopDoor(string Location, string Name, int Open, int Close);
    static readonly Dictionary<GameLocation, List<ShopDoor>> shopDoors = new();

    static List<ShopDoor> ShopDoors(GameLocation where)
    {
        if (shopDoors.TryGetValue(where, out var doors)) return doors;
        var layer = where.map.GetLayer("Buildings");
        var found = new Dictionary<string, ShopDoor>();
        for (int x = 0; x < layer.LayerWidth; x++)
            for (int y = 0; y < layer.LayerHeight; y++)
            {
                var args = ArgUtility.SplitBySpace(where.doesTileHaveProperty(x, y, "Action", "Buildings"));
                if (args.Length < 6 || args[0] != "LockedDoorWarp" || (args.Length > 7 && int.Parse(args[7]) > 0)) continue;
                found.TryAdd(args[3], new ShopDoor(args[3], Game1.getLocationFromName(args[3])?.DisplayName ?? args[3], int.Parse(args[4]), int.Parse(args[5])));
            }
        return shopDoors[where] = found.Values.OrderBy(d => d.Name).ToList();
    }

    /// <summary>Whether the door lets you in right now, by the same rules as GameLocation.lockedDoorWarp.</summary>
    static (string text, Color color) DoorStatus(GameLocation where, ShopDoor door)
    {
        if (GameLocation.AreStoresClosedForFestival() && where.InValleyContext()) return ("Closed for the festival", Color.DarkRed);
        if (door.Location == "SeedShop" && Game1.shortDayNameFromDayOfSeason(Game1.dayOfMonth) == "Wed" && !Utility.HasAnyPlayerSeenEvent("191393") && !Game1.player.HasTownKey)
            return ("Closed Wednesdays", Color.DarkRed);
        if (Game1.player.HasTownKey) return ("Open (town key)", Color.DarkGreen);
        int open = door.Location == "FishShop" && Game1.player.mailReceived.Contains("willyHours") ? 800 : door.Open;
        if (Game1.timeOfDay < open) return ($"Opens {Game1.getTimeOfDayString(open)}", Faint);
        if (Game1.timeOfDay >= door.Close) return ("Closed for today", Faint);
        return ($"Open until {Game1.getTimeOfDayString(door.Close)}", Color.DarkGreen);
    }

    int DrawShops(SpriteBatch b, int y)
    {
        var where = Game1.currentLocation;
        var doors = ShopDoors(where);
        if (doors.Count == 0) return y;
        var here = L.Here;
        Text(b, "Shops", new Vector2(here.View.X, y), Faint);
        y += HereLayout.HeaderH;
        foreach (var door in doors)
        {
            var (status, color) = DoorStatus(where, door);
            int statusW = (int)Game1.smallFont.MeasureString(status).X;
            Text(b, Fit(door.Name, here.View.Width - statusW - 16), new Vector2(here.View.X, y + 4));
            Text(b, status, new Vector2(here.View.Right - statusW, y + 4), color);
            y += HereLayout.RowH;
        }
        return y + HereLayout.SectionGap;
    }
}
