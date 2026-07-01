using Microsoft.EntityFrameworkCore;

public class PoiService : IPoiService
{
    private readonly AppDbContext _db;
    private readonly IZoneLocalizationOrchestrator _localizationOrchestrator;
    private readonly IQrCodeService _qrCodeService;

    public PoiService(AppDbContext db, IZoneLocalizationOrchestrator localizationOrchestrator, IQrCodeService qrCodeService)
    {
        _db = db;
        _localizationOrchestrator = localizationOrchestrator;
        _qrCodeService = qrCodeService;
    }

    public async Task<PagedResponse<PoiDto>> GetPublicAsync(PoiQuery query)
    {
        var pois = await BuildReadableQuery(query, publicOnly: true).ToListAsync();
        return ToPagedResponse(pois, query, includeDetails: false);
    }

    public async Task<PoiDto> GetPublicByIdAsync(Guid id, string? lang)
    {
        var poi = await IncludeDetails(_db.Pois)
            .SingleOrDefaultAsync(p => p.Id == id && p.IsActive && !p.IsHidden && !p.IsLocked);

        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        var dto = ToDto(poi, NormalizeLang(lang), null, includeDetails: true);
        var qrCode = await _qrCodeService.GetForTargetAsync("poi", id);
        dto.QrCode = qrCode?.IsActive == true ? qrCode : null;
        return dto;
    }

    public async Task<PagedResponse<PoiDto>> GetMyAsync(AuthUserResponse user, PoiQuery query)
    {
        EnsureVendorOrAdmin(user);

        var poisQuery = BuildReadableQuery(query, publicOnly: false);
        if (!IsAdmin(user))
        {
            poisQuery = poisQuery.Where(p => p.CreatedByUserId == user.Id);
        }

        var pois = await poisQuery.ToListAsync();
        var response = ToPagedResponse(pois, query, includeDetails: true);
        foreach (var item in response.Items)
        {
            item.QrCode = await _qrCodeService.GetForTargetAsync("poi", item.Id);
        }
        return response;
    }

    public async Task<PoiDto> CreateAsync(CreatePoiRequest request, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);
        await EnsureCanManageShopAsync(request.ShopId, user);

        var descriptionVi = NormalizeRequired(request.DescriptionVi, "Vietnamese description is required.");
        ValidateHours(request.Hours ?? new List<PoiHourRequest>());
        var isActive = IsAdmin(user) ? request.IsActive ?? true : false;
        var poi = new Poi
        {
            Id = Guid.NewGuid(),
            ShopId = request.ShopId,
            Name = request.Name.Trim(),
            ImageUrl = request.ImageUrl,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Radius = request.Radius,
            OrderIndex = request.OrderIndex,
            ZoneType = request.ZoneType,
            IsMain = request.IsMain,
            ActiveTime = request.ActiveTime,
            IsActive = isActive,
            CreatedByUserId = IsAdmin(user) ? null : user.Id,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Pois.Add(poi);
        _db.ZoneTranslations.Add(new ZoneTranslation
        {
            Id = Guid.NewGuid(),
            ZoneId = poi.Id,
            Language = "vi",
            Description = descriptionVi,
            SourceTextHash = LocalizationTextFingerprint.Hash(descriptionVi),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        foreach (var hour in request.Hours ?? new List<PoiHourRequest>())
        {
            _db.PoiHours.Add(ToHour(poi.Id, hour));
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await _db.SaveChangesAsync();
        await _qrCodeService.CreateForPoiAsync(poi.Id, poi.Name, isActive);
        await transaction.CommitAsync();

        await _localizationOrchestrator.QueuePoiAsync(poi.Id, user, forceManualOverride: false);
        return await GetManageableByIdAsDtoAsync(poi.Id);
    }

    public async Task<PoiDto> UpdateAsync(Guid id, UpdatePoiRequest request, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);

        var poi = await _db.Pois
            .Include(p => p.Translations)
            .SingleOrDefaultAsync(p => p.Id == id);
        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManagePoiAsync(poi, user);

        if (request.ShopId is not null && request.ShopId != poi.ShopId)
        {
            await EnsureCanManageShopAsync(request.ShopId.Value, user);
            poi.ShopId = request.ShopId.Value;
        }

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new PoiException("POI name is required.");
            }

            poi.Name = name;
        }

        if (request.ImageUrl is not null) poi.ImageUrl = request.ImageUrl;
        if (request.Latitude is not null) poi.Latitude = request.Latitude.Value;
        if (request.Longitude is not null) poi.Longitude = request.Longitude.Value;
        if (request.Radius is not null) poi.Radius = request.Radius;
        if (request.OrderIndex is not null) poi.OrderIndex = request.OrderIndex;
        if (request.ZoneType is not null) poi.ZoneType = request.ZoneType;
        if (request.IsMain is not null) poi.IsMain = request.IsMain.Value;
        if (request.ActiveTime is not null) poi.ActiveTime = request.ActiveTime;

        if (IsAdmin(user))
        {
            if (request.IsActive is not null) poi.IsActive = request.IsActive.Value;
            if (request.IsLocked is not null) poi.IsLocked = request.IsLocked.Value;
            if (request.IsHidden is not null) poi.IsHidden = request.IsHidden.Value;
            if (request.LockReason is not null) poi.LockReason = request.LockReason;
        }

        var shouldQueueLocalization = false;
        if (request.DescriptionVi is not null)
        {
            var descriptionVi = NormalizeRequired(request.DescriptionVi, "Vietnamese description is required.");
            var sourceTextHash = LocalizationTextFingerprint.Hash(descriptionVi);
            var vietnameseTranslation = poi.Translations
                .FirstOrDefault(t => string.Equals(t.Language, "vi", StringComparison.OrdinalIgnoreCase));

            if (vietnameseTranslation is null)
            {
                vietnameseTranslation = new ZoneTranslation
                {
                    Id = Guid.NewGuid(),
                    ZoneId = poi.Id,
                    Language = "vi",
                    CreatedAt = DateTime.UtcNow,
                };
                _db.ZoneTranslations.Add(vietnameseTranslation);
            }

            vietnameseTranslation.Description = descriptionVi;
            vietnameseTranslation.SourceTextHash = sourceTextHash;
            vietnameseTranslation.UpdatedAt = DateTime.UtcNow;
            shouldQueueLocalization = true;
        }

        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        if (shouldQueueLocalization)
        {
            await _localizationOrchestrator.QueuePoiAsync(poi.Id, user, forceManualOverride: false);
        }

        return await GetManageableByIdAsDtoAsync(poi.Id);
    }

    public async Task DeleteAsync(Guid id, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);

        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == id);
        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManagePoiAsync(poi, user);

        var translations = _db.ZoneTranslations.Where(t => t.ZoneId == id);
        var narrations = _db.Narrations.Where(n => n.ZoneId == id);
        var hours = _db.PoiHours.Where(h => h.PoiId == id);
        var qrCodes = _db.QrDeepLinks.Where(q => q.TargetType == "poi" && q.TargetId == id);
        if (await _db.QrScanEvents.AnyAsync(e => e.TargetType == "poi" && e.TargetId == id))
        {
            throw new PoiException("POI has QR analytics and cannot be deleted. Deactivate or hide it instead.", StatusCodes.Status409Conflict);
        }
        _db.ZoneTranslations.RemoveRange(translations);
        _db.Narrations.RemoveRange(narrations);
        _db.PoiHours.RemoveRange(hours);
        _db.QrDeepLinks.RemoveRange(qrCodes);
        _db.Pois.Remove(poi);
        await _db.SaveChangesAsync();
    }

    public async Task<PoiDto> SetActiveAsync(Guid id, bool isActive)
    {
        var poi = await GetPoiForAdminStateAsync(id);
        poi.IsActive = isActive;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _qrCodeService.SetTargetActiveAsync("poi", id, poi.IsActive && !poi.IsHidden && !poi.IsLocked);

        return await GetManageableByIdAsDtoAsync(id);
    }

    public async Task<PoiDto> SetLockedAsync(Guid id, bool isLocked, string? reason)
    {
        var poi = await GetPoiForAdminStateAsync(id);
        poi.IsLocked = isLocked;
        poi.LockReason = isLocked ? reason : null;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _qrCodeService.SetTargetActiveAsync("poi", id, poi.IsActive && !poi.IsHidden && !poi.IsLocked);

        return await GetManageableByIdAsDtoAsync(id);
    }

    public async Task<PoiDto> SetHiddenAsync(Guid id, bool isHidden)
    {
        var poi = await GetPoiForAdminStateAsync(id);
        poi.IsHidden = isHidden;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _qrCodeService.SetTargetActiveAsync("poi", id, poi.IsActive && !poi.IsHidden && !poi.IsLocked);

        return await GetManageableByIdAsDtoAsync(id);
    }

    public async Task<IReadOnlyList<PoiTranslationDto>> GetTranslationsAsync(Guid poiId, bool includeNonPublic)
    {
        await EnsurePoiExistsForReadAsync(poiId, includeNonPublic);

        var translations = await _db.ZoneTranslations
            .Where(t => t.ZoneId == poiId)
            .OrderBy(t => t.Language)
            .ToListAsync();

        return translations.Select(ToTranslationDto).ToList();
    }

    public async Task<PoiTranslationDto> GetTranslationAsync(Guid poiId, string lang)
    {
        await EnsurePoiExistsForReadAsync(poiId, includeNonPublic: false);
        var normalizedLang = NormalizeLang(lang);

        var translation = await _db.ZoneTranslations
            .SingleOrDefaultAsync(t => t.ZoneId == poiId && t.Language == normalizedLang);

        if (translation is null)
        {
            throw new PoiException("POI translation was not found.", StatusCodes.Status404NotFound);
        }

        return ToTranslationDto(translation);
    }

    public async Task<PoiTranslationDto> UpsertTranslationAsync(
        Guid poiId,
        string lang,
        PoiTranslationRequest request,
        AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);
        EnsureSupportedLanguage(lang);

        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == poiId);
        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManagePoiAsync(poi, user);

        var normalizedLang = NormalizeLang(lang);
        var vietnameseTranslation = await _db.ZoneTranslations
            .SingleOrDefaultAsync(t => t.ZoneId == poiId && t.Language == "vi");
        var translation = await _db.ZoneTranslations
            .SingleOrDefaultAsync(t => t.ZoneId == poiId && t.Language == normalizedLang);

        if (translation is null)
        {
            translation = new ZoneTranslation
            {
                Id = Guid.NewGuid(),
                ZoneId = poiId,
                Language = normalizedLang,
                CreatedAt = DateTime.UtcNow,
            };
            _db.ZoneTranslations.Add(translation);
        }

        translation.Description = request.Description.Trim();
        translation.SourceTextHash = normalizedLang == "vi"
            ? LocalizationTextFingerprint.Hash(translation.Description)
            : vietnameseTranslation is null
                ? null
                : GetOrCreateSourceHash(vietnameseTranslation);
        translation.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        if (normalizedLang == "vi")
        {
            await _localizationOrchestrator.QueuePoiAsync(poiId, user, forceManualOverride: false);
        }
        else
        {
            await _localizationOrchestrator.QueuePoiLanguageAsync(poiId, normalizedLang, user, forceManualOverride: false);
        }

        return ToTranslationDto(translation);
    }

    public async Task DeleteTranslationAsync(Guid poiId, string lang)
    {
        var normalizedLang = NormalizeLang(lang);
        var translation = await _db.ZoneTranslations
            .SingleOrDefaultAsync(t => t.ZoneId == poiId && t.Language == normalizedLang);

        if (translation is null)
        {
            throw new PoiException("POI translation was not found.", StatusCodes.Status404NotFound);
        }

        _db.ZoneTranslations.Remove(translation);
        await _db.SaveChangesAsync();
    }

    public async Task<QueueLocalizationResultDto> QueueLocalizationAsync(Guid poiId, AuthUserResponse user, bool forceManualOverride)
    {
        EnsureVendorOrAdmin(user);

        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == poiId);
        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManagePoiAsync(poi, user);
        await _localizationOrchestrator.QueuePoiAsync(poiId, user, forceManualOverride);

        return new QueueLocalizationResultDto
        {
            Scope = "poi",
            PoiId = poiId,
            Status = "queued",
            ForceManualOverride = forceManualOverride,
        };
    }

    public async Task<IReadOnlyList<PoiHourDto>> GetHoursAsync(Guid poiId)
    {
        await EnsurePoiExistsForReadAsync(poiId, includeNonPublic: false);
        return await _db.PoiHours
            .Where(h => h.PoiId == poiId)
            .OrderBy(h => h.DayOfWeek)
            .Select(h => ToHourDto(h))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PoiHourDto>> ReplaceHoursAsync(Guid poiId, ReplacePoiHoursRequest request, AuthUserResponse user)
    {
        var poi = await GetManageablePoiAsync(poiId, user);
        var requestedHours = request.Hours ?? new List<PoiHourRequest>();
        ValidateHours(requestedHours);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        _db.PoiHours.RemoveRange(_db.PoiHours.Where(h => h.PoiId == poiId));
        await _db.SaveChangesAsync();
        foreach (var hour in requestedHours)
        {
            _db.PoiHours.Add(ToHour(poiId, hour));
        }
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await _db.PoiHours
            .Where(h => h.PoiId == poiId)
            .OrderBy(h => h.DayOfWeek)
            .Select(h => ToHourDto(h))
            .ToListAsync();
    }

    public async Task<PoiHourDto> AddHourAsync(Guid poiId, PoiHourRequest request, AuthUserResponse user)
    {
        await GetManageablePoiAsync(poiId, user);
        ValidateHour(request);
        if (await _db.PoiHours.AnyAsync(h => h.PoiId == poiId && h.DayOfWeek == request.DayOfWeek))
        {
            throw new PoiException("An opening-hours row already exists for this day.", StatusCodes.Status409Conflict);
        }

        var hour = ToHour(poiId, request);
        _db.PoiHours.Add(hour);
        await _db.SaveChangesAsync();
        return ToHourDto(hour);
    }

    public async Task<PoiHourDto> UpdateHourAsync(Guid id, PoiHourRequest request, AuthUserResponse user)
    {
        ValidateHour(request);
        var hour = await _db.PoiHours.SingleOrDefaultAsync(h => h.Id == id)
            ?? throw new PoiException("POI hour was not found.", StatusCodes.Status404NotFound);
        await GetManageablePoiAsync(hour.PoiId, user);
        if (await _db.PoiHours.AnyAsync(h => h.PoiId == hour.PoiId && h.DayOfWeek == request.DayOfWeek && h.Id != id))
        {
            throw new PoiException("An opening-hours row already exists for this day.", StatusCodes.Status409Conflict);
        }

        hour.DayOfWeek = request.DayOfWeek;
        hour.OpenTime = request.OpenTime;
        hour.CloseTime = request.CloseTime;
        await _db.SaveChangesAsync();
        return ToHourDto(hour);
    }

    public async Task DeleteHourAsync(Guid id, AuthUserResponse user)
    {
        var hour = await _db.PoiHours.SingleOrDefaultAsync(h => h.Id == id)
            ?? throw new PoiException("POI hour was not found.", StatusCodes.Status404NotFound);
        await GetManageablePoiAsync(hour.PoiId, user);
        _db.PoiHours.Remove(hour);
        await _db.SaveChangesAsync();
    }

    public async Task<PoiImageFile> GetImageAsync(Guid poiId)
    {
        var poi = await _db.Pois.AsNoTracking().SingleOrDefaultAsync(p => p.Id == poiId)
            ?? throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        if (poi.ImageContent is not { Length: > 0 } || string.IsNullOrWhiteSpace(poi.ImageContentType))
        {
            throw new PoiException("POI image was not found.", StatusCodes.Status404NotFound);
        }

        return new PoiImageFile(poi.ImageContent, poi.ImageContentType, poi.ImageFileName ?? "poi-image", poi.ImageUpdatedAt);
    }

    public async Task<PoiDto> UploadImageAsync(Guid poiId, IFormFile file, AuthUserResponse user)
    {
        const long maxSize = 5 * 1024 * 1024;
        var poi = await GetManageablePoiAsync(poiId, user);
        if (file.Length is <= 0 or > maxSize)
        {
            throw new PoiException("Image must be between 1 byte and 5 MB.");
        }

        var contentType = file.ContentType.Trim().ToLowerInvariant();
        if (contentType is not ("image/jpeg" or "image/png" or "image/webp"))
        {
            throw new PoiException("Image must be JPEG, PNG, or WebP.");
        }

        await using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        var content = memory.ToArray();
        if (!HasValidImageSignature(content, contentType))
        {
            throw new PoiException("Image content does not match its file type.");
        }

        poi.ImageContent = content;
        poi.ImageContentType = contentType;
        poi.ImageFileName = Path.GetFileName(file.FileName);
        poi.ImageFileSizeBytes = content.Length;
        poi.ImageUpdatedAt = DateTime.UtcNow;
        poi.ImageUrl = null;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return await GetManageableByIdAsDtoAsync(poiId);
    }

    public async Task<PoiDto> DeleteImageAsync(Guid poiId, AuthUserResponse user)
    {
        var poi = await GetManageablePoiAsync(poiId, user);
        poi.ImageContent = null;
        poi.ImageContentType = null;
        poi.ImageFileName = null;
        poi.ImageFileSizeBytes = null;
        poi.ImageUpdatedAt = null;
        poi.ImageUrl = null;
        poi.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return await GetManageableByIdAsDtoAsync(poiId);
    }

    private IQueryable<Poi> BuildReadableQuery(PoiQuery query, bool publicOnly)
    {
        var pois = IncludeDetails(_db.Pois);

        if (publicOnly)
        {
            pois = pois.Where(p => p.IsActive && !p.IsHidden && !p.IsLocked);
        }

        if (query.ShopId is not null)
        {
            pois = pois.Where(p => p.ShopId == query.ShopId);
        }

        var zoneType = query.ZoneType ?? query.CategoryId;
        if (zoneType is not null)
        {
            pois = pois.Where(p => p.ZoneType == zoneType);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLower();
            pois = pois.Where(p =>
                p.Name.ToLower().Contains(keyword)
                || (p.Shop != null && p.Shop.Name.ToLower().Contains(keyword))
                || (p.Shop != null && p.Shop.Address != null && p.Shop.Address.ToLower().Contains(keyword))
                || p.Translations.Any(t => t.Description != null && t.Description.ToLower().Contains(keyword)));
        }

        return pois;
    }

    private static IQueryable<Poi> IncludeDetails(IQueryable<Poi> query)
    {
        return query
            .Include(p => p.Shop)
            .Include(p => p.Hours)
            .Include(p => p.Translations)
            .Include(p => p.Narrations);
    }

    private PagedResponse<PoiDto> ToPagedResponse(List<Poi> pois, PoiQuery query, bool includeDetails)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var lang = NormalizeLang(query.Lang);
        var withDistance = AddDistanceAndSort(pois, query, lang, includeDetails);
        var total = withDistance.Count;

        return new PagedResponse<PoiDto>
        {
            Items = withDistance.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    private static List<PoiDto> AddDistanceAndSort(List<Poi> pois, PoiQuery query, string lang, bool includeDetails)
    {
        var dtos = pois
            .Select(p =>
            {
                double? distance = null;
                if (query.Lat is not null && query.Lng is not null)
                {
                    distance = CalculateDistanceMeters(
                        (double)query.Lat.Value,
                        (double)query.Lng.Value,
                        (double)p.Latitude,
                        (double)p.Longitude);
                }

                return ToDto(p, lang, distance, includeDetails);
            })
            .ToList();

        if (query.Radius is not null && query.Lat is not null && query.Lng is not null)
        {
            dtos = dtos
                .Where(p => p.DistanceMeters is not null && p.DistanceMeters <= query.Radius.Value)
                .ToList();
        }

        if (string.Equals(query.Sort, "distance", StringComparison.OrdinalIgnoreCase)
            && query.Lat is not null
            && query.Lng is not null)
        {
            dtos = dtos.OrderBy(p => p.DistanceMeters).ToList();
        }
        else
        {
            dtos = dtos.OrderBy(p => p.OrderIndex ?? int.MaxValue).ThenBy(p => p.Name).ToList();
        }

        return dtos;
    }

    private async Task<PoiDto> GetManageableByIdAsDtoAsync(Guid id)
    {
        var poi = await IncludeDetails(_db.Pois).SingleAsync(p => p.Id == id);
        var dto = ToDto(poi, "vi", null, includeDetails: true);
        dto.QrCode = await _qrCodeService.GetForTargetAsync("poi", id);
        return dto;
    }

    private async Task<Poi> GetManageablePoiAsync(Guid id, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);
        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == id)
            ?? throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        await EnsureCanManagePoiAsync(poi, user);
        return poi;
    }

    private async Task<Poi> GetPoiForAdminStateAsync(Guid id)
    {
        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == id);
        if (poi is null)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }

        return poi;
    }

    private async Task EnsurePoiExistsForReadAsync(Guid poiId, bool includeNonPublic)
    {
        var exists = includeNonPublic
            ? await _db.Pois.AnyAsync(p => p.Id == poiId)
            : await _db.Pois.AnyAsync(p => p.Id == poiId && p.IsActive && !p.IsHidden && !p.IsLocked);

        if (!exists)
        {
            throw new PoiException("POI was not found.", StatusCodes.Status404NotFound);
        }
    }

    private async Task EnsureCanManageShopAsync(Guid shopId, AuthUserResponse user)
    {
        var shopExists = await _db.Shops.AnyAsync(s => s.Id == shopId);
        if (!shopExists)
        {
            throw new PoiException("Shop was not found.", StatusCodes.Status404NotFound);
        }

        if (IsAdmin(user))
        {
            return;
        }

        var ownsShop = await _db.UserShops.AnyAsync(us => us.UserId == user.Id && us.ShopId == shopId);
        if (!ownsShop)
        {
            throw new PoiException("You can only manage POIs for your own shops.", StatusCodes.Status403Forbidden);
        }
    }

    private async Task EnsureCanManagePoiAsync(Poi poi, AuthUserResponse user)
    {
        if (IsAdmin(user))
        {
            return;
        }

        if (poi.ShopId is null)
        {
            throw new PoiException("This POI is not assigned to a shop.", StatusCodes.Status403Forbidden);
        }

        if (poi.CreatedByUserId != user.Id)
        {
            throw new PoiException("You can only manage POIs that you created.", StatusCodes.Status403Forbidden);
        }
    }

    private static void EnsureVendorOrAdmin(AuthUserResponse user)
    {
        if (user.Role is not (0 or 1))
        {
            throw new PoiException("Vendor or Admin role is required.", StatusCodes.Status403Forbidden);
        }
    }

    private static void EnsureSupportedLanguage(string language)
    {
        if (!LocalizationLanguageCatalog.Contains(language))
        {
            throw new PoiException("Unsupported translation language.");
        }
    }

    private static bool IsAdmin(AuthUserResponse user) => user.Role == 0;

    private static PoiDto ToDto(Poi poi, string lang, double? distanceMeters, bool includeDetails)
    {
        var translation = poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, lang, StringComparison.OrdinalIgnoreCase))
            ?? poi.Translations.FirstOrDefault();

        return new PoiDto
        {
            Id = poi.Id,
            ShopId = poi.ShopId,
            ShopName = poi.Shop?.Name,
            ShopAddress = poi.Shop?.Address,
            ShopPhoneNumber = poi.Shop?.PhoneNumber,
            Name = poi.Name,
            ImageUrl = poi.ImageContent is { Length: > 0 }
                ? $"/api/pois/{poi.Id}/image?v={poi.ImageUpdatedAt?.Ticks ?? 0}"
                : poi.ImageUrl,
            Latitude = poi.Latitude,
            Longitude = poi.Longitude,
            Radius = poi.Radius,
            OrderIndex = poi.OrderIndex,
            ZoneType = poi.ZoneType,
            IsActive = poi.IsActive,
            IsMain = poi.IsMain,
            IsLocked = poi.IsLocked,
            IsHidden = poi.IsHidden,
            LockReason = poi.LockReason,
            ActiveTime = poi.ActiveTime,
            Language = translation?.Language,
            Description = translation?.Description,
            DistanceMeters = distanceMeters,
            CreatedAt = poi.CreatedAt,
            UpdatedAt = poi.UpdatedAt,
            Hours = includeDetails
                ? poi.Hours.OrderBy(h => h.DayOfWeek).Select(ToHourDto).ToList()
                : new List<PoiHourDto>(),
            Narrations = includeDetails
                ? poi.Narrations
                    .Where(n => string.Equals(n.ApprovalStatus, "approved", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(n => n.Language)
                    .Select(ToNarrationDto)
                    .ToList()
                : new List<NarrationDto>(),
        };
    }

    private static PoiHourDto ToHourDto(PoiHour hour)
    {
        return new PoiHourDto
        {
            Id = hour.Id,
            DayOfWeek = hour.DayOfWeek,
            OpenTime = hour.OpenTime,
            CloseTime = hour.CloseTime,
        };
    }

    private static PoiHour ToHour(Guid poiId, PoiHourRequest request)
    {
        return new PoiHour
        {
            Id = Guid.NewGuid(),
            PoiId = poiId,
            DayOfWeek = request.DayOfWeek,
            OpenTime = request.OpenTime,
            CloseTime = request.CloseTime,
            CreatedAt = DateTime.UtcNow,
        };
    }

    private static void ValidateHours(IEnumerable<PoiHourRequest> hours)
    {
        var rows = hours.ToList();
        if (rows.GroupBy(h => h.DayOfWeek).Any(group => group.Count() > 1))
        {
            throw new PoiException("Only one opening-hours row is allowed per day.");
        }
        foreach (var hour in rows) ValidateHour(hour);
    }

    private static void ValidateHour(PoiHourRequest hour)
    {
        if (hour.DayOfWeek is < 0 or > 6) throw new PoiException("DayOfWeek must be between 0 and 6.");
        if (hour.CloseTime <= hour.OpenTime) throw new PoiException("CloseTime must be after OpenTime.");
    }

    private static bool HasValidImageSignature(byte[] content, string contentType)
    {
        return contentType switch
        {
            "image/jpeg" => content.Length >= 3 && content[0] == 0xff && content[1] == 0xd8 && content[2] == 0xff,
            "image/png" => content.Length >= 8 && content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/webp" => content.Length >= 12
                && content.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                && content.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false,
        };
    }

    private static NarrationDto ToNarrationDto(Narration narration)
    {
        return new NarrationDto
        {
            Id = narration.Id,
            Language = narration.Language,
            Text = narration.Text,
            VoiceId = narration.VoiceId,
            FileUrl = narration.AudioContent is { Length: > 0 } ? $"/api/audio/{narration.Id}/file" : narration.FileUrl,
            AudioStatus = narration.AudioStatus,
            ApprovalStatus = narration.ApprovalStatus,
            GeneratedAt = narration.GeneratedAt,
            GenerationError = narration.GenerationError,
            IsManualOverride = narration.IsManualOverride,
        };
    }

    private static PoiTranslationDto ToTranslationDto(ZoneTranslation translation)
    {
        return new PoiTranslationDto
        {
            Id = translation.Id,
            PoiId = translation.ZoneId ?? Guid.Empty,
            Language = translation.Language ?? string.Empty,
            Description = translation.Description,
            CreatedAt = translation.CreatedAt,
            UpdatedAt = translation.UpdatedAt,
        };
    }

    private static string NormalizeLang(string? lang)
    {
        return string.IsNullOrWhiteSpace(lang) ? "vi" : lang.Trim().ToLowerInvariant();
    }

    private static string NormalizeRequired(string? value, string message)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new PoiException(message);
        }

        return normalized;
    }

    private static string GetOrCreateSourceHash(ZoneTranslation vietnameseTranslation)
    {
        if (!string.IsNullOrWhiteSpace(vietnameseTranslation.SourceTextHash))
        {
            return vietnameseTranslation.SourceTextHash;
        }

        vietnameseTranslation.SourceTextHash = LocalizationTextFingerprint.Hash(vietnameseTranslation.Description);
        return vietnameseTranslation.SourceTextHash;
    }

    private static double CalculateDistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double earthRadiusMeters = 6371000;
        var dLat = ToRadians(lat2 - lat1);
        var dLng = ToRadians(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2))
            * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return earthRadiusMeters * c;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
