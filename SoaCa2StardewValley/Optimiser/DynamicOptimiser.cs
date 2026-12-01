using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Optimiser;

/// <summary>
/// Dynamic programming strategy: finds the planting mix with the highest total profit for today's
/// free tiles and gold.
/// 
/// best[t, g] = the highest profit using at most t tiles and at most g gold units.
/// Each extra tile either stays empty or is planted with one crop:
/// best[t, g] = max(best[t-1, g],  best[t-1, g - cost(i)] + profit(i))  over every crop i
/// choice[t, g] remembers which crop was used so the answer can be rebuilt by walking backwards.
///
/// Gold is measured in units of the greatest common divisor of the seed costs (usually 10),
/// and capped at what the tiles could possibly spend, which keeps the table small.
/// Inputs are validated (tiles at most 100) so the table stays a sensible size.
/// </summary>

public class DynamicOptimiser : PlanOptimiserBase
{
    public override PlanStrategy Strategy => PlanStrategy.DynamicProgramming;
    
    protected override IReadOnlyList<Allocation> Allocate(
        IReadOnlyList<Candidate> candidates, int freeTiles, int gold)
    {
        var unit = candidates.Select(c => c.Crop.SeedCost).Aggregate(Gcd);
        var maxSeedCost = candidates.Max(c => c.Crop.SeedCost);
        var budget = Math.Min(gold, freeTiles * maxSeedCost) / unit;

        var costUnits = candidates.Select(c => c.Crop.SeedCost / unit).ToArray();

        var best = new int[freeTiles + 1, budget + 1];
        var choice = new short[freeTiles + 1, budget + 1];

        for (var tile = 1; tile <= freeTiles; tile++)
        {
            for (var goldUnits = 0; goldUnits <= budget; goldUnits++)
            {
                best[tile, goldUnits] = best[tile - 1, goldUnits];
                choice[tile, goldUnits] = -1;

                for (var i = 0; i < candidates.Count; i++)
                {
                    if (costUnits[i] > goldUnits) continue;

                    var profit = best[tile - 1, goldUnits - costUnits[i]] + candidates[i].ProfitPerSeed;
                    if (profit > best[tile, goldUnits])
                    {
                        best[tile, goldUnits] = profit;
                        choice[tile, goldUnits] = (short)i;
                    }
                }
            }
        }
        
        // Walk backwards through the table to find how many of each crop were chosen.
        var counts = new int[candidates.Count];
        var k = freeTiles;
        var c = budget;
        while (k > 0)
        {
            var chosen = choice[k, c];
            if (chosen >= 0)
            {
                counts[chosen]++;
                c -= costUnits[chosen];
            }
            k--;
        }

        var allocations = new List<Allocation>();
        for (var i = 0; i < candidates.Count; i++)
        {
            if (counts[i] > 0) allocations.Add(new Allocation(candidates[i], counts[i]));
        }

        return allocations;
    }
    
    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}