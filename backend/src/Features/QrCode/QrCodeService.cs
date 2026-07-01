using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

public class QrCodeService : IQrCodeService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public QrCodeService(AppDbContext db, IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<QrCodeCreatedDto> CreateAsync(CreateQrCodeRequest request)
    {
        var targetType = NormalizeTargetType(request.TargetType);
        await EnsureTargetExistsAsync(targetType, request.TargetId);
        if (await _db.QrDeepLinks.AnyAsync(q => q.TargetType == targetType && q.TargetId == request.TargetId))
        {
            throw new QrCodeException("A QR code already exists for this target. Regenerate the existing code instead.", StatusCodes.Status409Conflict);
        }

        var token = await GenerateUniqueTokenAsync();
        var qr = new QrDeepLink
        {
            Id = Guid.NewGuid(),
            TokenHash = HashToken(token),
            Token = token,
            TargetType = targetType,
            TargetId = request.TargetId,
            Label = request.Label,
            IsActive = true,
            ExpiresAt = request.ExpiresAt,
            MaxUses = request.MaxUses,
            CurrentUses = 0,
            CreatedAt = DateTime.UtcNow,
        };

        _db.QrDeepLinks.Add(qr);
        await _db.SaveChangesAsync();

        var frontendBaseUrl = await GetFrontendBaseUrlAsync();
        return ToCreatedDto(qr, token, frontendBaseUrl);
    }

    public async Task<QrCodeDto> CreateForPoiAsync(Guid poiId, string label, bool isActive)
    {
        var existing = await _db.QrDeepLinks.SingleOrDefaultAsync(q => q.TargetType == "poi" && q.TargetId == poiId);
        if (existing is not null)
        {
            return ToDto(existing, await GetFrontendBaseUrlAsync());
        }

        if (!await _db.Pois.AnyAsync(p => p.Id == poiId))
        {
            throw new QrCodeException("POI was not found.", StatusCodes.Status404NotFound);
        }

        var token = await GenerateUniqueTokenAsync();
        var qr = new QrDeepLink
        {
            Id = Guid.NewGuid(),
            TokenHash = HashToken(token),
            Token = token,
            TargetType = "poi",
            TargetId = poiId,
            Label = label,
            IsActive = isActive,
            CurrentUses = 0,
            CreatedAt = DateTime.UtcNow,
        };
        _db.QrDeepLinks.Add(qr);
        await _db.SaveChangesAsync();
        return ToDto(qr, await GetFrontendBaseUrlAsync());
    }

    public async Task<QrCodeDto?> GetForTargetAsync(string targetType, Guid targetId)
    {
        var normalizedType = NormalizeTargetType(targetType);
        var qr = await _db.QrDeepLinks
            .AsNoTracking()
            .SingleOrDefaultAsync(q => q.TargetType == normalizedType && q.TargetId == targetId);
        return qr is null ? null : ToDto(qr, await GetFrontendBaseUrlAsync());
    }

    public async Task SetTargetActiveAsync(string targetType, Guid targetId, bool isActive)
    {
        var normalizedType = NormalizeTargetType(targetType);
        var qr = await _db.QrDeepLinks.SingleOrDefaultAsync(q => q.TargetType == normalizedType && q.TargetId == targetId);
        if (qr is null) return;

        qr.IsActive = isActive;
        qr.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task<PagedResponse<QrCodeDto>> GetAsync(QrCodeQuery query)
    {
        var qrs = _db.QrDeepLinks.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.TargetType))
        {
            var targetType = NormalizeTargetType(query.TargetType);
            qrs = qrs.Where(q => q.TargetType == targetType);
        }

        if (query.IsActive is not null)
        {
            qrs = qrs.Where(q => q.IsActive == query.IsActive.Value);
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await qrs.CountAsync();
        var items = await qrs
            .OrderByDescending(q => q.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var frontendBaseUrl = await GetFrontendBaseUrlAsync();
        return new PagedResponse<QrCodeDto>
        {
            Items = items.Select(qr => ToDto(qr, frontendBaseUrl)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    public async Task<QrCodeDto> GetByIdAsync(Guid id)
    {
        var qr = await GetQrOrThrowAsync(id);
        return ToDto(qr, await GetFrontendBaseUrlAsync());
    }

    public async Task<QrScanResponse> ScanAsync(ScanQrCodeRequest request)
    {
        var token = ExtractToken(request.Token);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new QrCodeException("QR token is required.");
        }

        var tokenHash = HashToken(token);
        var qr = await _db.QrDeepLinks.SingleOrDefaultAsync(q => q.TokenHash == tokenHash);
        if (qr is null)
        {
            throw new QrCodeException("QR code was not found.", StatusCodes.Status404NotFound);
        }

        ValidateUsable(qr);
        await EnsureTargetExistsAsync(qr.TargetType, qr.TargetId);

        qr.CurrentUses += 1;
        qr.UpdatedAt = DateTime.UtcNow;

        var scanEvent = BuildScanEvent(qr, request);
        var locationToken = GenerateToken();
        var locationExpiresAt = DateTime.UtcNow.AddMinutes(30);
        var locationSession = new QrLocationSession
        {
            Id = Guid.NewGuid(),
            QrScanEventId = scanEvent.Id,
            TrackingTokenHash = HashToken(locationToken),
            GuestId = scanEvent.GuestId,
            SessionId = scanEvent.SessionId,
            Status = "pending",
            StartedAt = DateTime.UtcNow,
            ExpiresAt = locationExpiresAt,
        };
        _db.QrScanEvents.Add(scanEvent);
        _db.QrLocationSessions.Add(locationSession);
        await _db.SaveChangesAsync();

        var targetRoute = BuildTargetRoute(qr.TargetType, qr.TargetId);
        var frontendBaseUrl = await GetFrontendBaseUrlAsync();

        return new QrScanResponse
        {
            Id = qr.Id,
            TargetType = qr.TargetType,
            TargetId = qr.TargetId,
            TargetRoute = targetRoute,
            TargetUrl = BuildAbsoluteUrl(frontendBaseUrl, targetRoute),
            Autoplay = qr.TargetType == "poi",
            ScanEventId = scanEvent.Id,
            LocationTrackingToken = locationToken,
            LocationExpiresAt = locationExpiresAt,
            Label = qr.Label,
            CurrentUses = qr.CurrentUses,
        };
    }

    public async Task<QrLocationSampleResponse> RecordLocationAsync(QrLocationSampleRequest request)
    {
        var session = await GetLocationSessionAsync(request.TrackingToken);
        var now = DateTime.UtcNow;
        if (session.ExpiresAt <= now)
        {
            session.Status = "expired";
            session.EndedAt ??= now;
            await _db.SaveChangesAsync();
            throw new QrCodeException("Location tracking session has expired.", StatusCodes.Status410Gone);
        }

        if (session.Status is "denied" or "unavailable" or "stopped" or "expired")
        {
            throw new QrCodeException("Location tracking session is not active.", StatusCodes.Status410Gone);
        }

        var recordedAt = request.ClientRecordedAt == default ? now : request.ClientRecordedAt.ToUniversalTime();
        if (Math.Abs((now - recordedAt).TotalMinutes) > 5)
        {
            throw new QrCodeException("Location timestamp must be within five minutes of server time.");
        }

        var nextAcceptedAt = session.LastReportedAt?.AddSeconds(30);
        if (nextAcceptedAt > now)
        {
            return new QrLocationSampleResponse
            {
                Accepted = false,
                NextAcceptedAt = nextAcceptedAt,
                Status = session.Status,
            };
        }

        var sample = new QrLocationSample
        {
            Id = Guid.NewGuid(),
            LocationSessionId = session.Id,
            Latitude = decimal.Round(request.Latitude, 6),
            Longitude = decimal.Round(request.Longitude, 6),
            AccuracyMeters = request.AccuracyMeters,
            ClientRecordedAt = recordedAt,
            CreatedAt = now,
        };
        _db.QrLocationSamples.Add(sample);
        session.Status = "granted";
        session.LastReportedAt = now;

        var newVisits = 0;
        if (request.AccuracyMeters <= 100)
        {
            var visitedPoiIds = await _db.PoiVisitEvents
                .Where(v => v.LocationSessionId == session.Id)
                .Select(v => v.PoiId)
                .ToListAsync();
            var candidates = await _db.Pois
                .Where(p => p.IsActive && !p.IsHidden && !p.IsLocked && !visitedPoiIds.Contains(p.Id))
                .AsNoTracking()
                .ToListAsync();

            foreach (var poi in candidates.Where(p => DistanceMeters(request.Latitude, request.Longitude, p.Latitude, p.Longitude) <= (p.Radius ?? 50)))
            {
                _db.PoiVisitEvents.Add(new PoiVisitEvent
                {
                    Id = Guid.NewGuid(),
                    LocationSessionId = session.Id,
                    PoiId = poi.Id,
                    LocationSampleId = sample.Id,
                    EnteredAt = now,
                });
                newVisits++;
            }
        }

        await _db.SaveChangesAsync();
        return new QrLocationSampleResponse
        {
            Accepted = true,
            NextAcceptedAt = now.AddSeconds(30),
            NewPoiVisits = newVisits,
            Status = session.Status,
        };
    }

    public async Task UpdateLocationStatusAsync(QrLocationStatusRequest request)
    {
        var allowed = new[] { "granted", "denied", "unavailable", "stopped", "expired" };
        var status = request.Status.Trim().ToLowerInvariant();
        if (!allowed.Contains(status))
        {
            throw new QrCodeException("Location status is invalid.");
        }

        var session = await GetLocationSessionAsync(request.TrackingToken);
        if (session.ExpiresAt <= DateTime.UtcNow)
        {
            status = "expired";
        }

        session.Status = status;
        if (status is "denied" or "unavailable" or "stopped" or "expired")
        {
            session.EndedAt ??= DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();
    }

    public async Task<QrCodeDto> SetActiveAsync(Guid id, bool isActive)
    {
        var qr = await GetQrOrThrowAsync(id);
        qr.IsActive = isActive;
        qr.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(qr, await GetFrontendBaseUrlAsync());
    }

    public async Task<QrCodeCreatedDto> RegenerateAsync(Guid id)
    {
        var qr = await GetQrOrThrowAsync(id);
        var token = await GenerateUniqueTokenAsync();

        qr.TokenHash = HashToken(token);
        qr.Token = token;
        qr.CurrentUses = 0;
        qr.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToCreatedDto(qr, token, await GetFrontendBaseUrlAsync());
    }

    public async Task DeleteAsync(Guid id)
    {
        var qr = await GetQrOrThrowAsync(id);
        _db.QrDeepLinks.Remove(qr);
        await _db.SaveChangesAsync();
    }

    private async Task<QrDeepLink> GetQrOrThrowAsync(Guid id)
    {
        var qr = await _db.QrDeepLinks.SingleOrDefaultAsync(q => q.Id == id);
        if (qr is null)
        {
            throw new QrCodeException("QR code was not found.", StatusCodes.Status404NotFound);
        }

        return qr;
    }

    private async Task<QrLocationSession> GetLocationSessionAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new QrCodeException("Location tracking token is required.");
        }

        var hash = HashToken(token);
        var session = await _db.QrLocationSessions.SingleOrDefaultAsync(s => s.TrackingTokenHash == hash);
        return session ?? throw new QrCodeException("Location tracking session was not found.", StatusCodes.Status404NotFound);
    }

    private async Task EnsureTargetExistsAsync(string? targetType, Guid? targetId)
    {
        if (targetId is null)
        {
            throw new QrCodeException("TargetId is required.");
        }

        var exists = targetType switch
        {
            "poi" => await _db.Pois.AnyAsync(p => p.Id == targetId && p.IsActive && !p.IsHidden && !p.IsLocked),
            "tour" => await _db.Tours.AnyAsync(t => t.Id == targetId),
            "shop" => await _db.Shops.AnyAsync(s => s.Id == targetId),
            _ => throw new QrCodeException("TargetType must be poi, tour, or shop."),
        };

        if (!exists)
        {
            throw new QrCodeException("QR target was not found or is not public.", StatusCodes.Status404NotFound);
        }
    }

    private static void ValidateUsable(QrDeepLink qr)
    {
        if (!qr.IsActive)
        {
            throw new QrCodeException("QR code is inactive.", StatusCodes.Status410Gone);
        }

        if (qr.ExpiresAt is not null && qr.ExpiresAt <= DateTime.UtcNow)
        {
            throw new QrCodeException("QR code has expired.", StatusCodes.Status410Gone);
        }

        if (qr.MaxUses is not null && qr.CurrentUses >= qr.MaxUses)
        {
            throw new QrCodeException("QR code usage limit has been reached.", StatusCodes.Status410Gone);
        }
    }

    private async Task<string> GenerateUniqueTokenAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var token = GenerateToken();
            var hash = HashToken(token);
            var exists = await _db.QrDeepLinks.AnyAsync(q => q.TokenHash == hash);
            if (!exists)
            {
                return token;
            }
        }

        throw new QrCodeException("Could not generate a unique QR token.", StatusCodes.Status500InternalServerError);
    }

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncode(bytes.ToArray());
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static double DistanceMeters(decimal latitudeA, decimal longitudeA, decimal latitudeB, decimal longitudeB)
    {
        const double earthRadius = 6371000;
        var lat1 = DegreesToRadians((double)latitudeA);
        var lat2 = DegreesToRadians((double)latitudeB);
        var deltaLat = DegreesToRadians((double)(latitudeB - latitudeA));
        var deltaLng = DegreesToRadians((double)(longitudeB - longitudeA));
        var value = Math.Sin(deltaLat / 2) * Math.Sin(deltaLat / 2)
            + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(deltaLng / 2) * Math.Sin(deltaLng / 2);
        return earthRadius * 2 * Math.Atan2(Math.Sqrt(value), Math.Sqrt(1 - value));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    private QrScanEvent BuildScanEvent(QrDeepLink qr, ScanQrCodeRequest request)
    {
        var context = _httpContextAccessor.HttpContext;
        var ip = context?.Connection.RemoteIpAddress?.ToString();
        var userAgent = context?.Request.Headers.UserAgent.ToString();
        var acceptLanguage = context?.Request.Headers.AcceptLanguage.ToString();
        var referrer = request.Referrer ?? context?.Request.Headers.Referer.ToString();

        return new QrScanEvent
        {
            Id = Guid.NewGuid(),
            QrCodeId = qr.Id,
            TargetType = qr.TargetType,
            TargetId = qr.TargetId,
            GuestId = Truncate(request.GuestId, 128),
            SessionId = Truncate(request.SessionId, 128),
            UserAgent = Truncate(userAgent, 512),
            Language = Truncate(request.Language ?? acceptLanguage, 128),
            Referrer = Truncate(referrer, 512),
            IpHash = HashIp(ip),
            CreatedAt = DateTime.UtcNow,
        };
    }

    private string? HashIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return null;
        }

        var salt = _configuration["QrCode:IpHashSalt"]
            ?? _configuration["Jwt:Secret"]
            ?? "development-qr-salt";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{salt}:{ip.Trim()}"));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private async Task<string> GetFrontendBaseUrlAsync()
    {
        var configured = _configuration["Frontend:BaseUrl"]
            ?? _configuration["PublicFrontendBaseUrl"];

        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = await _db.AppSettings
                .AsNoTracking()
                .Where(s => s.Key == "frontend.origin")
                .Select(s => s.Value)
                .SingleOrDefaultAsync();
        }

        configured = string.IsNullOrWhiteSpace(configured)
            ? "http://localhost:5173"
            : configured.Trim();

        return configured.TrimEnd('/');
    }

    private static string ExtractToken(string raw)
    {
        var value = raw.Trim();
        var queryStart = value.IndexOf('?');
        if (queryStart < 0)
        {
            return value;
        }

        foreach (var pair in value[(queryStart + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0].Equals("token", StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(parts[1].Replace("+", " ")).Trim();
            }
        }

        return value;
    }

    private static QrCodeDto ToDto(QrDeepLink qr, string frontendBaseUrl)
    {
        var targetRoute = BuildTargetRoute(qr.TargetType, qr.TargetId);
        var token = string.IsNullOrWhiteSpace(qr.Token) ? null : qr.Token;

        return new QrCodeDto
        {
            Id = qr.Id,
            TargetType = qr.TargetType,
            TargetId = qr.TargetId,
            TargetRoute = targetRoute,
            TargetUrl = BuildAbsoluteUrl(frontendBaseUrl, targetRoute),
            ScanUrl = BuildScanUrl(frontendBaseUrl, token),
            ScanPath = BuildScanPath(token),
            Label = qr.Label,
            IsActive = qr.IsActive,
            ExpiresAt = qr.ExpiresAt,
            MaxUses = qr.MaxUses,
            CurrentUses = qr.CurrentUses,
            CreatedAt = qr.CreatedAt,
            UpdatedAt = qr.UpdatedAt,
        };
    }

    private static QrCodeCreatedDto ToCreatedDto(QrDeepLink qr, string token, string frontendBaseUrl)
    {
        var targetRoute = BuildTargetRoute(qr.TargetType, qr.TargetId);

        return new QrCodeCreatedDto
        {
            Id = qr.Id,
            Token = token,
            TargetType = qr.TargetType,
            TargetId = qr.TargetId,
            TargetRoute = targetRoute,
            TargetUrl = BuildAbsoluteUrl(frontendBaseUrl, targetRoute),
            ScanUrl = BuildScanUrl(frontendBaseUrl, token),
            ScanPath = BuildScanPath(token),
            Label = qr.Label,
            IsActive = qr.IsActive,
            ExpiresAt = qr.ExpiresAt,
            MaxUses = qr.MaxUses,
            CurrentUses = qr.CurrentUses,
            CreatedAt = qr.CreatedAt,
            UpdatedAt = qr.UpdatedAt,
        };
    }

    private static string? BuildAbsoluteUrl(string frontendBaseUrl, string? route)
    {
        return string.IsNullOrWhiteSpace(route) ? null : $"{frontendBaseUrl}{route}";
    }

    private static string? BuildScanUrl(string frontendBaseUrl, string? token)
    {
        return string.IsNullOrWhiteSpace(token)
            ? null
            : $"{frontendBaseUrl}/qr/scan?token={Uri.EscapeDataString(token)}";
    }

    private static string? BuildScanPath(string? token)
    {
        return string.IsNullOrWhiteSpace(token)
            ? null
            : $"/qr/scan?token={Uri.EscapeDataString(token)}";
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string NormalizeTargetType(string? targetType)
    {
        var normalized = targetType?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "poi" or "pois" or "zone" or "zones" => "poi",
            "tour" or "tours" => "tour",
            "shop" or "shops" => "shop",
            _ => throw new QrCodeException("TargetType must be poi, tour, or shop."),
        };
    }

    private static string? BuildTargetRoute(string? targetType, Guid? targetId)
    {
        if (targetId is null)
        {
            return null;
        }

        return targetType switch
        {
            "poi" => $"/pois/{targetId}",
            "tour" => $"/tours/{targetId}",
            "shop" => $"/shops/{targetId}",
            _ => null,
        };
    }

    private static string Base64UrlEncode(byte[] value)
    {
        return Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
