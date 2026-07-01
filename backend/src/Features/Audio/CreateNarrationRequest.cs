using System.ComponentModel.DataAnnotations;

public class CreateNarrationRequest
{
    [Required]
    [MaxLength(20)]
    public string Language { get; set; } = "vi";

    [Required]
    public string Text { get; set; } = string.Empty;

    public string? VoiceId { get; set; }

    public string? FileUrl { get; set; }
}
