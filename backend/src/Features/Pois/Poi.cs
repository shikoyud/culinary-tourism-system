public class Poi
{
    public Guid Id { get; set; }

    public Guid? ShopId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public byte[]? ImageContent { get; set; }

    public string? ImageContentType { get; set; }

    public string? ImageFileName { get; set; }

    public long? ImageFileSizeBytes { get; set; }

    public DateTime? ImageUpdatedAt { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int? Radius { get; set; }

    public int? OrderIndex { get; set; }

    public int? ZoneType { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsMain { get; set; }

    public bool IsLocked { get; set; }

    public bool IsHidden { get; set; }

    public string? LockReason { get; set; }

    public int? ActiveTime { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public Shop? Shop { get; set; }

    public ICollection<ZoneTranslation> Translations { get; set; } = new List<ZoneTranslation>();

    public ICollection<Narration> Narrations { get; set; } = new List<Narration>();

    public ICollection<PoiHour> Hours { get; set; } = new List<PoiHour>();

    public ICollection<TourZone> TourZones { get; set; } = new List<TourZone>();

    public ICollection<GuestFavorite> GuestFavorites { get; set; } = new List<GuestFavorite>();

    public ICollection<Review> Reviews { get; set; } = new List<Review>();

    public ICollection<PoiVisitEvent> VisitEvents { get; set; } = new List<PoiVisitEvent>();
}
