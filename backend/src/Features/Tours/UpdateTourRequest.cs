using System.ComponentModel.DataAnnotations;

public class UpdateTourRequest
{
    [MaxLength(300)]
    public string? Name { get; set; }

    public string? ImageUrl { get; set; }

    [Range(0, int.MaxValue)]
    public int? Duration { get; set; }
}
