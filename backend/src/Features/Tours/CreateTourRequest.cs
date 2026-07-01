using System.ComponentModel.DataAnnotations;

public class CreateTourRequest
{
    [Required]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    [Range(0, int.MaxValue)]
    public int? Duration { get; set; }
}
