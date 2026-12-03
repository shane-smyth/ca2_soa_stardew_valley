using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using SoaCa2StardewValley.Controllers;
using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.UnitTests;

/// <summary>Runs the real controller against an in-memory SQLite database containing the seed data.</summary>
public class CropsControllerTests
{
    private static CropWriteDto ValidCrop(string name = "Test Crop") => new()
    {
        Name = name,
        SeedCost = 10,
        GrowthDays = 5,
        SellPrice = 30,
        YieldPerHarvest = 1,
        SeasonIds = new List<int> { 1 }
    };

    [Test]
    public async Task GetById_SeededCrop_ReturnsIt()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).GetById(3);

        var crop = AssertEx.IsType<CropDto>(AssertEx.IsType<OkObjectResult>(result.Result).Value);
        Assert.That(crop.Name, Is.EqualTo("Cauliflower"));
        Assert.That(crop.Seasons, Does.Contain("Spring"));
    }

    [Test]
    public async Task GetById_UnknownId_ReturnsNotFound()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).GetById(999);

        Assert.That(result.Result, Is.TypeOf<NotFoundResult>());
    }

    [Test]
    public async Task GetAll_FilteredBySeason_ReturnsOnlyCropsFromThatSeason()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).GetAll(seasonId: 2);

        var crops = AssertEx.IsType<List<CropDto>>(AssertEx.IsType<OkObjectResult>(result.Result).Value);
        Assert.That(crops, Is.Not.Empty);
        Assert.That(crops, Is.All.Matches<CropDto>(c => c.Seasons.Contains("Summer")));
    }

    [Test]
    public async Task Create_ValidCrop_ReturnsCreatedAndIsSaved()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).Create(ValidCrop());

        var created = AssertEx.IsType<CreatedAtActionResult>(result.Result);
        var crop = AssertEx.IsType<CropDto>(created.Value);
        Assert.That(crop.Seasons, Is.EqualTo(new[] { "Spring" }));

        using var check = testDb.CreateContext();
        Assert.That(check.Crops.Count(), Is.EqualTo(27)); // 26 seeded + 1 new
    }

    [Test]
    public async Task Create_DuplicateName_ReturnsConflict()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).Create(ValidCrop("parsnip")); // seeded as "Parsnip"

        Assert.That(result.Result, Is.TypeOf<ConflictObjectResult>());
    }

    [Test]
    public async Task Create_UnknownSeason_ReturnsBadRequest()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        var dto = ValidCrop();
        dto.SeasonIds = new List<int> { 99 };

        var result = await new CropsController(db).Create(dto);

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Delete_CropUsedByAPlan_ReturnsConflict()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        db.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1@test.com" });
        var plan = new Plan
        {
            Name = "Plan", OwnerId = "user-1", StartSeasonId = 1, StartDay = 1,
            StartingGold = 100, TileCount = 5, Strategy = PlanStrategy.Greedy
        };
        plan.Entries.Add(new PlanEntry { CropId = 1, Quantity = 1, DayPlanted = 1, ExpectedProfit = 15 });
        db.Plans.Add(plan);
        await db.SaveChangesAsync();

        var result = await new CropsController(db).Delete(1);

        Assert.That(result, Is.TypeOf<ConflictObjectResult>());
    }

    [Test]
    public async Task Delete_UnusedCrop_ReturnsNoContentAndRemovesIt()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await new CropsController(db).Delete(1);

        Assert.That(result, Is.TypeOf<NoContentResult>());
        using var check = testDb.CreateContext();
        Assert.That(check.Crops.Any(c => c.Id == 1), Is.False);
    }
}