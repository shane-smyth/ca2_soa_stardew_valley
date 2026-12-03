using NUnit.Framework;
using SoaCa2StardewValley.Dtos;
using SoaCa2StardewValley.Mapping;
using SoaCa2StardewValley.Models;

namespace SoaCa2StardewValley.UnitTests;

public class MappingTests
{
    [Test]
    public void Crop_ToDto_FlattensSeasonsIntoSortedNames()
    {
        var crop = new Crop { Id = 16, Name = "Corn", SeedCost = 150, GrowthDays = 14, SellPrice = 50 };
        crop.CropSeasons.Add(new CropSeason { Season = new Season { Id = 3, Name = "Fall" } });
        crop.CropSeasons.Add(new CropSeason { Season = new Season { Id = 2, Name = "Summer" } });

        var dto = crop.ToDto();

        Assert.That(dto.Name, Is.EqualTo("Corn"));
        Assert.That(dto.Seasons, Is.EqualTo(new[] { "Fall", "Summer" }));
    }

    [Test]
    public void CropWriteDto_ApplyTo_ReplacesSeasonsAndIgnoresDuplicates()
    {
        var crop = new Crop { Name = "Old", SeedCost = 1, GrowthDays = 1, SellPrice = 1 };
        crop.CropSeasons.Add(new CropSeason { SeasonId = 4 });

        var dto = new CropWriteDto
        {
            Name = "  New Name  ",
            SeedCost = 20,
            GrowthDays = 4,
            SellPrice = 35,
            YieldPerHarvest = 2,
            SeasonIds = new List<int> { 1, 1, 2 }
        };

        dto.ApplyTo(crop);

        Assert.That(crop.Name, Is.EqualTo("New Name")); // trimmed
        Assert.That(crop.SeedCost, Is.EqualTo(20));
        Assert.That(crop.CropSeasons.Select(cs => cs.SeasonId).OrderBy(id => id), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void PlanEntry_ToDto_WorksOutHarvestDayAndCount()
    {
        var strawberry = new Crop
        {
            Id = 7, Name = "Strawberry", SeedCost = 100, GrowthDays = 8, RegrowDays = 4, SellPrice = 120
        };
        var entry = new PlanEntry { Id = 1, Crop = strawberry, CropId = 7, Quantity = 10, DayPlanted = 1 };

        var dto = entry.ToDto(seasonLength: 28);

        Assert.That(dto.FirstHarvestDay, Is.EqualTo(9));   // planted day 1 + 8 days to grow
        Assert.That(dto.HarvestCount, Is.EqualTo(5));      // days 9, 13, 17, 21, 25
        Assert.That(dto.CropName, Is.EqualTo("Strawberry"));
    }
}