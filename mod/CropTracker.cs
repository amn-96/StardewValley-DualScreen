using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;

namespace DualScreen;

/// <summary>Crops of one kind in one location. <c>Days</c> is the soonest harvest among those still growing, or -1 if none are.</summary>
public sealed record CropGroup(string HarvestId, int Count, int Ready, int Dry, int Dead, int Days);

/// <summary>Fruit trees of one kind in one location. <c>Days</c> is the soonest a young tree matures.</summary>
public sealed record TreeGroup(string SaplingId, int Count, int Fruit, int Young, int Days);

public sealed record LocationCrops(List<CropGroup> Crops, List<TreeGroup> Trees, int Key);

/// <summary>Per-location crop and fruit tree summaries for the Here tab. Each is built on first use, then kept until something that can change it
/// happens (a new day, a swing, a bag change), so a redraw never walks the tiles.</summary>
public class CropTracker
{
    readonly Dictionary<GameLocation, LocationCrops> summaries = new();

    public void Invalidate() => summaries.Clear();

    public LocationCrops At(GameLocation loc) =>
        summaries.TryGetValue(loc, out var cached) ? cached : summaries[loc] = Summarize(loc);

    static LocationCrops Summarize(GameLocation loc)
    {
        var dirt = loc.terrainFeatures.Values.OfType<HoeDirt>().Concat(loc.objects.Values.OfType<IndoorPot>().Select(p => p.hoeDirt.Value))
            .Where(d => d.crop?.indexOfHarvest.Value != null);
        var crops = dirt.GroupBy(d => d.crop.indexOfHarvest.Value).Select(g => new CropGroup(g.Key, g.Count(), g.Count(IsReady), g.Count(d => IsDry(loc, d)),
            g.Count(d => d.crop.dead.Value), g.Where(d => !d.crop.dead.Value && !d.readyForHarvest()).Select(d => DaysLeft(d.crop)).DefaultIfEmpty(-1).Min())).ToList();
        var trees = loc.terrainFeatures.Values.OfType<FruitTree>().Where(t => !t.stump.Value).GroupBy(t => t.treeId.Value).Select(g => new TreeGroup(g.Key, g.Count(),
            g.Sum(t => t.fruit.Count), g.Count(IsYoung), g.Where(IsYoung).Select(t => t.daysUntilMature.Value).DefaultIfEmpty(0).Min())).ToList();
        var key = new HashCode();
        foreach (var group in crops) key.Add(group);
        foreach (var group in trees) key.Add(group);
        return new(crops, trees, key.ToHashCode());
    }

    static bool IsReady(HoeDirt d) => !d.crop.dead.Value && d.readyForHarvest();

    static bool IsDry(GameLocation loc, HoeDirt d) =>
        !d.crop.dead.Value && !d.readyForHarvest() && d.needsWatering() && !d.isWatered() && !(loc.IsOutdoors && loc.IsRainingHere());

    static bool IsYoung(FruitTree tree) => tree.growthStage.Value < FruitTree.treeStage;

    /// <summary>Nights until it's ready: the rest of this growth phase plus every later one (the last entry is a 99999 placeholder),
    /// or, for a crop that regrows after picking, the days its regrowth counter has left.</summary>
    static int DaysLeft(Crop crop) => crop.fullyGrown.Value ? crop.dayOfCurrentPhase.Value
        : crop.phaseDays[crop.currentPhase.Value] - crop.dayOfCurrentPhase.Value + crop.phaseDays.Skip(crop.currentPhase.Value + 1).SkipLast(1).Sum();
}
