using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SoaCa2StardewValley.Data;
using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Mapping;
using SoaCa2StardewValley.Models;
using SoaCa2StardewValley.Optimiser;

namespace SoaCa2StardewValley.Controllers;

/// <summary>
/// The plantings inside one saved plan, as a nested resource: /api/plans/{planId}/entries.
/// Lets a user add, change or remove plantings by hand. Each change recalculates that entry's
/// expected profit and the plan's projected profit.
/// NOTE: manual entries are not checked against the plan's gold or tile limits.
/// </summary>
[ApiController]
[Authorize]
[Route("api/plans/{planId:int}/entries")]
public class PlanEntriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public PlanEntriesController(AppDbContext db) => _db = db;

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    /// <summary>GET /api/plans/1/entries : the plantings in a plan.</summary>
    [HttpGet]
    public async Task<ActionResult<List<PlanEntryDto>>> GetAll(int planId)
    {
        var plan = await LoadPlanAsync(planId);
        if (plan is null) return NotFound();

        var length = plan.StartSeason.LengthInDays;
        return Ok(plan.Entries
            .OrderBy(e => e.DayPlanted).ThenBy(e => e.Crop.Name)
            .Select(e => e.ToDto(length))
            .ToList());
    }

    /// <summary>GET /api/plans/1/entries/3 : one planting, or 404.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PlanEntryDto>> GetById(int planId, int id)
    {
        var plan = await LoadPlanAsync(planId);
        var entry = plan?.Entries.FirstOrDefault(e => e.Id == id);
        return entry is null ? NotFound() : Ok(entry.ToDto(plan!.StartSeason.LengthInDays));
    }

    /// <summary>POST /api/plans/1/entries : add a planting. Returns 201.</summary>
    [HttpPost]
    public async Task<ActionResult<PlanEntryDto>> Create(int planId, PlanEntryWriteDto dto)
    {
        var plan = await LoadPlanAsync(planId);
        if (plan is null) return NotFound();

        var (crop, error) = await ValidateAsync(plan, dto);
        if (crop is null) return BadRequest(new { message = error });

        var entry = new PlanEntry();
        Apply(entry, plan, crop, dto);
        plan.Entries.Add(entry);
        plan.ProjectedProfit = plan.Entries.Sum(e => e.ExpectedProfit);

        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { planId, id = entry.Id },
            entry.ToDto(plan.StartSeason.LengthInDays));
    }

    /// <summary>PUT /api/plans/1/entries/3 : replace a planting. Idempotent. Returns 204.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int planId, int id, PlanEntryWriteDto dto)
    {
        var plan = await LoadPlanAsync(planId);
        var entry = plan?.Entries.FirstOrDefault(e => e.Id == id);
        if (plan is null || entry is null) return NotFound();

        var (crop, error) = await ValidateAsync(plan, dto);
        if (crop is null) return BadRequest(new { message = error });

        Apply(entry, plan, crop, dto);
        plan.ProjectedProfit = plan.Entries.Sum(e => e.ExpectedProfit);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>DELETE /api/plans/1/entries/3 : remove a planting. Returns 204.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int planId, int id)
    {
        var plan = await LoadPlanAsync(planId);
        var entry = plan?.Entries.FirstOrDefault(e => e.Id == id);
        if (plan is null || entry is null) return NotFound();

        plan.Entries.Remove(entry); // removed from the database because the entry can't exist without a plan
        plan.ProjectedProfit = plan.Entries.Sum(e => e.ExpectedProfit);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Loads one of the current user's plans (tracked) with season, entries and crops.</summary>
    private Task<Plan?> LoadPlanAsync(int planId) =>
        _db.Plans
            .Include(p => p.StartSeason)
            .Include(p => p.Entries).ThenInclude(e => e.Crop)
            .FirstOrDefaultAsync(p => p.Id == planId && p.OwnerId == CurrentUserId);

    /// <summary>Checks the day, crop and season. Returns the crop, or an error message.</summary>
    private async Task<(Crop? Crop, string? Error)> ValidateAsync(Plan plan, PlanEntryWriteDto dto)
    {
        var seasonLength = plan.StartSeason.LengthInDays;
        if (dto.DayPlanted < plan.StartDay || dto.DayPlanted > seasonLength)
            return (null, $"DayPlanted must be between {plan.StartDay} and {seasonLength}.");

        var crop = await _db.Crops.Include(c => c.CropSeasons).FirstOrDefaultAsync(c => c.Id == dto.CropId);
        if (crop is null)
            return (null, "The crop does not exist.");

        if (!crop.CropSeasons.Any(cs => cs.SeasonId == plan.StartSeasonId))
            return (null, $"{crop.Name} does not grow in {plan.StartSeason.Name}.");

        if (CropMath.HarvestCount(crop.ToOption(), dto.DayPlanted, seasonLength) < 1)
            return (null, $"{crop.Name} cannot finish growing if planted on day {dto.DayPlanted}.");

        return (crop, null);
    }

    private static void Apply(PlanEntry entry, Plan plan, Crop crop, PlanEntryWriteDto dto)
    {
        var option = crop.ToOption();
        var harvests = CropMath.HarvestCount(option, dto.DayPlanted, plan.StartSeason.LengthInDays);

        entry.Crop = crop;
        entry.CropId = crop.Id;
        entry.Quantity = dto.Quantity;
        entry.DayPlanted = dto.DayPlanted;
        entry.IsReinvestment = dto.DayPlanted > plan.StartDay;
        entry.ExpectedProfit = dto.Quantity * CropMath.ProfitPerSeed(option, harvests);
    }
}