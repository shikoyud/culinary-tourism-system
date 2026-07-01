using Microsoft.EntityFrameworkCore;

public class AdminService : IAdminService
{
    private readonly AppDbContext _db;
    private readonly IUserService _userService;
    private readonly IPoiService _poiService;
    private readonly IAudioService _audioService;
    private readonly IZoneLocalizationOrchestrator _localizationOrchestrator;
    private readonly IQrCodeService _qrCodeService;

    public AdminService(
        AppDbContext db,
        IUserService userService,
        IPoiService poiService,
        IAudioService audioService,
        IZoneLocalizationOrchestrator localizationOrchestrator,
        IQrCodeService qrCodeService)
    {
        _db = db;
        _userService = userService;
        _poiService = poiService;
        _audioService = audioService;
        _localizationOrchestrator = localizationOrchestrator;
        _qrCodeService = qrCodeService;
    }

    public async Task<AdminDashboardDto> GetDashboardAsync()
    {
        return new AdminDashboardDto
        {
            TotalUsers = await _db.Users.CountAsync(),
            ActiveUsers = await _db.Users.CountAsync(u => u.IsActive),
            PendingVendors = await _db.Users.CountAsync(u => u.Role == 1 && !u.IsActive),
            TotalShops = await _db.Shops.CountAsync(),
            TotalPois = await _db.Pois.CountAsync(),
            ActivePois = await _db.Pois.CountAsync(p => p.IsActive && !p.IsHidden && !p.IsLocked),
            PendingPois = await _db.Pois.CountAsync(p => !p.IsActive || p.IsHidden || p.IsLocked),
            TotalTours = await _db.Tours.CountAsync(),
            TotalFavorites = await _db.GuestFavorites.CountAsync(),
            TotalNarrations = await _db.Narrations.CountAsync(),
            PendingAudio = await _db.Narrations.CountAsync(n => n.ApprovalStatus == null || n.ApprovalStatus.ToLower() == "pending"),
            ApprovedAudio = await _db.Narrations.CountAsync(n => n.ApprovalStatus != null && n.ApprovalStatus.ToLower() == "approved"),
            TotalQrCodes = await _db.QrDeepLinks.CountAsync(),
            ActiveQrCodes = await _db.QrDeepLinks.CountAsync(q => q.IsActive),
            TotalQrScans = await GetTotalQrScansAsync(),
            TotalQrDevices = await CountQrDevicesAsync(null),
            ActiveQrDevices = await CountQrDevicesAsync(DateTime.UtcNow.AddMinutes(-10)),
        };
    }

    public async Task<IReadOnlyList<PendingVendorDto>> GetPendingVendorsAsync()
    {
        return await _db.Users
            .Where(u => u.Role == 1 && !u.IsActive)
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new PendingVendorDto
            {
                Id = u.Id,
                Username = u.Username,
                FullName = u.FullName,
                Email = u.Email,
                CreatedAt = u.CreatedAt,
            })
            .ToListAsync();
    }

    public async Task<UserDto> ApproveVendorAsync(Guid id)
    {
        var user = await GetVendorOrThrowAsync(id);
        user.IsActive = true;
        await _db.SaveChangesAsync();

        return await _userService.GetByIdAsync(id);
    }

    public async Task<UserDto> RejectVendorAsync(Guid id, AdminRejectRequest? request)
    {
        var user = await GetVendorOrThrowAsync(id);
        user.IsActive = false;
        await _db.SaveChangesAsync();

        return await _userService.GetByIdAsync(id);
    }

    public async Task<IReadOnlyList<PendingPoiDto>> GetPendingPoisAsync()
    {
        return await _db.Pois
            .Include(p => p.Shop)
            .Where(p => !p.IsActive || p.IsHidden || p.IsLocked)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PendingPoiDto
            {
                Id = p.Id,
                Name = p.Name,
                ShopId = p.ShopId,
                ShopName = p.Shop == null ? null : p.Shop.Name,
                IsActive = p.IsActive,
                IsHidden = p.IsHidden,
                IsLocked = p.IsLocked,
                LockReason = p.LockReason,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt,
            })
            .ToListAsync();
    }

    public async Task<PoiDto> ApprovePoiAsync(Guid id)
    {
        var poi = await GetPoiOrThrowAsync(id);
        poi.IsActive = true;
        poi.IsHidden = false;
        poi.IsLocked = false;
        poi.LockReason = null;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _qrCodeService.SetTargetActiveAsync("poi", id, true);

        return await _poiService.GetPublicByIdAsync(id, null);
    }

    public async Task<PoiDto> RejectPoiAsync(Guid id, AdminRejectRequest? request)
    {
        var poi = await GetPoiOrThrowAsync(id);
        poi.IsActive = false;
        poi.IsHidden = true;
        poi.IsLocked = true;
        poi.LockReason = string.IsNullOrWhiteSpace(request?.Reason) ? "Rejected by admin." : request.Reason.Trim();
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return await _poiService.SetHiddenAsync(id, true);
    }

    public async Task<BackfillLocalizationResultDto> QueueLocalizationBackfillAsync(AuthUserResponse user)
    {
        var count = await _localizationOrchestrator.QueueBackfillAsync(user);
        return new BackfillLocalizationResultDto
        {
            QueuedPois = count,
            Status = "queued",
        };
    }

    public async Task<IReadOnlyList<PendingAudioDto>> GetAudioAsync()
    {
        return await _db.Narrations
            .Include(n => n.Poi)
            .OrderByDescending(n => n.UpdatedAt ?? n.GeneratedAt)
            .ThenBy(n => n.Language)
            .Select(n => new PendingAudioDto
            {
                Id = n.Id,
                PoiId = n.ZoneId,
                PoiName = n.Poi == null ? null : n.Poi.Name,
                Language = n.Language,
                Text = n.Text,
                AudioStatus = n.AudioStatus,
                ApprovalStatus = n.ApprovalStatus,
                UpdatedBy = n.UpdatedBy,
                UpdatedAt = n.UpdatedAt,
                GeneratedAt = n.GeneratedAt,
                GenerationError = n.GenerationError,
                IsManualOverride = n.IsManualOverride,
            })
            .Take(200)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PendingAudioDto>> GetPendingAudioAsync()
    {
        return await _db.Narrations
            .Include(n => n.Poi)
            .Where(n => n.ApprovalStatus == null || n.ApprovalStatus.ToLower() == "pending")
            .OrderByDescending(n => n.UpdatedAt)
            .Select(n => new PendingAudioDto
            {
                Id = n.Id,
                PoiId = n.ZoneId,
                PoiName = n.Poi == null ? null : n.Poi.Name,
                Language = n.Language,
                Text = n.Text,
                AudioStatus = n.AudioStatus,
                ApprovalStatus = n.ApprovalStatus,
                UpdatedBy = n.UpdatedBy,
                UpdatedAt = n.UpdatedAt,
                GeneratedAt = n.GeneratedAt,
                GenerationError = n.GenerationError,
                IsManualOverride = n.IsManualOverride,
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AppSettingDto>> GetSettingsAsync()
    {
        return await _db.AppSettings
            .OrderBy(s => s.Key)
            .Select(s => ToDto(s))
            .ToListAsync();
    }

    public async Task<AppSettingDto> UpsertSettingAsync(string key, UpdateAppSettingRequest request)
    {
        var normalizedKey = key.Trim();
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            throw new AdminException("Setting key is required.");
        }

        var setting = await _db.AppSettings.SingleOrDefaultAsync(s => s.Key == normalizedKey);
        if (setting is null)
        {
            setting = new AppSetting
            {
                Key = normalizedKey,
            };
            _db.AppSettings.Add(setting);
        }

        setting.Value = request.Value;
        setting.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(setting);
    }

    private async Task<User> GetVendorOrThrowAsync(Guid id)
    {
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Id == id && u.Role == 1);
        if (user is null)
        {
            throw new AdminException("Vendor was not found.", StatusCodes.Status404NotFound);
        }

        return user;
    }

    private async Task<Poi> GetPoiOrThrowAsync(Guid id)
    {
        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == id);
        if (poi is null)
        {
            throw new AdminException("POI was not found.", StatusCodes.Status404NotFound);
        }

        return poi;
    }

    private static AppSettingDto ToDto(AppSetting setting)
    {
        return new AppSettingDto
        {
            Key = setting.Key,
            Value = setting.Value,
            UpdatedAt = setting.UpdatedAt,
        };
    }

    private async Task<int> GetTotalQrScansAsync()
    {
        var eventCount = await _db.QrScanEvents.CountAsync();
        return eventCount > 0 ? eventCount : await _db.QrDeepLinks.SumAsync(q => q.CurrentUses);
    }

    private async Task<int> CountQrDevicesAsync(DateTime? since)
    {
        var query = _db.QrScanEvents.AsQueryable();
        if (since is not null)
        {
            query = query.Where(e => e.CreatedAt >= since.Value);
        }

        var rows = await query
            .Select(e => new { e.SessionId, e.GuestId, e.IpHash, e.UserAgent, e.Id })
            .ToListAsync();

        return rows
            .Select(e => !string.IsNullOrWhiteSpace(e.SessionId) ? $"session:{e.SessionId}"
                : !string.IsNullOrWhiteSpace(e.GuestId) ? $"guest:{e.GuestId}"
                : !string.IsNullOrWhiteSpace(e.IpHash) ? $"ip:{e.IpHash}"
                : $"ua:{e.UserAgent ?? e.Id.ToString()}")
            .Distinct()
            .Count();
    }
}
