public class PoiDto
{
    public Guid Id { get; set; }

    public Guid? ShopId { get; set; }

    public string? ShopName { get; set; }

    public string? ShopAddress { get; set; }

    public string? ShopPhoneNumber { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int? Radius { get; set; }

    public int? OrderIndex { get; set; }

    public int? ZoneType { get; set; }

    public bool IsActive { get; set; }

    public bool IsMain { get; set; }

    public bool IsLocked { get; set; }

    public bool IsHidden { get; set; }

    public string? LockReason { get; set; }

    public int? ActiveTime { get; set; }

    public string? Language { get; set; }

    public string? Description { get; set; }

    public double? DistanceMeters { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public List<PoiHourDto> Hours { get; set; } = new();

    public QrCodeDto? QrCode { get; set; }

    public List<NarrationDto> Narrations { get; set; } = new();
}

public class PoiHourDto
{
    public Guid Id { get; set; }

    public int DayOfWeek { get; set; }

    public TimeOnly OpenTime { get; set; }

    public TimeOnly CloseTime { get; set; }
}

public class NarrationDto
{
    public Guid Id { get; set; }

    public string? Language { get; set; }

    public string? Text { get; set; }

    public string? VoiceId { get; set; }

    public string? FileUrl { get; set; }

    public string? AudioStatus { get; set; }

    public string? ApprovalStatus { get; set; }

    public DateTime? GeneratedAt { get; set; }

    public string? GenerationError { get; set; }

    public bool IsManualOverride { get; set; }
}

public class PoiTranslationDto
{
    public Guid Id { get; set; }

    public Guid PoiId { get; set; }

    public string Language { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class PagedResponse<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalItems { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalItems / (double)PageSize);
}
