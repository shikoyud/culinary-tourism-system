public class QrCodeDto
{
    public Guid Id { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? TargetRoute { get; set; }

    public string? TargetUrl { get; set; }

    public string? ScanUrl { get; set; }

    public string? ScanPath { get; set; }

    public string? Label { get; set; }

    public bool IsActive { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public int? MaxUses { get; set; }

    public int CurrentUses { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class QrCodeCreatedDto : QrCodeDto
{
    public string Token { get; set; } = string.Empty;
}

public class QrScanResponse
{
    public Guid Id { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? TargetRoute { get; set; }

    public string? TargetUrl { get; set; }

    public bool Autoplay { get; set; }

    public Guid? ScanEventId { get; set; }

    public string? LocationTrackingToken { get; set; }

    public DateTime? LocationExpiresAt { get; set; }

    public string? Label { get; set; }

    public int CurrentUses { get; set; }
}
