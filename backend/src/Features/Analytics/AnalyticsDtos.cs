public class AnalyticsEventBatchRequest
{
    public string? AnonymousId { get; set; }

    public string? SessionId { get; set; }

    public List<AnalyticsEventRequest> Events { get; set; } = new();
}

public class AnalyticsEventRequest
{
    public string Type { get; set; } = string.Empty;

    public Guid? PoiId { get; set; }

    public Guid? ShopId { get; set; }

    public Guid? TourId { get; set; }

    public DateTime? OccurredAt { get; set; }

    public Dictionary<string, string?> Metadata { get; set; } = new();
}

public class AnalyticsCollectResponse
{
    public int Accepted { get; set; }

    public bool Persisted { get; set; }

    public string Message { get; set; } = string.Empty;
}

public class AnalyticsOverviewDto
{
    public int TotalUsers { get; set; }

    public int ActiveUsers { get; set; }

    public int TotalShops { get; set; }

    public int TotalPois { get; set; }

    public int ActivePois { get; set; }

    public int TotalTours { get; set; }

    public int TotalFavorites { get; set; }

    public int TotalNarrations { get; set; }

    public int ApprovedNarrations { get; set; }

    public int TotalQrCodes { get; set; }

    public int ActiveQrCodes { get; set; }

    public int TotalQrScans { get; set; }
}

public class AnalyticsTrafficPointDto
{
    public DateTime Date { get; set; }

    public int UsersCreated { get; set; }

    public int ShopsCreated { get; set; }

    public int PoisCreated { get; set; }

    public int FavoritesAdded { get; set; }

    public int QrCodesCreated { get; set; }
}

public class PoiAnalyticsDto
{
    public Guid PoiId { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? ShopId { get; set; }

    public string? ShopName { get; set; }

    public int FavoriteCount { get; set; }

    public int NarrationCount { get; set; }

    public int ApprovedNarrationCount { get; set; }

    public int QrCodeCount { get; set; }

    public int QrScanCount { get; set; }

    public int EngagementScore { get; set; }
}

public class PoiListenAnalyticsDto
{
    public Guid PoiId { get; set; }

    public string PoiName { get; set; } = string.Empty;

    public Guid? ShopId { get; set; }

    public string? ShopName { get; set; }

    public int PlayCount { get; set; }

    public int UniqueListenerCount { get; set; }

    public DateTime? LastPlayedAt { get; set; }
}

public class ShopAnalyticsDto
{
    public Guid ShopId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int PoiCount { get; set; }

    public int ActivePoiCount { get; set; }

    public int FavoriteCount { get; set; }

    public int NarrationCount { get; set; }

    public int QrCodeCount { get; set; }

    public int QrScanCount { get; set; }
}

public class HeatmapPointDto
{
    public Guid PoiId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int Weight { get; set; }
}

public class QrAnalyticsDto
{
    public Guid QrCodeId { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? Label { get; set; }

    public bool IsActive { get; set; }

    public int CurrentUses { get; set; }

    public int? MaxUses { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class QrScanEventDto
{
    public Guid Id { get; set; }

    public Guid QrCodeId { get; set; }

    public string? Label { get; set; }

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public string? GuestId { get; set; }

    public string? SessionId { get; set; }

    public string? Language { get; set; }

    public string? UserAgent { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class QrDeviceSessionDto
{
    public string DeviceKey { get; set; } = string.Empty;

    public string? GuestId { get; set; }

    public string? SessionId { get; set; }

    public string? Language { get; set; }

    public string? UserAgent { get; set; }

    public string DeviceSummary { get; set; } = "Unknown device";

    public int ScanCount { get; set; }

    public int UniqueTargetCount { get; set; }

    public DateTime FirstSeenAt { get; set; }

    public DateTime LastSeenAt { get; set; }

    public bool IsActiveNow { get; set; }

    public string? LocationStatus { get; set; }

    public int? DwellMinutes { get; set; }

    public List<string> RecentTargets { get; set; } = new();
}

public class QrLiveLocationDto
{
    public Guid LocationSessionId { get; set; }
    public string? GuestId { get; set; }
    public string? SessionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Language { get; set; }
    public string? DeviceSummary { get; set; }
    public string? TargetType { get; set; }
    public Guid? TargetId { get; set; }
    public string? TargetLabel { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastReportedAt { get; set; }
    public bool IsActiveNow { get; set; }
    public int DwellMinutes { get; set; }
}

public class QrLocationOverviewDto
{
    public int TotalSessions { get; set; }
    public int GrantedSessions { get; set; }
    public int DeniedSessions { get; set; }
    public int UnavailableSessions { get; set; }
    public int ActiveSessions { get; set; }
    public int TotalSamples { get; set; }
    public int TotalPoiVisits { get; set; }
    public double AverageDwellMinutes { get; set; }
    public double MaxDwellMinutes { get; set; }
}

public class PoiVisitAnalyticsDto
{
    public Guid PoiId { get; set; }
    public string PoiName { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public int VisitCount { get; set; }
    public int UniqueSessionCount { get; set; }
    public double AverageDwellMinutes { get; set; }
    public double TotalDwellMinutes { get; set; }
    public DateTime LastVisitedAt { get; set; }
}

public class QrRouteUsageDto
{
    public List<Guid> PoiIds { get; set; } = new();
    public List<string> PoiNames { get; set; } = new();
    public int UsageCount { get; set; }
}

public class QrRouteTransitionDto
{
    public Guid FromPoiId { get; set; }
    public string FromPoiName { get; set; } = string.Empty;
    public Guid ToPoiId { get; set; }
    public string ToPoiName { get; set; } = string.Empty;
    public int UsageCount { get; set; }
}

public class QrRouteAnalyticsResponse
{
    public List<QrRouteUsageDto> Routes { get; set; } = new();
    public List<QrRouteTransitionDto> Transitions { get; set; } = new();
}

public class AnalyticsQuery
{
    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    public int Limit { get; set; } = 20;
}
