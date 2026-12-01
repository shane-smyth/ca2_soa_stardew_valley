using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Optimiser;

/// <summary>
/// Builds a planting plan. There is one implementation per strategy, so controllers depend on
/// this interface and can pick Greedy or DynamicProgramming at runtime.
/// </summary>

public interface IPlanOptimiser
{
    PlanStrategy Strategy { get; }
    PlanningResult Plan(PlanningInput input);
}