using System.ComponentModel.DataAnnotations;

public class PoiTranslationRequest
{
    [Required]
    public string Description { get; set; } = string.Empty;
}
