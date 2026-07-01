public class QrLocationSession
{
    public Guid Id { get; set; }
    public Guid QrScanEventId { get; set; }
    public string TrackingTokenHash { get; set; } = string.Empty;
    public string? GuestId { get; set; }
    public string? SessionId { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastReportedAt { get; set; }
    public DateTime? EndedAt { get; set; }

    public QrScanEvent? QrScanEvent { get; set; }
    public ICollection<QrLocationSample> Samples { get; set; } = new List<QrLocationSample>();
    public ICollection<PoiVisitEvent> PoiVisits { get; set; } = new List<PoiVisitEvent>();
}
