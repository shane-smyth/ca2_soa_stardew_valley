namespace SoaCa2StardewValley.Optimiser;

// Pure calculations about a crop, shared by the optimiser and the ranked-crops endpoint
public static class CropMath
{
    /// <summary>
    /// How many harvests a crop gives if planted.
    /// 0 means it cannot finish growing before the season ends.
    /// Regrowing crops give 1 + floor((daysLeftAfterFirstHarvest) / regrowDays) harvests.
    /// </summary>
    public static int HarvestCount(CropOption crop, int plantDay, int seasonLength)
    {
        var firstHarvestDay = plantDay + crop.GrowthDays;
        if (firstHarvestDay > seasonLength) return 0;

        if (crop.RegrowDays is not int regrowDays || regrowDays <= 0) return 1;

        return 1 + (seasonLength - firstHarvestDay) / regrowDays;
    }

    // Gold earned minus the seed cost for one seed planted, over all its harvests.
    public static int ProfitPerSeed(CropOption crop, int harvestCount) =>
        harvestCount * crop.YieldPerHarvest * crop.SellPrice - crop.SeedCost;

    /// <summary>
    /// How many days a tile is tied up. A single-harvest crop frees its tile when harvested;
    /// a regrowing crop keeps the tile until the season ends.
    /// </summary>
    public static int OccupiedDays(CropOption crop, int plantDay, int seasonLength) =>
        crop.RegrowDays.HasValue ? seasonLength - plantDay + 1 : crop.GrowthDays;
}
