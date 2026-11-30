namespace SoaCa2StardewValley.Optimiser;


// The data about the crops that the optimiser needs to know
public record CropOption(
    int Id,
    string Name,
    int SeedCost,
    int GrowthDays,
    int? RegrowDays,
    int SellPrice,
    int YieldPerHarvest);
    
// What the user asked for
public record PlanningInput(
    int StartDay,
    int SeasonLength,
    int StartingGold,
    int TileCount,
    bool ReinvestEarnings,
    IReadOnlyList<CropOption> Crops);
    
// Planting decision e.g. 20 cauliflower on day 1
public record PlannedPlanting(
    int CropId,
    string CropName,
    int Quantity,
    int DayPlanted,
    int HarvestCount,
    int FirstHarvestDay,
    bool IsReinvestment,
    int ExpectedProfit);
    
public record PlanningResult(IReadOnlyList<PlannedPlanting> Plantings, int ProjectedProfit);

// A crop that is worth planting on a particular day, with its numbers worked out for that day
public record Candidate(CropOption Crop, int HarvestCount, int ProfitPerSeed, int OccupiedDays);

// For one day, plant this many of this crop
public record Allocation(Candidate Candidate, int Quantity);
