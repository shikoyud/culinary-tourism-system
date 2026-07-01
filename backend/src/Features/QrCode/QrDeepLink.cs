public class QrDeepLink
{
    public Guid Id { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public string? Token { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? Label { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? ExpiresAt { get; set; }

    public int? MaxUses { get; set; }

    public int CurrentUses { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<QrScanEvent> ScanEvents { get; set; } = new List<QrScanEvent>();
}
