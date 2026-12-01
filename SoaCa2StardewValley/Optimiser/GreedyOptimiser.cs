using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Optimiser;

/// <summary>
/// Greedy strategy: rank crops by profit per tile per day, then buy as many of the best crop as
/// the gold and free tiles allow, then the next best, and so on.
/// </summary>
public class GreedyOptimiser : PlanOptimiserBase
{
    public override PlanStrategy Strategy => PlanStrategy.Greedy;
    
    protected override IReadOnlyList<Allocation> Allocate(
        IReadOnlyList<Candidate> candidates, int freeTiles, int gold)
    {
        var allocations = new List<Allocation>();

        var ranked = candidates
            .OrderByDescending(c => (double)c.ProfitPerSeed / c.OccupiedDays)
            .ThenByDescending(c => c.ProfitPerSeed);

        foreach (var candidate in ranked)
        {
            var quantity = Math.Min(freeTiles, gold / candidate.Crop.SeedCost);
            if (quantity <= 0) continue;
            
            allocations.Add(new Allocation(candidate, quantity));
            freeTiles -= quantity;
            gold -= quantity * candidate.Crop.SeedCost;
        }
        
        return allocations;
    }
}