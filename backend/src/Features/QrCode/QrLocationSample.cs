public class QrLocationSample
{
    public Guid Id { get; set; }
    public Guid LocationSessionId { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public double AccuracyMeters { get; set; }
    public DateTime ClientRecordedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public QrLocationSession? LocationSession { get; set; }
    public ICollection<PoiVisitEvent> PoiVisits { get; set; } = new List<PoiVisitEvent>();
}
