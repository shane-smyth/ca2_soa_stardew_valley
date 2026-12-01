using System.ComponentModel.DataAnnotations;

namespace SoaCa2StardewValley.Dtos;

public class PlanEntryWriteDto
{
    [Range(1, int.MaxValue)]
    public int CropId { get; set; }
    
    [Range(1, 10000)]
    public int Quantity { get; set; }
    
    // Must be on or after palns start date and within the season
    [Range(1, 28)]
    public int DayPlanted { get; set; }
}