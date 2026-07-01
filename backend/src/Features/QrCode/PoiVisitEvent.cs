public class PoiVisitEvent
{
    public Guid Id { get; set; }
    public Guid LocationSessionId { get; set; }
    public Guid PoiId { get; set; }
    public Guid LocationSampleId { get; set; }
    public DateTime EnteredAt { get; set; } = DateTime.UtcNow;

    public QrLocationSession? LocationSession { get; set; }
    public Poi? Poi { get; set; }
    public QrLocationSample? LocationSample { get; set; }
}
