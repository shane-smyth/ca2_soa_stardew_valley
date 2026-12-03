using NUnit.Framework;
using SoaCa2StardewValley.Optimiser;

namespace SoaCa2StardewValley.UnitTests;

public class PlanOptimiserTests
{
    // Id, Name, SeedCost, GrowthDays, RegrowDays, SellPrice, YieldPerHarvest
    private static readonly CropOption Parsnip = new(1, "Parsnip", 20, 4, null, 35, 1);
    private static readonly CropOption Strawberry = new(2, "Strawberry", 100, 8, 4, 120, 1);

    private static PlanningInput Input(int day, int gold, int tiles, bool reinvest, params CropOption[] crops) =>
        new(day, 28, gold, tiles, reinvest, crops);

    // Runs a test once for each strategy
    private static IEnumerable<IPlanOptimiser> BothOptimisers()
    {
        yield return new GreedyOptimiser();
        yield return new DynamicOptimiser();
    }

    // ---------- CropMath ----------

    [Test]
    public void HarvestCount_RegrowingCrop_CountsEveryRegrowthBeforeSeasonEnds()
    {
        // Planted day 1: first harvest day 9, then every 4 days: 9, 13, 17, 21, 25 = 5 harvests.
        Assert.That(CropMath.HarvestCount(Strawberry, 1, 28), Is.EqualTo(5));
    }

    [Test]
    public void HarvestCount_RegrowingCrop_FirstHarvestOnLastDayGivesExactlyOne()
    {
        Assert.That(CropMath.HarvestCount(Strawberry, 20, 28), Is.EqualTo(1));
    }

    [Test]
    public void HarvestCount_CropThatCannotFinish_IsZero()
    {
        Assert.That(CropMath.HarvestCount(Strawberry, 21, 28), Is.EqualTo(0));
    }

    // ---------- Both strategies ----------

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_EnoughGold_FillsEveryTile(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(1, 1000, 10, false, Parsnip));

        var planting = AssertEx.Single(result.Plantings);
        Assert.That(planting.Quantity, Is.EqualTo(10));
        Assert.That(result.ProjectedProfit, Is.EqualTo(150)); // 10 x (35 - 20)
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_GoldLimited_BuysOnlyWhatItCanAfford(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(1, 100, 10, false, Parsnip));

        Assert.That(AssertEx.Single(result.Plantings).Quantity, Is.EqualTo(5));
        Assert.That(result.ProjectedProfit, Is.EqualTo(75));
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_LastDayOfSeason_PlantsNothing(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(28, 1000, 10, false, Parsnip));

        Assert.That(result.Plantings, Is.Empty);
        Assert.That(result.ProjectedProfit, Is.EqualTo(0));
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_NotEnoughGoldForOneSeed_PlantsNothing(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(1, 10, 10, false, Parsnip));

        Assert.That(result.Plantings, Is.Empty);
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_NoCropsInSeason_PlantsNothing(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(1, 1000, 10, false /* no crops */));

        Assert.That(result.Plantings, Is.Empty);
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_WithReinvestment_EarnsMoreThanPlantingOnce(IPlanOptimiser optimiser)
    {
        var once = optimiser.Plan(Input(1, 200, 10, false, Parsnip));
        var reinvested = optimiser.Plan(Input(1, 200, 10, true, Parsnip));

        Assert.That(reinvested.ProjectedProfit, Is.GreaterThan(once.ProjectedProfit));
        Assert.That(reinvested.Plantings, Has.Some.Matches<PlannedPlanting>(p => p.IsReinvestment));
        Assert.That(once.Plantings, Has.None.Matches<PlannedPlanting>(p => p.IsReinvestment));
    }

    [TestCaseSource(nameof(BothOptimisers))]
    public void Plan_ProjectedProfit_EqualsSumOfEntryProfits(IPlanOptimiser optimiser)
    {
        var result = optimiser.Plan(Input(1, 500, 20, true, Parsnip, Strawberry));

        Assert.That(result.ProjectedProfit, Is.EqualTo(result.Plantings.Sum(p => p.ExpectedProfit)));
    }

    // ---------- Greedy versus dynamic programming ----------

    [Test]
    public void DynamicProgramming_BeatsGreedy_WhenGoldIsTheLimit()
    {
        // A is the "best" crop per day but expensive; B is cheaper and fills all 5 tiles.
        var a = new CropOption(1, "A", 90, 10, null, 190, 1); // profit 100
        var b = new CropOption(2, "B", 20, 10, null, 80, 1);  // profit 60
        var input = Input(1, 100, 5, false, a, b);

        var greedy = new GreedyOptimiser().Plan(input);
        var dynamic = new DynamicOptimiser().Plan(input);

        Assert.That(greedy.ProjectedProfit, Is.EqualTo(100));   // 1 x A, then no gold left for B
        Assert.That(dynamic.ProjectedProfit, Is.EqualTo(300));  // 5 x B
    }
}