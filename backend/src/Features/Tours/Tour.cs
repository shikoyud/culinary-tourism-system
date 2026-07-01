public class Tour
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public int? Duration { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<TourZone> TourZones { get; set; } = new List<TourZone>();

    public ICollection<TourTranslation> Translations { get; set; } = new List<TourTranslation>();
}
