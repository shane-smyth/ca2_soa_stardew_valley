using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Optimiser;

/// <summary>
/// Runs the day-by-day simulation shared by every strategy
/// Subclasses only decide HOW to spend today's gold and free tiles
///
/// Each day: collect harvest income, free tiles from finished single-harvest crops, then plant.
/// With ReinvestEarnings the loop continues to the end of the season, so earnings are replanted;
/// without it the plan plants once on the start day only.
/// </summary>
public abstract class PlanOptimiserBase : IPlanOptimiser
{
    public abstract PlanStrategy Strategy { get; }

    // Choose what to plant today given the free tiles and gold available
    protected abstract IReadOnlyList<Allocation> Allocate(
        IReadOnlyList<Candidate> candidates, int freeTiles, int gold);

    public PlanningResult Plan(PlanningInput input)
    {
        var plantings = new List<PlannedPlanting>();

        // Indexed by day of the season: gold arriving from harvests, and tiles becoming free.
        var income = new int[input.SeasonLength + 1];
        var tilesFreed = new int[input.SeasonLength + 1];

        var gold = input.StartingGold;
        var freeTiles = input.TileCount;
        var lastDay = input.ReinvestEarnings ? input.SeasonLength : input.StartDay;

        for (var day = input.StartDay; day <= lastDay; day++)
        {
            gold += income[day];
            freeTiles += tilesFreed[day];

            var candidates = BuildCandidates(input, day);
            if (candidates.Count == 0 || freeTiles == 0 || gold == 0) continue;

            foreach (var allocation in Allocate(candidates, freeTiles, gold))
            {
                var crop = allocation.Candidate.Crop;
                var quantity = allocation.Quantity;
                var harvestCount = allocation.Candidate.HarvestCount;
                var firstHarvestDay = day + crop.GrowthDays;

                gold -= quantity * crop.SeedCost;
                freeTiles -= quantity;

                // Schedule the money from every harvest of this planting.
                for (var harvest = 0; harvest < harvestCount; harvest++)
                {
                    var harvestDay = firstHarvestDay + harvest * (crop.RegrowDays ?? 0);
                    income[harvestDay] += quantity * crop.YieldPerHarvest * crop.SellPrice;
                }

                // Single-harvest crops free their tiles for replanting; regrowing crops keep them.
                if (crop.RegrowDays is null) tilesFreed[firstHarvestDay] += quantity;

                plantings.Add(new PlannedPlanting(
                    crop.Id,
                    crop.Name,
                    quantity,
                    day,
                    harvestCount,
                    firstHarvestDay,
                    IsReinvestment: day > input.StartDay,
                    ExpectedProfit: quantity * allocation.Candidate.ProfitPerSeed));
            }
        }

        return new PlanningResult(plantings, plantings.Sum(p => p.ExpectedProfit));
    }

    // Crops that can finish growing by the end of the season and make a profit if planted today
    private static List<Candidate> BuildCandidates(PlanningInput input, int day)
    {
        var candidates = new List<Candidate>();

        foreach (var crop in input.Crops)
        {
            var harvestCount = CropMath.HarvestCount(crop, day, input.SeasonLength);
            if (harvestCount < 1) continue;

            var profit = CropMath.ProfitPerSeed(crop, harvestCount);
            if (profit <= 0) continue;

            candidates.Add(new Candidate(
                crop, harvestCount, profit, CropMath.OccupiedDays(crop, day, input.SeasonLength)));
        }

        return candidates;
    }
}