using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SoaCa2StardewValley.Data;
using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeasonsController : ControllerBase
{
    private readonly AppDbContext _db;

    public SeasonsController(AppDbContext db) => _db = db;

    // GET /api/seasons : all four seasons.
    [HttpGet]
    public async Task<ActionResult<List<SeasonDto>>> GetAll() =>
        await _db.Seasons
            .AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => new SeasonDto { Id = s.Id, Name = s.Name, LengthInDays = s.LengthInDays })
            .ToListAsync();

    // GET /api/seasons/2 : one season, or 404.
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SeasonDto>> GetById(int id)
    {
        var season = await _db.Seasons
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SeasonDto { Id = s.Id, Name = s.Name, LengthInDays = s.LengthInDays })
            .FirstOrDefaultAsync();

        return season is null ? NotFound() : Ok(season);
    }
    
    // POST /api/seasons : Admin only. Returns 201, or 409 if the name is taken
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<SeasonDto>> Create(SeasonWriteDto dto)
    {
        if (await NameExistsAsync(dto.Name))
            return Conflict(new { message = $"A season named '{dto.Name}' already exists." });

        var season = new Season { Name = dto.Name.Trim(), LengthInDays = dto.LengthInDays };
        _db.Seasons.Add(season);
        await _db.SaveChangesAsync();

        var result = new SeasonDto { Id = season.Id, Name = season.Name, LengthInDays = season.LengthInDays };
        return CreatedAtAction(nameof(GetById), new { id = season.Id }, result);
    }

    // PUT /api/seasons/5 : Admin only. Replaces the season. Idempotent. Returns 204
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SeasonWriteDto dto)
    {
        var season = await _db.Seasons.FindAsync(id);
        if (season is null) return NotFound();

        if (await NameExistsAsync(dto.Name, excludeId: id))
            return Conflict(new { message = $"A season named '{dto.Name}' already exists." });

        season.Name = dto.Name.Trim();
        season.LengthInDays = dto.LengthInDays;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/seasons/5 : Admin only. 409 if crops or saved plans still use the season.
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var season = await _db.Seasons.FindAsync(id);
        if (season is null) return NotFound();

        var inUse = await _db.CropSeasons.AnyAsync(cs => cs.SeasonId == id)
                    || await _db.Plans.AnyAsync(p => p.StartSeasonId == id);
        if (inUse)
            return Conflict(new { message = "This season is used by crops or saved plans and cannot be deleted." });

        _db.Seasons.Remove(season);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private Task<bool> NameExistsAsync(string name, int? excludeId = null)
    {
        var normalised = name.Trim().ToLower();
        return _db.Seasons.AnyAsync(s => s.Name.ToLower() == normalised && s.Id != excludeId);
    }
}