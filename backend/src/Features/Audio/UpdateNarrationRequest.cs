using System.ComponentModel.DataAnnotations;

public class UpdateNarrationRequest
{
    [MaxLength(20)]
    public string? Language { get; set; }

    public string? Text { get; set; }

    public string? VoiceId { get; set; }

    public string? FileUrl { get; set; }

    public string? AudioStatus { get; set; }
}
