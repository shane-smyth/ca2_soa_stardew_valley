using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Models;
using SoaCa2StardewValley.Optimiser;

namespace SoaCa2StardewValley.Mapping;

/// <summary>Conversions between entities, optimiser types and DTOs, kept in one place (DRY).</summary>
public static class PlanMapping
{
    /// <summary>Crop entity to the plain type the optimiser uses.</summary>
    public static CropOption ToOption(this Crop crop) => new(
        crop.Id, crop.Name, crop.SeedCost, crop.GrowthDays, crop.RegrowDays, crop.SellPrice, crop.YieldPerHarvest);

    public static PlannedPlantingDto ToDto(this PlannedPlanting planting) => new()
    {
        CropId = planting.CropId,
        CropName = planting.CropName,
        Quantity = planting.Quantity,
        DayPlanted = planting.DayPlanted,
        FirstHarvestDay = planting.FirstHarvestDay,
        HarvestCount = planting.HarvestCount,
        IsReinvestment = planting.IsReinvestment,
        ExpectedProfit = planting.ExpectedProfit
    };

    public static PlanResultDto ToResultDto(this PlanningResult result, PlanStrategy strategy) => new()
    {
        Strategy = strategy.ToString(),
        ProjectedProfit = result.ProjectedProfit,
        Plantings = result.Plantings.Select(p => p.ToDto()).ToList()
    };

    /// <summary>Needs entry.Crop loaded. Harvest day and count are worked out, not stored.</summary>
    public static PlanEntryDto ToDto(this PlanEntry entry, int seasonLength) => new()
    {
        Id = entry.Id,
        CropId = entry.CropId,
        CropName = entry.Crop.Name,
        Quantity = entry.Quantity,
        DayPlanted = entry.DayPlanted,
        FirstHarvestDay = entry.DayPlanted + entry.Crop.GrowthDays,
        HarvestCount = CropMath.HarvestCount(entry.Crop.ToOption(), entry.DayPlanted, seasonLength),
        IsReinvestment = entry.IsReinvestment,
        ExpectedProfit = entry.ExpectedProfit
    };

    /// <summary>Needs plan.StartSeason loaded.</summary>
    public static PlanSummaryDto ToSummaryDto(this Plan plan) => Fill(new PlanSummaryDto(), plan);

    /// <summary>Needs plan.StartSeason and plan.Entries (with their crops) loaded.</summary>
    public static PlanDto ToDto(this Plan plan)
    {
        var dto = Fill(new PlanDto(), plan);
        dto.Entries = plan.Entries
            .OrderBy(e => e.DayPlanted)
            .ThenBy(e => e.Crop.Name)
            .Select(e => e.ToDto(plan.StartSeason.LengthInDays))
            .ToList();
        return dto;
    }

    private static T Fill<T>(T dto, Plan plan) where T : PlanSummaryDto
    {
        dto.Id = plan.Id;
        dto.Name = plan.Name;
        dto.SeasonName = plan.StartSeason.Name;
        dto.StartDay = plan.StartDay;
        dto.StartingGold = plan.StartingGold;
        dto.TileCount = plan.TileCount;
        dto.Strategy = plan.Strategy.ToString();
        dto.ReinvestEarnings = plan.ReinvestEarnings;
        dto.ProjectedProfit = plan.ProjectedProfit;
        dto.CreatedAt = plan.CreatedAt;
        return dto;
    }
}