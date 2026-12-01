using System.ComponentModel.DataAnnotations;
using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Dtos;

/// <summary>Inputs for POST /api/plans/calculate and /compare. The same inputs are saved with a plan.</summary>
public class PlanRequestDto
{
    /// <summary>Number of plantable tiles. Capped at 100 to keep the optimiser fast.</summary>
    [Range(1, 100)]
    public int TileCount { get; set; }

    [Range(0, 100000)]
    public int StartingGold { get; set; }

    /// <summary>1 Spring, 2 Summer, 3 Fall, 4 Winter.</summary>
    [Range(1, int.MaxValue)]
    public int SeasonId { get; set; }

    [Range(1, 28)]
    public int StartDay { get; set; }

    /// <summary>"Greedy" or "DynamicProgramming".</summary>
    [EnumDataType(typeof(PlanStrategy))]
    public PlanStrategy Strategy { get; set; }

    /// <summary>When true, harvest income is replanted for the rest of the season.</summary>
    public bool ReinvestEarnings { get; set; }
}

/// <summary>Body of POST /api/plans and PUT /api/plans/{id}: a name plus the request inputs.</summary>
public class CreatePlanDto : PlanRequestDto
{
    [Required, StringLength(80, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>One planting decision, e.g. "20 Cauliflower on day 1".</summary>
public class PlannedPlantingDto
{
    public int CropId { get; set; }
    public string CropName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int DayPlanted { get; set; }
    public int FirstHarvestDay { get; set; }
    public int HarvestCount { get; set; }

    /// <summary>True when the planting was paid for by earlier harvests rather than the starting gold.</summary>
    public bool IsReinvestment { get; set; }

    public int ExpectedProfit { get; set; }
}

/// <summary>A planting that is saved as part of a plan.</summary>
public class PlanEntryDto : PlannedPlantingDto
{
    public int Id { get; set; }
}

/// <summary>Response of POST /api/plans/calculate (nothing is saved).</summary>
public class PlanResultDto
{
    public string Strategy { get; set; } = string.Empty;
    public int ProjectedProfit { get; set; }
    public List<PlannedPlantingDto> Plantings { get; set; } = new();
}

/// <summary>Response of POST /api/plans/compare: both strategies on the same inputs.</summary>
public class ComparePlansResultDto
{
    public PlanResultDto Greedy { get; set; } = new();
    public PlanResultDto DynamicProgramming { get; set; } = new();

    /// <summary>Dynamic programming profit minus greedy profit. Never negative for a single planting.</summary>
    public int ProfitDifference { get; set; }
}

/// <summary>A saved plan as shown in a list.</summary>
public class PlanSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SeasonName { get; set; } = string.Empty;
    public int StartDay { get; set; }
    public int StartingGold { get; set; }
    public int TileCount { get; set; }
    public string Strategy { get; set; } = string.Empty;
    public bool ReinvestEarnings { get; set; }
    public int ProjectedProfit { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A saved plan with all of its plantings.</summary>
public class PlanDto : PlanSummaryDto
{
    public List<PlanEntryDto> Entries { get; set; } = new();
}