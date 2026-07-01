public class QrScanEvent
{
    public Guid Id { get; set; }

    public Guid QrCodeId { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? GuestId { get; set; }

    public string? SessionId { get; set; }

    public string? UserAgent { get; set; }

    public string? Language { get; set; }

    public string? Referrer { get; set; }

    public string? IpHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public QrDeepLink? QrCode { get; set; }

    public QrLocationSession? LocationSession { get; set; }
}
