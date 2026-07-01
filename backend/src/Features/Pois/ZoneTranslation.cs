public class ZoneTranslation
{
    public Guid Id { get; set; }

    public Guid? ZoneId { get; set; }

    public string? Language { get; set; }

    public string? Description { get; set; }

    public string? SourceTextHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public Poi? Poi { get; set; }
}
