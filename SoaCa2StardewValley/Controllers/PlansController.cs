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
/// Plans: run the optimiser (calculate, compare) and save, read, update and delete plans.
/// Every route needs a logged-in user, and users can only see and change their own plans.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")] // resolves to /api/plans
public class PlansController : ControllerBase
{
    private const string BadInputMessage = "The season does not exist or the start day is outside the season.";

    private readonly AppDbContext _db;
    private readonly IReadOnlyDictionary<PlanStrategy, IPlanOptimiser> _optimisers;

    // All registered IPlanOptimiser implementations are injected; we pick one by strategy.
    public PlansController(AppDbContext db, IEnumerable<IPlanOptimiser> optimisers)
    {
        _db = db;
        _optimisers = optimisers.ToDictionary(o => o.Strategy);
    }

    /// <summary>The id of the logged-in user, taken from the JWT.</summary>
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ---------------------------------------------------------------- optimiser routes

    /// <summary>POST /api/plans/calculate : run the optimiser and return the result. Nothing is saved.</summary>
    [HttpPost("calculate")]
    public async Task<ActionResult<PlanResultDto>> Calculate(PlanRequestDto request)
    {
        var input = await BuildInputAsync(request);
        if (input is null) return BadRequest(new { message = BadInputMessage });

        var result = _optimisers[request.Strategy].Plan(input);
        return Ok(result.ToResultDto(request.Strategy));
    }

    /// <summary>POST /api/plans/compare : run Greedy and DynamicProgramming on the same inputs.</summary>
    [HttpPost("compare")]
    public async Task<ActionResult<ComparePlansResultDto>> Compare(PlanRequestDto request)
    {
        var input = await BuildInputAsync(request);
        if (input is null) return BadRequest(new { message = BadInputMessage });

        var greedy = _optimisers[PlanStrategy.Greedy].Plan(input);
        var dynamic = _optimisers[PlanStrategy.DynamicProgramming].Plan(input);

        return Ok(new ComparePlansResultDto
        {
            Greedy = greedy.ToResultDto(PlanStrategy.Greedy),
            DynamicProgramming = dynamic.ToResultDto(PlanStrategy.DynamicProgramming),
            ProfitDifference = dynamic.ProjectedProfit - greedy.ProjectedProfit
        });
    }

    // ---------------------------------------------------------------- CRUD routes

    /// <summary>GET /api/plans : the current user's saved plans, newest first.</summary>
    [HttpGet]
    public async Task<ActionResult<List<PlanSummaryDto>>> GetAll()
    {
        var plans = await _db.Plans
            .AsNoTracking()
            .Include(p => p.StartSeason)
            .Where(p => p.OwnerId == CurrentUserId)
            .OrderByDescending(p => p.Id) // SQLite cannot ORDER BY a DateTimeOffset column
            .ToListAsync();

        return Ok(plans.Select(p => p.ToSummaryDto()).ToList());
    }

    /// <summary>GET /api/plans/5 : one plan with its entries. 404 if it is not the user's.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PlanDto>> GetById(int id)
    {
        var plan = await LoadOwnedPlanAsync(id);
        return plan is null ? NotFound() : Ok(plan.ToDto());
    }

    /// <summary>POST /api/plans : run the optimiser and save the plan with its entries. Returns 201.</summary>
    [HttpPost]
    public async Task<ActionResult<PlanDto>> Create(CreatePlanDto dto)
    {
        var input = await BuildInputAsync(dto);
        if (input is null) return BadRequest(new { message = BadInputMessage });

        var result = _optimisers[dto.Strategy].Plan(input);

        var plan = new Plan { Name = dto.Name.Trim(), OwnerId = CurrentUserId };
        Apply(plan, dto, result);

        _db.Plans.Add(plan);
        await _db.SaveChangesAsync();

        // Reload so the response includes season and crop names.
        var created = await LoadOwnedPlanAsync(plan.Id);
        return CreatedAtAction(nameof(GetById), new { id = plan.Id }, created!.ToDto());
    }

    /// <summary>PUT /api/plans/5 : replace the inputs and recalculate the entries. Idempotent. Returns 204.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, CreatePlanDto dto)
    {
        var plan = await LoadOwnedPlanAsync(id);
        if (plan is null) return NotFound();

        var input = await BuildInputAsync(dto);
        if (input is null) return BadRequest(new { message = BadInputMessage });

        var result = _optimisers[dto.Strategy].Plan(input);
        Apply(plan, dto, result);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>DELETE /api/plans/5 : delete the plan and its entries. Returns 204.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == CurrentUserId);
        if (plan is null) return NotFound();

        _db.Plans.Remove(plan); // entries are removed by the cascade delete
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Loads the season and its crops into the optimiser's input. Null if the request is invalid.</summary>
    private async Task<PlanningInput?> BuildInputAsync(PlanRequestDto request)
    {
        var season = await _db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SeasonId);
        if (season is null || request.StartDay > season.LengthInDays) return null;

        var crops = await _db.Crops
            .AsNoTracking()
            .Where(c => c.CropSeasons.Any(cs => cs.SeasonId == season.Id))
            .ToListAsync();

        return new PlanningInput(
            request.StartDay,
            season.LengthInDays,
            request.StartingGold,
            request.TileCount,
            request.ReinvestEarnings,
            crops.Select(c => c.ToOption()).ToList());
    }

    /// <summary>Loads one of the current user's plans (tracked) with season, entries and crops.</summary>
    private Task<Plan?> LoadOwnedPlanAsync(int id) =>
        _db.Plans
            .Include(p => p.StartSeason)
            .Include(p => p.Entries).ThenInclude(e => e.Crop)
            .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == CurrentUserId);

    /// <summary>Copies the request and the optimiser's result onto a plan, replacing any old entries.</summary>
    private static void Apply(Plan plan, CreatePlanDto dto, PlanningResult result)
    {
        plan.Name = dto.Name.Trim();
        plan.StartSeasonId = dto.SeasonId;
        plan.StartDay = dto.StartDay;
        plan.StartingGold = dto.StartingGold;
        plan.TileCount = dto.TileCount;
        plan.Strategy = dto.Strategy;
        plan.ReinvestEarnings = dto.ReinvestEarnings;
        plan.ProjectedProfit = result.ProjectedProfit;

        plan.Entries.Clear();
        foreach (var planting in result.Plantings)
        {
            plan.Entries.Add(new PlanEntry
            {
                CropId = planting.CropId,
                Quantity = planting.Quantity,
                DayPlanted = planting.DayPlanted,
                IsReinvestment = planting.IsReinvestment,
                ExpectedProfit = planting.ExpectedProfit
            });
        }
    }
}