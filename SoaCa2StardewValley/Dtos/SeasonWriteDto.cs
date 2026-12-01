using System.ComponentModel.DataAnnotations;

namespace SoaCa2StardewValley.Dtos;

public class SeasonWriteDto
{
    [Required, StringLength(20, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 100)] public int LengthInDays { get; set; } = 28;
}