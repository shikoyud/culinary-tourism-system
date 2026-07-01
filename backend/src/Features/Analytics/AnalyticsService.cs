using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

public class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _db;

    public AnalyticsService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<AnalyticsCollectResponse> CollectAsync(AnalyticsEventBatchRequest request)
    {
        var acceptedEvents = request.Events
            .Where(e => !string.IsNullOrWhiteSpace(e.Type))
            .ToList();

        if (acceptedEvents.Count == 0)
        {
            return new AnalyticsCollectResponse
            {
                Accepted = 0,
                Persisted = false,
                Message = "No analytics events were accepted.",
            };
        }

        var now = DateTime.UtcNow;
        var rows = acceptedEvents.Select(item =>
        {
            var metadata = item.Metadata ?? new Dictionary<string, string?>();
            return new AnalyticsEvent
            {
                Id = Guid.NewGuid(),
                Type = item.Type.Trim(),
                AnonymousId = NormalizeOptional(request.AnonymousId),
                SessionId = NormalizeOptional(request.SessionId),
                PoiId = item.PoiId ?? TryReadGuid(metadata, "poiId"),
                ShopId = item.ShopId ?? TryReadGuid(metadata, "shopId"),
                TourId = item.TourId ?? TryReadGuid(metadata, "tourId"),
                MetadataJson = metadata.Count == 0 ? null : JsonSerializer.Serialize(metadata),
                OccurredAt = NormalizeEventTime(item.OccurredAt, now),
                CreatedAt = now,
            };
        }).ToList();

        _db.AnalyticsEvents.AddRange(rows);
        await _db.SaveChangesAsync();

        return new AnalyticsCollectResponse
        {
            Accepted = rows.Count,
            Persisted = true,
            Message = $"Persisted {rows.Count} analytics events.",
        };
    }

    public async Task<AnalyticsOverviewDto> GetOverviewAsync()
    {
        return new AnalyticsOverviewDto
        {
            TotalUsers = await _db.Users.CountAsync(),
            ActiveUsers = await _db.Users.CountAsync(u => u.IsActive),
            TotalShops = await _db.Shops.CountAsync(),
            TotalPois = await _db.Pois.CountAsync(),
            ActivePois = await _db.Pois.CountAsync(p => p.IsActive && !p.IsHidden && !p.IsLocked),
            TotalTours = await _db.Tours.CountAsync(),
            TotalFavorites = await _db.GuestFavorites.CountAsync(),
            TotalNarrations = await _db.Narrations.CountAsync(),
            ApprovedNarrations = await _db.Narrations.CountAsync(n => n.ApprovalStatus != null && n.ApprovalStatus.ToLower() == "approved"),
            TotalQrCodes = await _db.QrDeepLinks.CountAsync(),
            ActiveQrCodes = await _db.QrDeepLinks.CountAsync(q => q.IsActive),
            TotalQrScans = await GetTotalQrScansAsync(),
        };
    }

    public async Task<IReadOnlyList<AnalyticsTrafficPointDto>> GetTrafficAsync(AnalyticsQuery query)
    {
        var range = NormalizeRange(query);
        var points = EachDay(range.From, range.To)
            .ToDictionary(date => date, date => new AnalyticsTrafficPointDto { Date = date });

        foreach (var row in await CountByDateAsync(_db.Users.Select(u => u.CreatedAt), range))
            points[row.Date].UsersCreated = row.Count;
        foreach (var row in await CountByDateAsync(_db.Shops.Select(s => s.CreatedAt), range))
            points[row.Date].ShopsCreated = row.Count;
        foreach (var row in await CountByDateAsync(_db.Pois.Select(p => p.CreatedAt), range))
            points[row.Date].PoisCreated = row.Count;
        foreach (var row in await CountByDateAsync(_db.GuestFavorites.Select(f => f.CreatedAt), range))
            points[row.Date].FavoritesAdded = row.Count;
        foreach (var row in await CountByDateAsync(_db.QrDeepLinks.Select(q => q.CreatedAt), range))
            points[row.Date].QrCodesCreated = row.Count;

        return points.Values.OrderBy(p => p.Date).ToList();
    }

    public async Task<IReadOnlyList<PoiAnalyticsDto>> GetPoiAnalyticsAsync(AnalyticsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);
        var pois = await _db.Pois
            .Include(p => p.Shop)
            .AsNoTracking()
            .ToListAsync();
        var favoriteCounts = await _db.GuestFavorites
            .Where(f => f.ZoneId != null)
            .GroupBy(f => f.ZoneId!.Value)
            .Select(g => new { PoiId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PoiId, x => x.Count);
        var narrationCounts = await _db.Narrations
            .Where(n => n.ZoneId != null)
            .GroupBy(n => n.ZoneId!.Value)
            .Select(g => new
            {
                PoiId = g.Key,
                Total = g.Count(),
                Approved = g.Count(n => n.ApprovalStatus != null && n.ApprovalStatus.ToLower() == "approved"),
            })
            .ToDictionaryAsync(x => x.PoiId, x => x);
        var qrRows = await _db.QrDeepLinks
            .Where(q => q.TargetType == "poi" && q.TargetId != null)
            .GroupBy(q => q.TargetId!.Value)
            .Select(g => new { PoiId = g.Key, Count = g.Count(), Uses = g.Sum(q => q.CurrentUses) })
            .ToDictionaryAsync(x => x.PoiId, x => x);
        var qrEventRows = await _db.QrScanEvents
            .Where(e => e.TargetType == "poi" && e.TargetId != null)
            .GroupBy(e => e.TargetId!.Value)
            .Select(g => new { PoiId = g.Key, Uses = g.Count() })
            .ToDictionaryAsync(x => x.PoiId, x => x.Uses);

        return pois
            .Select(p =>
            {
                favoriteCounts.TryGetValue(p.Id, out var favorites);
                narrationCounts.TryGetValue(p.Id, out var narrations);
                qrRows.TryGetValue(p.Id, out var qr);
                qrEventRows.TryGetValue(p.Id, out var qrEventUses);
                var qrUses = qrEventUses > 0 ? qrEventUses : (qr?.Uses ?? 0);
                var approvedNarrations = narrations?.Approved ?? 0;

                return new PoiAnalyticsDto
                {
                    PoiId = p.Id,
                    Name = p.Name,
                    ShopId = p.ShopId,
                    ShopName = p.Shop?.Name,
                    FavoriteCount = favorites,
                    NarrationCount = narrations?.Total ?? 0,
                    ApprovedNarrationCount = approvedNarrations,
                    QrCodeCount = qr?.Count ?? 0,
                    QrScanCount = qrUses,
                    EngagementScore = favorites + approvedNarrations + qrUses,
                };
            })
            .OrderByDescending(p => p.EngagementScore)
            .ThenBy(p => p.Name)
            .Take(limit)
            .ToList();
    }

    public async Task<IReadOnlyList<PoiListenAnalyticsDto>> GetPoiListenAnalyticsAsync(AnalyticsQuery query)
    {
        var (from, to) = LocationRange(query);
        var limit = Math.Clamp(query.Limit, 1, 100);
        var listenTypes = new[] { "audio_play_attempt", "audio_play_start", "audio_play_started", "audio_play_completed" };
        var rows = await _db.AnalyticsEvents
            .Where(e => e.PoiId != null
                && listenTypes.Contains(e.Type)
                && e.OccurredAt >= from
                && e.OccurredAt <= to)
            .GroupBy(e => e.PoiId!.Value)
            .Select(group => new
            {
                PoiId = group.Key,
                PlayCount = group.Count(),
                UniqueListenerCount = group
                    .Select(item => item.SessionId ?? item.AnonymousId ?? item.Id.ToString())
                    .Distinct()
                    .Count(),
                LastPlayedAt = group.Max(item => item.OccurredAt),
            })
            .OrderByDescending(row => row.PlayCount)
            .ThenByDescending(row => row.LastPlayedAt)
            .Take(limit)
            .ToListAsync();

        var poiIds = rows.Select(row => row.PoiId).ToList();
        var pois = await _db.Pois
            .Include(p => p.Shop)
            .Where(p => poiIds.Contains(p.Id))
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Id);

        return rows
            .Select(row =>
            {
                pois.TryGetValue(row.PoiId, out var poi);
                return new PoiListenAnalyticsDto
                {
                    PoiId = row.PoiId,
                    PoiName = poi?.Name ?? row.PoiId.ToString(),
                    ShopId = poi?.ShopId,
                    ShopName = poi?.Shop?.Name,
                    PlayCount = row.PlayCount,
                    UniqueListenerCount = row.UniqueListenerCount,
                    LastPlayedAt = row.LastPlayedAt,
                };
            })
            .ToList();
    }

    public async Task<ShopAnalyticsDto> GetShopAnalyticsAsync(Guid shopId, AuthUserResponse user)
    {
        await EnsureCanViewShopAsync(shopId, user);

        var shop = await _db.Shops.AsNoTracking().SingleAsync(s => s.Id == shopId);
        var poiIds = await _db.Pois.Where(p => p.ShopId == shopId).Select(p => p.Id).ToListAsync();
        var qrShopRows = await _db.QrDeepLinks
            .Where(q => q.TargetType == "shop" && q.TargetId == shopId)
            .ToListAsync();
        var qrPoiRows = await _db.QrDeepLinks
            .Where(q => q.TargetType == "poi" && q.TargetId != null && poiIds.Contains(q.TargetId.Value))
            .ToListAsync();
        var qrShopEventCount = await _db.QrScanEvents
            .CountAsync(e => e.TargetType == "shop" && e.TargetId == shopId);
        var qrPoiEventCount = await _db.QrScanEvents
            .CountAsync(e => e.TargetType == "poi" && e.TargetId != null && poiIds.Contains(e.TargetId.Value));
        var eventScanCount = qrShopEventCount + qrPoiEventCount;
        var aggregateScanCount = qrShopRows.Sum(q => q.CurrentUses) + qrPoiRows.Sum(q => q.CurrentUses);

        return new ShopAnalyticsDto
        {
            ShopId = shop.Id,
            Name = shop.Name,
            PoiCount = poiIds.Count,
            ActivePoiCount = await _db.Pois.CountAsync(p => p.ShopId == shopId && p.IsActive && !p.IsHidden && !p.IsLocked),
            FavoriteCount = await _db.GuestFavorites.CountAsync(f => f.ZoneId != null && poiIds.Contains(f.ZoneId.Value)),
            NarrationCount = await _db.Narrations.CountAsync(n => n.ZoneId != null && poiIds.Contains(n.ZoneId.Value)),
            QrCodeCount = qrShopRows.Count + qrPoiRows.Count,
            QrScanCount = eventScanCount > 0 ? eventScanCount : aggregateScanCount,
        };
    }

    public async Task<IReadOnlyList<HeatmapPointDto>> GetHeatmapAsync(AnalyticsQuery query)
    {
        var poiAnalytics = await GetPoiAnalyticsAsync(new AnalyticsQuery { Limit = 1000 });
        var analyticsByPoi = poiAnalytics.ToDictionary(p => p.PoiId);
        var pois = await _db.Pois
            .Where(p => p.IsActive && !p.IsHidden && !p.IsLocked)
            .AsNoTracking()
            .ToListAsync();

        return pois
            .Select(p =>
            {
                analyticsByPoi.TryGetValue(p.Id, out var analytics);
                return new HeatmapPointDto
                {
                    PoiId = p.Id,
                    Name = p.Name,
                    Latitude = p.Latitude,
                    Longitude = p.Longitude,
                    Weight = Math.Max(1, analytics?.EngagementScore ?? 0),
                };
            })
            .OrderByDescending(p => p.Weight)
            .ToList();
    }

    public async Task<IReadOnlyList<QrAnalyticsDto>> GetQrAnalyticsAsync(AnalyticsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);
        var rows = await _db.QrDeepLinks
            .OrderByDescending(q => q.CurrentUses)
            .ThenByDescending(q => q.CreatedAt)
            .Take(limit)
            .Select(q => new QrAnalyticsDto
            {
                QrCodeId = q.Id,
                TargetType = q.TargetType,
                TargetId = q.TargetId,
                Label = q.Label,
                IsActive = q.IsActive,
                CurrentUses = q.CurrentUses,
                MaxUses = q.MaxUses,
                ExpiresAt = q.ExpiresAt,
                CreatedAt = q.CreatedAt,
            })
            .ToListAsync();

        return rows;
    }

    public async Task<IReadOnlyList<QrScanEventDto>> GetQrScanEventsAsync(AnalyticsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);
        return await _db.QrScanEvents
            .Include(e => e.QrCode)
            .OrderByDescending(e => e.CreatedAt)
            .Take(limit)
            .Select(e => new QrScanEventDto
            {
                Id = e.Id,
                QrCodeId = e.QrCodeId,
                Label = e.QrCode == null ? null : e.QrCode.Label,
                TargetType = e.TargetType,
                TargetId = e.TargetId,
                GuestId = e.GuestId,
                SessionId = e.SessionId,
                Language = e.Language,
                UserAgent = e.UserAgent,
                CreatedAt = e.CreatedAt,
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<QrDeviceSessionDto>> GetQrDeviceSessionsAsync(AnalyticsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);
        var scanRows = await _db.QrScanEvents
            .Include(e => e.QrCode)
            .OrderByDescending(e => e.CreatedAt)
            .Take(1000)
            .AsNoTracking()
            .ToListAsync();
        var scanIds = scanRows.Select(row => row.Id).ToList();
        var locationSessions = scanIds.Count == 0
            ? new Dictionary<Guid, QrLocationSession>()
            : await _db.QrLocationSessions
                .Where(session => scanIds.Contains(session.QrScanEventId))
                .AsNoTracking()
                .ToDictionaryAsync(session => session.QrScanEventId);
        var activeThreshold = DateTime.UtcNow.AddMinutes(-10);

        return scanRows
            .GroupBy(DeviceKey)
            .Select(group =>
            {
                var ordered = group.OrderByDescending(e => e.CreatedAt).ToList();
                var latest = ordered[0];
                locationSessions.TryGetValue(latest.Id, out var locationSession);
                return new QrDeviceSessionDto
                {
                    DeviceKey = group.Key,
                    GuestId = latest.GuestId,
                    SessionId = latest.SessionId,
                    Language = latest.Language,
                    UserAgent = latest.UserAgent,
                    DeviceSummary = SummarizeUserAgent(latest.UserAgent),
                    ScanCount = group.Count(),
                    UniqueTargetCount = group
                        .Where(e => e.TargetId != null)
                        .Select(e => $"{e.TargetType}:{e.TargetId}")
                        .Distinct()
                        .Count(),
                    FirstSeenAt = group.Min(e => e.CreatedAt),
                    LastSeenAt = latest.CreatedAt,
                    IsActiveNow = latest.CreatedAt >= activeThreshold,
                    LocationStatus = locationSession?.Status,
                    DwellMinutes = locationSession is null ? null : RoundMinutes(GetSessionEnd(locationSession, DateTime.UtcNow) - locationSession.StartedAt),
                    RecentTargets = ordered
                        .Select(e => e.QrCode?.Label ?? $"{e.TargetType}:{e.TargetId}")
                        .Where(label => !string.IsNullOrWhiteSpace(label))
                        .Select(label => label!)
                        .Distinct()
                        .Take(4)
                        .ToList(),
                };
            })
            .OrderByDescending(d => d.LastSeenAt)
            .Take(limit)
            .ToList();
    }

    public async Task<IReadOnlyList<QrLiveLocationDto>> GetQrLiveLocationsAsync(AnalyticsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 200);
        var now = DateTime.UtcNow;
        var activeThreshold = DateTime.UtcNow.AddMinutes(-6);
        var rows = await _db.QrLocationSessions
            .Include(s => s.QrScanEvent)
                .ThenInclude(e => e!.QrCode)
            .Include(s => s.Samples)
            .Where(s => s.Status == "granted"
                && s.ExpiresAt > now
                && s.LastReportedAt != null
                && s.LastReportedAt >= activeThreshold)
            .OrderByDescending(s => s.LastReportedAt ?? s.StartedAt)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync();

        return rows
            .Select(session =>
            {
                var latest = session.Samples.OrderByDescending(sample => sample.CreatedAt).FirstOrDefault();
                var scan = session.QrScanEvent;
                return new QrLiveLocationDto
                {
                    LocationSessionId = session.Id,
                    GuestId = session.GuestId,
                    SessionId = session.SessionId,
                    Status = session.Status,
                    Language = scan?.Language,
                    DeviceSummary = SummarizeUserAgent(scan?.UserAgent),
                    TargetType = scan?.TargetType,
                    TargetId = scan?.TargetId,
                    TargetLabel = scan?.QrCode?.Label,
                    Latitude = latest?.Latitude,
                    Longitude = latest?.Longitude,
                    AccuracyMeters = latest?.AccuracyMeters,
                    StartedAt = session.StartedAt,
                    ExpiresAt = session.ExpiresAt,
                    LastReportedAt = session.LastReportedAt,
                    IsActiveNow = true,
                    DwellMinutes = RoundMinutes(GetSessionEnd(session, now) - session.StartedAt),
                };
            })
            .Where(item => item.Latitude != null && item.Longitude != null)
            .ToList();
    }

    public async Task<QrLocationOverviewDto> GetQrLocationOverviewAsync(AnalyticsQuery query)
    {
        var (from, to) = LocationRange(query);
        var sessions = _db.QrLocationSessions.Where(s => s.StartedAt >= from && s.StartedAt <= to);
        var activeThreshold = DateTime.UtcNow.AddMinutes(-6);
        var sessionDurations = await sessions
            .Select(s => new
            {
                s.StartedAt,
                s.LastReportedAt,
                s.EndedAt,
                s.ExpiresAt,
            })
            .ToListAsync();
        var dwellMinutes = sessionDurations
            .Select(item => RoundMinutes(GetSessionEnd(item.StartedAt, item.LastReportedAt, item.EndedAt, item.ExpiresAt, DateTime.UtcNow) - item.StartedAt))
            .Where(value => value > 0)
            .ToList();

        return new QrLocationOverviewDto
        {
            TotalSessions = await sessions.CountAsync(),
            GrantedSessions = await sessions.CountAsync(s => s.Status == "granted"),
            DeniedSessions = await sessions.CountAsync(s => s.Status == "denied"),
            UnavailableSessions = await sessions.CountAsync(s => s.Status == "unavailable"),
            ActiveSessions = await sessions.CountAsync(s => s.Status == "granted" && s.ExpiresAt > DateTime.UtcNow && s.LastReportedAt >= activeThreshold),
            TotalSamples = await _db.QrLocationSamples.CountAsync(s => s.CreatedAt >= from && s.CreatedAt <= to),
            TotalPoiVisits = await _db.PoiVisitEvents.CountAsync(v => v.EnteredAt >= from && v.EnteredAt <= to),
            AverageDwellMinutes = dwellMinutes.Count == 0 ? 0 : Math.Round(dwellMinutes.Average(), 1),
            MaxDwellMinutes = dwellMinutes.Count == 0 ? 0 : dwellMinutes.Max(),
        };
    }

    public async Task<IReadOnlyList<PoiVisitAnalyticsDto>> GetPoiVisitAnalyticsAsync(AnalyticsQuery query)
    {
        var (from, to) = LocationRange(query);
        var limit = Math.Clamp(query.Limit, 1, 100);
        var visits = await _db.PoiVisitEvents
            .Include(v => v.LocationSession)
            .Include(v => v.Poi)
            .Where(v => v.EnteredAt >= from && v.EnteredAt <= to)
            .OrderBy(v => v.LocationSessionId)
            .ThenBy(v => v.EnteredAt)
            .AsNoTracking()
            .ToListAsync();

        var dwellByVisit = visits
            .GroupBy(v => v.LocationSessionId)
            .SelectMany(group =>
            {
                var ordered = group.OrderBy(v => v.EnteredAt).ToList();
                return ordered.Select((visit, index) =>
                {
                    var nextVisitAt = index + 1 < ordered.Count
                        ? ordered[index + 1].EnteredAt
                        : GetSessionEnd(visit.LocationSession!, DateTime.UtcNow);
                    var dwell = RoundMinutes(nextVisitAt - visit.EnteredAt);
                    return new
                    {
                        visit.PoiId,
                        visit.LocationSessionId,
                        DwellMinutes = Math.Max(0, dwell),
                        visit.EnteredAt,
                    };
                });
            })
            .ToList();

        return visits
            .GroupBy(v => new { v.PoiId, v.Poi!.Name, v.Poi.Latitude, v.Poi.Longitude })
            .Select(group =>
            {
                var dwellRows = dwellByVisit.Where(row => row.PoiId == group.Key.PoiId).ToList();
                var totalDwell = dwellRows.Sum(row => row.DwellMinutes);
                return new PoiVisitAnalyticsDto
                {
                    PoiId = group.Key.PoiId,
                    PoiName = group.Key.Name,
                    Latitude = group.Key.Latitude,
                    Longitude = group.Key.Longitude,
                    VisitCount = group.Count(),
                    UniqueSessionCount = group.Select(v => v.LocationSessionId).Distinct().Count(),
                    AverageDwellMinutes = dwellRows.Count == 0 ? 0 : Math.Round((double)totalDwell / dwellRows.Count, 1),
                    TotalDwellMinutes = totalDwell,
                    LastVisitedAt = group.Max(v => v.EnteredAt),
                };
            })
            .OrderByDescending(row => row.VisitCount)
            .ThenBy(row => row.PoiName)
            .Take(limit)
            .ToList();
    }

    public async Task<QrRouteAnalyticsResponse> GetQrRouteAnalyticsAsync(AnalyticsQuery query)
    {
        var (from, to) = LocationRange(query);
        var limit = Math.Clamp(query.Limit, 1, 100);
        var visits = await _db.PoiVisitEvents
            .Include(v => v.Poi)
            .Where(v => v.EnteredAt >= from && v.EnteredAt <= to)
            .OrderBy(v => v.EnteredAt)
            .AsNoTracking()
            .ToListAsync();
        var paths = visits
            .GroupBy(v => v.LocationSessionId)
            .Select(group => group.OrderBy(v => v.EnteredAt).ToList())
            .Where(path => path.Count > 0)
            .ToList();

        var routes = paths
            .Where(path => path.Count > 1)
            .GroupBy(path => string.Join(">", path.Select(v => v.PoiId)))
            .Select(group => new QrRouteUsageDto
            {
                PoiIds = group.First().Select(v => v.PoiId).ToList(),
                PoiNames = group.First().Select(v => v.Poi?.Name ?? v.PoiId.ToString()).ToList(),
                UsageCount = group.Count(),
            })
            .OrderByDescending(route => route.UsageCount)
            .Take(limit)
            .ToList();
        var transitions = paths
            .SelectMany(path => path.Zip(path.Skip(1), (fromVisit, toVisit) => new { From = fromVisit, To = toVisit }))
            .GroupBy(edge => new { FromId = edge.From.PoiId, ToId = edge.To.PoiId, FromName = edge.From.Poi!.Name, ToName = edge.To.Poi!.Name })
            .Select(group => new QrRouteTransitionDto
            {
                FromPoiId = group.Key.FromId,
                FromPoiName = group.Key.FromName,
                ToPoiId = group.Key.ToId,
                ToPoiName = group.Key.ToName,
                UsageCount = group.Count(),
            })
            .OrderByDescending(edge => edge.UsageCount)
            .Take(limit)
            .ToList();

        return new QrRouteAnalyticsResponse { Routes = routes, Transitions = transitions };
    }

    public async Task<string> ExportCsvAsync(string? type)
    {
        var normalized = string.IsNullOrWhiteSpace(type) ? "overview" : type.Trim().ToLowerInvariant();
        return normalized switch
        {
            "overview" => OverviewCsv(await GetOverviewAsync()),
            "pois" => PoisCsv(await GetPoiAnalyticsAsync(new AnalyticsQuery { Limit = 1000 })),
            "qr" => QrCsv(await GetQrAnalyticsAsync(new AnalyticsQuery { Limit = 1000 })),
            "traffic" => TrafficCsv(await GetTrafficAsync(new AnalyticsQuery())),
            _ => throw new AnalyticsException("Export type must be overview, pois, qr, or traffic."),
        };
    }

    private async Task EnsureCanViewShopAsync(Guid shopId, AuthUserResponse user)
    {
        var exists = await _db.Shops.AnyAsync(s => s.Id == shopId);
        if (!exists)
        {
            throw new AnalyticsException("Shop was not found.", StatusCodes.Status404NotFound);
        }

        if (user.Role == 0)
        {
            return;
        }

        var ownsShop = await _db.UserShops.AnyAsync(us => us.UserId == user.Id && us.ShopId == shopId);
        if (!ownsShop)
        {
            throw new AnalyticsException("You can only view analytics for your own shops.", StatusCodes.Status403Forbidden);
        }
    }

    private async Task<int> GetTotalQrScansAsync()
    {
        var eventCount = await _db.QrScanEvents.CountAsync();
        return eventCount > 0 ? eventCount : await _db.QrDeepLinks.SumAsync(q => q.CurrentUses);
    }

    private static Guid? TryReadGuid(IReadOnlyDictionary<string, string?> metadata, string key)
    {
        if (!metadata.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }

    private static string DeviceKey(QrScanEvent scan)
    {
        if (!string.IsNullOrWhiteSpace(scan.SessionId))
        {
            return $"session:{scan.SessionId}";
        }

        if (!string.IsNullOrWhiteSpace(scan.GuestId))
        {
            return $"guest:{scan.GuestId}";
        }

        if (!string.IsNullOrWhiteSpace(scan.IpHash))
        {
            return $"ip:{scan.IpHash}";
        }

        return $"ua:{scan.UserAgent ?? scan.Id.ToString()}";
    }

    private static string SummarizeUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "Unknown device";
        }

        var ua = userAgent.ToLowerInvariant();
        var device = ua.Contains("mobile") || ua.Contains("iphone") || ua.Contains("android") ? "Mobile" : "Desktop";
        var browser = ua.Contains("edg/") ? "Edge"
            : ua.Contains("chrome/") ? "Chrome"
            : ua.Contains("safari/") ? "Safari"
            : ua.Contains("firefox/") ? "Firefox"
            : "Browser";
        var os = ua.Contains("iphone") || ua.Contains("ipad") ? "iOS"
            : ua.Contains("android") ? "Android"
            : ua.Contains("windows") ? "Windows"
            : ua.Contains("mac os") ? "macOS"
            : "Unknown OS";

        return $"{device} · {browser} · {os}";
    }

    private static DateTime NormalizeEventTime(DateTime? occurredAt, DateTime fallback)
    {
        if (occurredAt is null)
        {
            return fallback;
        }

        var normalized = occurredAt.Value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(occurredAt.Value, DateTimeKind.Utc)
            : occurredAt.Value.ToUniversalTime();
        return normalized > fallback ? fallback : normalized;
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static DateTime GetSessionEnd(QrLocationSession session, DateTime now)
    {
        return GetSessionEnd(session.StartedAt, session.LastReportedAt, session.EndedAt, session.ExpiresAt, now);
    }

    private static DateTime GetSessionEnd(DateTime startedAt, DateTime? lastReportedAt, DateTime? endedAt, DateTime expiresAt, DateTime now)
    {
        var end = endedAt ?? lastReportedAt ?? (expiresAt < now ? expiresAt : now);
        return end < startedAt ? startedAt : end;
    }

    private static int RoundMinutes(TimeSpan value)
    {
        return value <= TimeSpan.Zero ? 0 : (int)Math.Round(value.TotalMinutes, MidpointRounding.AwayFromZero);
    }

    private static AnalyticsDateRange NormalizeRange(AnalyticsQuery query)
    {
        var to = (query.To ?? DateTime.UtcNow).Date;
        var from = (query.From ?? to.AddDays(-13)).Date;
        if (from > to)
        {
            throw new AnalyticsException("From must be before To.");
        }

        return new AnalyticsDateRange(from, to);
    }

    private static (DateTime From, DateTime To) LocationRange(AnalyticsQuery query)
    {
        var to = query.To?.ToUniversalTime() ?? DateTime.UtcNow;
        var from = query.From?.ToUniversalTime() ?? to.AddDays(-30);
        if (from > to) throw new AnalyticsException("From must be before To.");
        return (from, to);
    }

    private static IEnumerable<DateTime> EachDay(DateTime from, DateTime to)
    {
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    private static async Task<List<DateCount>> CountByDateAsync(IQueryable<DateTime> query, AnalyticsDateRange range)
    {
        var rows = await query
            .Where(date => date.Date >= range.From && date.Date <= range.To)
            .GroupBy(date => date.Date)
            .Select(group => new DateCount(group.Key, group.Count()))
            .ToListAsync();

        return rows;
    }

    private static string OverviewCsv(AnalyticsOverviewDto overview)
    {
        var builder = new StringBuilder();
        builder.AppendLine("metric,value");
        builder.AppendLine($"total_users,{overview.TotalUsers}");
        builder.AppendLine($"active_users,{overview.ActiveUsers}");
        builder.AppendLine($"total_shops,{overview.TotalShops}");
        builder.AppendLine($"total_pois,{overview.TotalPois}");
        builder.AppendLine($"active_pois,{overview.ActivePois}");
        builder.AppendLine($"total_tours,{overview.TotalTours}");
        builder.AppendLine($"total_favorites,{overview.TotalFavorites}");
        builder.AppendLine($"total_narrations,{overview.TotalNarrations}");
        builder.AppendLine($"approved_narrations,{overview.ApprovedNarrations}");
        builder.AppendLine($"total_qr_codes,{overview.TotalQrCodes}");
        builder.AppendLine($"active_qr_codes,{overview.ActiveQrCodes}");
        builder.AppendLine($"total_qr_scans,{overview.TotalQrScans}");
        return builder.ToString();
    }

    private static string PoisCsv(IEnumerable<PoiAnalyticsDto> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("poi_id,name,shop_id,shop_name,favorites,narrations,approved_narrations,qr_codes,qr_scans,engagement_score");
        foreach (var row in rows)
        {
            builder.AppendLine($"{row.PoiId},{Csv(row.Name)},{row.ShopId},{Csv(row.ShopName)},{row.FavoriteCount},{row.NarrationCount},{row.ApprovedNarrationCount},{row.QrCodeCount},{row.QrScanCount},{row.EngagementScore}");
        }
        return builder.ToString();
    }

    private static string QrCsv(IEnumerable<QrAnalyticsDto> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("qr_code_id,target_type,target_id,label,is_active,current_uses,max_uses,expires_at,created_at");
        foreach (var row in rows)
        {
            builder.AppendLine($"{row.QrCodeId},{row.TargetType},{row.TargetId},{Csv(row.Label)},{row.IsActive},{row.CurrentUses},{row.MaxUses},{row.ExpiresAt:o},{row.CreatedAt:o}");
        }
        return builder.ToString();
    }

    private static string TrafficCsv(IEnumerable<AnalyticsTrafficPointDto> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("date,users_created,shops_created,pois_created,favorites_added,qr_codes_created");
        foreach (var row in rows)
        {
            builder.AppendLine($"{row.Date:yyyy-MM-dd},{row.UsersCreated},{row.ShopsCreated},{row.PoisCreated},{row.FavoritesAdded},{row.QrCodesCreated}");
        }
        return builder.ToString();
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private sealed record AnalyticsDateRange(DateTime From, DateTime To);
    private sealed record DateCount(DateTime Date, int Count);
}
