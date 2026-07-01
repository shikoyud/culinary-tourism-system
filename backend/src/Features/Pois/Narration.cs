public class Narration
{
    public Guid Id { get; set; }

    public Guid? ZoneId { get; set; }

    public string? Language { get; set; }

    public string? Text { get; set; }

    public string? VoiceId { get; set; }

    public string? FileUrl { get; set; }

    public string? TextHash { get; set; }

    public byte[]? AudioContent { get; set; }

    public string? ContentType { get; set; }

    public string? FileName { get; set; }

    public long? FileSizeBytes { get; set; }

    public DateTime? GeneratedAt { get; set; }

    public string? GenerationError { get; set; }

    public bool IsManualOverride { get; set; }

    public string? AudioStatus { get; set; }

    public string? ApprovalStatus { get; set; }

    public Guid? UpdatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Poi? Poi { get; set; }
}
