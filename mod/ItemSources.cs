using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData;

namespace DualScreen;

/// <summary>Where and when an item can be had, read from the game's own data (see docs/GAME-DATA.md).
/// Covers fish, forage, crops, animal produce, machines and monster drops; anything else gets no lines.</summary>
public static class ItemSources
{
    static readonly Dictionary<string, List<string>> cache = new();

    public static List<string> For(Item item)
    {
        string id = item.QualifiedItemId;
        if (cache.TryGetValue(id, out var lines)) return lines;
        lines = new List<string>();
        Fish(id, lines);
        Forage(id, lines);
        Crop(id, lines);
        Animal(id, lines);
        Machine(id, lines);
        Monster(id, lines);
        return cache[id] = lines;
    }

    static bool Same(string dataId, string qualifiedId) =>
        dataId != null && ItemRegistry.QualifyItemId(dataId) == qualifiedId;

    static string Place(string locationName) =>
        Game1.getLocationFromName(locationName)?.DisplayName ?? locationName;

    static string Seasons(IEnumerable<Season> seasons) =>
        string.Join(", ", seasons.Distinct().OrderBy(s => s).Select(s => Utility.getSeasonNameFromNumber((int)s)));

    static void Fish(string id, List<string> lines)
    {
        if (!DataLoader.Fish(Game1.content).TryGetValue(id.Replace("(O)", ""), out var raw)) return;
        var f = raw.Split('/');
        var where = DataLoader.Locations(Game1.content)
            .Where(l => l.Value.Fish.Any(s => Same(s.ItemId, id)))
            .Select(l => Place(l.Key)).Distinct().ToList();
        if (f[1] == "trap")
        {
            lines.Add($"Crab pot ({(f[4] == "ocean" ? "ocean" : "fresh water")})");
            return;
        }
        var times = ArgUtility.SplitBySpace(f[5]);
        string span = string.Join(", ", Enumerable.Range(0, times.Length / 2)
            .Select(i => $"{Game1.getTimeOfDayString(int.Parse(times[2 * i]))}-{Game1.getTimeOfDayString(int.Parse(times[2 * i + 1]))}"));
        string weather = f[7] switch { "sunny" => "Sun", "rainy" => "Rain", _ => "Any weather" };
        string seasons = string.Join(", ", ArgUtility.SplitBySpace(f[6]).Select(s => Utility.getSeasonNameFromNumber(Utility.getSeasonNumber(s))));
        lines.Add($"Fish: {seasons} · {weather} · {span}");
        if (where.Count > 0) lines.Add("At: " + string.Join(", ", where));
    }

    static void Forage(string id, List<string> lines)
    {
        var bySeason = DataLoader.Locations(Game1.content)
            .SelectMany(l => l.Value.Forage.Where(s => Same(s.ItemId, id)).Select(s => (place: Place(l.Key), s.Season)))
            .ToList();
        if (bySeason.Count == 0) return;
        string seasons = bySeason.Any(s => s.Season == null) ? "Any season" : Seasons(bySeason.Select(s => s.Season.Value));
        lines.Add($"Forage: {seasons} · {string.Join(", ", bySeason.Select(s => s.place).Distinct())}");
    }

    static void Crop(string id, List<string> lines)
    {
        foreach (var (seed, crop) in DataLoader.Crops(Game1.content).Where(c => Same(c.Value.HarvestItemId, id)))
        {
            string regrow = crop.RegrowDays > 0 ? $", regrows {crop.RegrowDays}" : "";
            lines.Add($"Crop: {Seasons(crop.Seasons)} · {crop.DaysInPhase.Sum()} days{regrow}");
            lines.Add("From: " + ItemRegistry.GetDataOrErrorItem(seed).DisplayName);
        }
    }

    static void Animal(string id, List<string> lines)
    {
        foreach (var animal in DataLoader.FarmAnimals(Game1.content).Values)
        {
            if (animal.ProduceItemIds.Any(p => Same(p.ItemId, id))) lines.Add($"Animal: {TokenText(animal.DisplayName)}");
            else if (animal.DeluxeProduceItemIds.Any(p => Same(p.ItemId, id))) lines.Add($"Animal: {TokenText(animal.DisplayName)} (rare, high friendship)");
        }
    }

    static void Machine(string id, List<string> lines)
    {
        var machines = DataLoader.Machines(Game1.content)
            .Where(m => m.Value.OutputRules?.Any(r => r.OutputItem?.Any(o => Same(o.ItemId, id)) == true) == true)
            .Select(m => ItemRegistry.GetDataOrErrorItem(m.Key).DisplayName).Distinct().ToList();
        if (machines.Count > 0) lines.Add("Made in: " + string.Join(", ", machines));
    }

    static void Monster(string id, List<string> lines)
    {
        // Data/Monsters field 6 is "itemId chance itemId chance ...".
        var drops = DataLoader.Monsters(Game1.content)
            .Where(m => ArgUtility.SplitBySpace(m.Value.Split('/')[6]).Where((_, i) => i % 2 == 0).Any(d => Same(d, id)))
            .Select(m => m.Value.Split('/')[14]).ToList();
        if (drops.Count > 0) lines.Add("Dropped by: " + string.Join(", ", drops));
    }

    static string TokenText(string text) => StardewValley.TokenizableStrings.TokenParser.ParseText(text);
}
