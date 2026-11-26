using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData.Locations;
using SObject = StardewValley.Object;

namespace DualScreen;

/// <summary>Fish that can bite here right now, from the same rules <c>GameLocation.GetFishFromLocationData</c> applies
/// (season, fish area at the player's tile, catch limit, Condition) plus the Data/Fish time window and weather. Bait, luck, water depth and
/// fishing level only change the odds or the pick, so they're ignored (see docs/GAME-DATA.md).</summary>
public static class FishHere
{
    public static List<SObject> Now(GameLocation where, string area)
    {
        var allFish = DataLoader.Fish(Game1.content);
        var locations = DataLoader.Locations(Game1.content);
        var spawns = locations["Default"].Fish.Concat(where.GetData()?.Fish ?? Enumerable.Empty<SpawnFishData>());
        var season = Game1.GetSeasonForLocation(where);
        var fish = new List<SObject>();
        foreach (var spawn in spawns)
        {
            string id = ItemRegistry.QualifyItemId(spawn.ItemId);
            if (id == null || !id.StartsWith("(O)") || !allFish.TryGetValue(id[3..], out var raw)) continue;
            var fields = raw.Split('/');
            if (fields[1] == "trap" || fish.Any(f => f.QualifiedItemId == id)) continue;
            if ((spawn.Season.HasValue && spawn.Season != season) || (spawn.FishAreaId != null && spawn.FishAreaId != area)) continue;
            if (spawn.CatchLimit > -1 && Game1.player.fishCaught.TryGetValue(id, out var caught) && caught[0] >= spawn.CatchLimit) continue;
            if (spawn.Condition != null && !GameStateQuery.CheckConditions(spawn.Condition, where)) continue;
            if (!spawn.IgnoreFishDataRequirements && !(InTimeWindow(fields[5]) && WeatherOk(fields[7], where))) continue;
            fish.Add((SObject)ItemRegistry.Create(id));
        }
        return fish;
    }

    static bool InTimeWindow(string spans)
    {
        var times = ArgUtility.SplitBySpace(spans);
        for (int i = 0; i + 1 < times.Length; i += 2)
            if (Game1.timeOfDay >= int.Parse(times[i]) && Game1.timeOfDay < int.Parse(times[i + 1])) return true;
        return false;
    }

    static bool WeatherOk(string weather, GameLocation where) =>
        weather == "rainy" ? where.IsRainingHere() : weather != "sunny" || !where.IsRainingHere();
}
