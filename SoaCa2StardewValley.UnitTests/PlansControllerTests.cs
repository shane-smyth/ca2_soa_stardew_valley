using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using SoaCa2StardewValley.Controllers;
using SoaCa2StardewValley.Data;
using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Models;
using SoaCa2StardewValley.Optimiser;

namespace SoaCa2StardewValley.UnitTests;

// Plans controller tests, including the rule that users can only see their own plans
public class PlansControllerTests
{
    private static PlansController CreateController(AppDbContext db, string userId) =>
        new PlansController(db, new IPlanOptimiser[] { new GreedyOptimiser(), new DynamicOptimiser() })
            .AsUser(userId);

    private static void AddUsers(AppDbContext db)
    {
        db.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1@test.com" });
        db.Users.Add(new ApplicationUser { Id = "user-2", UserName = "u2@test.com" });
        db.SaveChanges();
    }

    private static CreatePlanDto SpringPlan(string name = "Spring plan") => new()
    {
        Name = name,
        TileCount = 10,
        StartingGold = 1000,
        SeasonId = 1,
        StartDay = 1,
        Strategy = PlanStrategy.Greedy,
        ReinvestEarnings = false
    };

    // Creates a plan through the controller and returns its id
    private static async Task<int> CreatePlanAsync(AppDbContext db, string userId, string name = "Spring plan")
    {
        var result = await CreateController(db, userId).Create(SpringPlan(name));
        var created = AssertEx.IsType<CreatedAtActionResult>(result.Result);
        return AssertEx.IsType<PlanDto>(created.Value).Id;
    }

    [Test]
    public async Task Create_SavesPlanWithEntriesForTheCurrentUser()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        AddUsers(db);

        var result = await CreateController(db, "user-1").Create(SpringPlan());

        var created = AssertEx.IsType<CreatedAtActionResult>(result.Result);
        var plan = AssertEx.IsType<PlanDto>(created.Value);
        Assert.That(plan.Entries, Is.Not.Empty);
        Assert.That(plan.ProjectedProfit, Is.EqualTo(plan.Entries.Sum(e => e.ExpectedProfit)));

        using var check = testDb.CreateContext();
        Assert.That(AssertEx.Single(check.Plans).OwnerId, Is.EqualTo("user-1"));
    }

    [Test]
    public async Task GetById_PlanOwnedBySomeoneElse_ReturnsNotFound()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        AddUsers(db);
        var planId = await CreatePlanAsync(db, "user-1");

        var result = await CreateController(db, "user-2").GetById(planId);

        Assert.That(result.Result, Is.TypeOf<NotFoundResult>());
    }

    [Test]
    public async Task GetAll_ReturnsOnlyTheCurrentUsersPlans()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        AddUsers(db);
        await CreatePlanAsync(db, "user-1", "Mine");
        await CreatePlanAsync(db, "user-2", "Theirs");

        var result = await CreateController(db, "user-1").GetAll();

        var plans = AssertEx.IsType<List<PlanSummaryDto>>(AssertEx.IsType<OkObjectResult>(result.Result).Value);
        Assert.That(AssertEx.Single(plans).Name, Is.EqualTo("Mine"));
    }

    [Test]
    public async Task Calculate_UnknownSeason_ReturnsBadRequest()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        var request = SpringPlan();
        request.SeasonId = 99;

        var result = await CreateController(db, "user-1").Calculate(request);

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Calculate_Winter_ReturnsEmptyPlan()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        var request = SpringPlan();
        request.SeasonId = 4; // no crops are seeded for winter

        var result = await CreateController(db, "user-1").Calculate(request);

        var body = AssertEx.IsType<PlanResultDto>(AssertEx.IsType<OkObjectResult>(result.Result).Value);
        Assert.That(body.Plantings, Is.Empty);
        Assert.That(body.ProjectedProfit, Is.EqualTo(0));
    }

    [Test]
    public async Task Compare_DynamicProgrammingNeverEarnsLessThanGreedy()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();

        var result = await CreateController(db, "user-1").Compare(SpringPlan());

        var body = AssertEx.IsType<ComparePlansResultDto>(AssertEx.IsType<OkObjectResult>(result.Result).Value);
        Assert.That(body.ProfitDifference, Is.GreaterThanOrEqualTo(0));
        Assert.That(body.Greedy.Strategy, Is.EqualTo("Greedy"));
        Assert.That(body.DynamicProgramming.Strategy, Is.EqualTo("DynamicProgramming"));
    }

    [Test]
    public async Task Delete_RemovesThePlanAndItsEntries()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        AddUsers(db);
        var planId = await CreatePlanAsync(db, "user-1");

        var result = await CreateController(db, "user-1").Delete(planId);

        Assert.That(result, Is.TypeOf<NoContentResult>());
        using var check = testDb.CreateContext();
        Assert.That(check.Plans, Is.Empty);
        Assert.That(check.PlanEntries, Is.Empty);
    }

    [Test]
    public async Task Delete_PlanOwnedBySomeoneElse_ReturnsNotFoundAndKeepsThePlan()
    {
        using var testDb = new TestDb();
        using var db = testDb.CreateContext();
        AddUsers(db);
        var planId = await CreatePlanAsync(db, "user-1");

        var result = await CreateController(db, "user-2").Delete(planId);

        Assert.That(result, Is.TypeOf<NotFoundResult>());
        using var check = testDb.CreateContext();
        Assert.That(check.Plans.Count(), Is.EqualTo(1));
    }
}