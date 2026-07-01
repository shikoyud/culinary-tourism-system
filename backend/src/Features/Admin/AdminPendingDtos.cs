public class PendingVendorDto
{
    public Guid Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}

public class PendingPoiDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? ShopId { get; set; }

    public string? ShopName { get; set; }

    public bool IsActive { get; set; }

    public bool IsHidden { get; set; }

    public bool IsLocked { get; set; }

    public string? LockReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class PendingAudioDto
{
    public Guid Id { get; set; }

    public Guid? PoiId { get; set; }

    public string? PoiName { get; set; }

    public string? Language { get; set; }

    public string? Text { get; set; }

    public string? AudioStatus { get; set; }

    public string? ApprovalStatus { get; set; }

    public Guid? UpdatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public DateTime? GeneratedAt { get; set; }

    public string? GenerationError { get; set; }

    public bool IsManualOverride { get; set; }
}
