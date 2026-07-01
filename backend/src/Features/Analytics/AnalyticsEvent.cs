public class AnalyticsEvent
{
    public Guid Id { get; set; }

    public string Type { get; set; } = string.Empty;

    public string? AnonymousId { get; set; }

    public string? SessionId { get; set; }

    public Guid? PoiId { get; set; }

    public Guid? ShopId { get; set; }

    public Guid? TourId { get; set; }

    public string? MetadataJson { get; set; }

    public DateTime OccurredAt { get; set; }

    public DateTime CreatedAt { get; set; }
}
