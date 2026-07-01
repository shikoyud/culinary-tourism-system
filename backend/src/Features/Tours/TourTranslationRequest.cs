using System.ComponentModel.DataAnnotations;

public class TourTranslationRequest
{
    [MaxLength(300)]
    public string? Name { get; set; }

    public string? Description { get; set; }
}
