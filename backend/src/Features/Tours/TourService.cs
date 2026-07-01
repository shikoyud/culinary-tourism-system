using Microsoft.EntityFrameworkCore;

public class TourService : ITourService
{
    private readonly AppDbContext _db;

    public TourService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResponse<TourDto>> GetPublicAsync(TourQuery query)
    {
        var tours = IncludeDetails(_db.Tours);

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLower();
            tours = tours.Where(t =>
                t.Name.ToLower().Contains(keyword)
                || t.Translations.Any(tr =>
                    (tr.Name != null && tr.Name.ToLower().Contains(keyword))
                    || (tr.Description != null && tr.Description.ToLower().Contains(keyword))));
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await tours.CountAsync();
        var items = await tours
            .OrderBy(t => t.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResponse<TourDto>
        {
            Items = items.Select(t => ToDto(t, NormalizeLang(query.Lang), query.IncludePois)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    public async Task<TourDto> GetPublicByIdAsync(Guid id, string? lang)
    {
        var tour = await IncludeDetails(_db.Tours).SingleOrDefaultAsync(t => t.Id == id);
        if (tour is null)
        {
            throw new TourException("Tour was not found.", StatusCodes.Status404NotFound);
        }

        return ToDto(tour, NormalizeLang(lang), includePois: true);
    }

    public async Task<TourDto> CreateAsync(CreateTourRequest request)
    {
        var tour = new Tour
        {
            Id = Guid.NewGuid(),
            Name = NormalizeRequired(request.Name, "Tour name is required."),
            ImageUrl = request.ImageUrl,
            Duration = request.Duration,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Tours.Add(tour);
        await _db.SaveChangesAsync();

        return await GetPublicByIdAsync(tour.Id, null);
    }

    public async Task<TourDto> UpdateAsync(Guid id, UpdateTourRequest request)
    {
        var tour = await GetTourOrThrowAsync(id);

        if (request.Name is not null)
        {
            tour.Name = NormalizeRequired(request.Name, "Tour name is required.");
        }

        if (request.ImageUrl is not null) tour.ImageUrl = request.ImageUrl;
        if (request.Duration is not null) tour.Duration = request.Duration;
        tour.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return await GetPublicByIdAsync(id, null);
    }

    public async Task DeleteAsync(Guid id)
    {
        var tour = await GetTourOrThrowAsync(id);

        _db.TourZones.RemoveRange(_db.TourZones.Where(tz => tz.TourId == id));
        _db.TourTranslations.RemoveRange(_db.TourTranslations.Where(t => t.TourId == id));
        _db.Tours.Remove(tour);
        await _db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TourPoiDto>> GetPoisAsync(Guid id, string? lang)
    {
        var tour = await IncludeDetails(_db.Tours).SingleOrDefaultAsync(t => t.Id == id);
        if (tour is null)
        {
            throw new TourException("Tour was not found.", StatusCodes.Status404NotFound);
        }

        return ToTourPois(tour, NormalizeLang(lang));
    }

    public async Task<IReadOnlyList<TourPoiDto>> ReplacePoisAsync(Guid id, ReplaceTourPoisRequest request)
    {
        await EnsureTourExistsAsync(id);
        var poiIds = request.Pois.Select(p => p.PoiId).Distinct().ToList();
        await EnsurePoisExistAsync(poiIds);

        _db.TourZones.RemoveRange(_db.TourZones.Where(tz => tz.TourId == id));

        var order = 0;
        foreach (var item in request.Pois)
        {
            _db.TourZones.Add(new TourZone
            {
                TourId = id,
                ZoneId = item.PoiId,
                OrderIndex = item.OrderIndex ?? order++,
            });
        }

        await TouchTourAsync(id);
        await _db.SaveChangesAsync();

        return await GetPoisAsync(id, null);
    }

    public async Task<IReadOnlyList<TourPoiDto>> AddPoiAsync(Guid id, Guid poiId, TourPoiRequest request)
    {
        await EnsureTourExistsAsync(id);
        await EnsurePoisExistAsync(new[] { poiId });

        var existing = await _db.TourZones.SingleOrDefaultAsync(tz => tz.TourId == id && tz.ZoneId == poiId);
        if (existing is null)
        {
            _db.TourZones.Add(new TourZone
            {
                TourId = id,
                ZoneId = poiId,
                OrderIndex = request.OrderIndex,
            });
        }
        else
        {
            existing.OrderIndex = request.OrderIndex;
        }

        await TouchTourAsync(id);
        await _db.SaveChangesAsync();

        return await GetPoisAsync(id, null);
    }

    public async Task DeletePoiAsync(Guid id, Guid poiId)
    {
        var link = await _db.TourZones.SingleOrDefaultAsync(tz => tz.TourId == id && tz.ZoneId == poiId);
        if (link is null)
        {
            throw new TourException("Tour POI was not found.", StatusCodes.Status404NotFound);
        }

        _db.TourZones.Remove(link);
        await TouchTourAsync(id);
        await _db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TourTranslationDto>> GetTranslationsAsync(Guid id)
    {
        await EnsureTourExistsAsync(id);

        return await _db.TourTranslations
            .Where(t => t.TourId == id)
            .OrderBy(t => t.Language)
            .Select(t => ToTranslationDto(t))
            .ToListAsync();
    }

    public async Task<TourTranslationDto> UpsertTranslationAsync(Guid id, string lang, TourTranslationRequest request)
    {
        await EnsureTourExistsAsync(id);
        var normalizedLang = NormalizeLang(lang);

        var translation = await _db.TourTranslations
            .SingleOrDefaultAsync(t => t.TourId == id && t.Language == normalizedLang);

        if (translation is null)
        {
            translation = new TourTranslation
            {
                Id = Guid.NewGuid(),
                TourId = id,
                Language = normalizedLang,
                CreatedAt = DateTime.UtcNow,
            };
            _db.TourTranslations.Add(translation);
        }

        if (request.Name is not null) translation.Name = request.Name.Trim();
        if (request.Description is not null) translation.Description = request.Description.Trim();
        translation.UpdatedAt = DateTime.UtcNow;

        await TouchTourAsync(id);
        await _db.SaveChangesAsync();

        return ToTranslationDto(translation);
    }

    public async Task DeleteTranslationAsync(Guid id, string lang)
    {
        var normalizedLang = NormalizeLang(lang);
        var translation = await _db.TourTranslations
            .SingleOrDefaultAsync(t => t.TourId == id && t.Language == normalizedLang);

        if (translation is null)
        {
            throw new TourException("Tour translation was not found.", StatusCodes.Status404NotFound);
        }

        _db.TourTranslations.Remove(translation);
        await TouchTourAsync(id);
        await _db.SaveChangesAsync();
    }

    private static IQueryable<Tour> IncludeDetails(IQueryable<Tour> query)
    {
        return query
            .Include(t => t.Translations)
            .Include(t => t.TourZones)
                .ThenInclude(tz => tz.Poi)
                    .ThenInclude(p => p!.Shop)
            .Include(t => t.TourZones)
                .ThenInclude(tz => tz.Poi)
                    .ThenInclude(p => p!.Translations);
    }

    private async Task<Tour> GetTourOrThrowAsync(Guid id)
    {
        var tour = await _db.Tours.SingleOrDefaultAsync(t => t.Id == id);
        if (tour is null)
        {
            throw new TourException("Tour was not found.", StatusCodes.Status404NotFound);
        }

        return tour;
    }

    private async Task EnsureTourExistsAsync(Guid id)
    {
        var exists = await _db.Tours.AnyAsync(t => t.Id == id);
        if (!exists)
        {
            throw new TourException("Tour was not found.", StatusCodes.Status404NotFound);
        }
    }

    private async Task EnsurePoisExistAsync(IReadOnlyCollection<Guid> poiIds)
    {
        if (poiIds.Count == 0)
        {
            return;
        }

        var existingCount = await _db.Pois.CountAsync(p => poiIds.Contains(p.Id));
        if (existingCount != poiIds.Count)
        {
            throw new TourException("One or more POIs were not found.", StatusCodes.Status404NotFound);
        }
    }

    private async Task TouchTourAsync(Guid id)
    {
        var tour = await _db.Tours.SingleOrDefaultAsync(t => t.Id == id);
        if (tour is not null)
        {
            tour.UpdatedAt = DateTime.UtcNow;
        }
    }

    private static TourDto ToDto(Tour tour, string lang, bool includePois)
    {
        var translation = tour.Translations
            .FirstOrDefault(t => string.Equals(t.Language, lang, StringComparison.OrdinalIgnoreCase))
            ?? tour.Translations.FirstOrDefault();

        return new TourDto
        {
            Id = tour.Id,
            Name = tour.Name,
            LocalizedName = translation?.Name,
            Description = translation?.Description,
            Language = translation?.Language,
            ImageUrl = tour.ImageUrl,
            Duration = tour.Duration,
            PoiCount = tour.TourZones.Count(tz => IsPublicPoi(tz.Poi)),
            CreatedAt = tour.CreatedAt,
            UpdatedAt = tour.UpdatedAt,
            Pois = includePois ? ToTourPois(tour, lang).ToList() : new List<TourPoiDto>(),
        };
    }

    private static IReadOnlyList<TourPoiDto> ToTourPois(Tour tour, string lang)
    {
        return tour.TourZones
            .Where(tz => IsPublicPoi(tz.Poi))
            .OrderBy(tz => tz.OrderIndex ?? int.MaxValue)
            .ThenBy(tz => tz.Poi!.Name)
            .Select(tz => ToTourPoiDto(tz, lang))
            .ToList();
    }

    private static TourPoiDto ToTourPoiDto(TourZone tourZone, string lang)
    {
        var poi = tourZone.Poi!;
        var translation = poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, lang, StringComparison.OrdinalIgnoreCase))
            ?? poi.Translations.FirstOrDefault();

        return new TourPoiDto
        {
            Id = poi.Id,
            OrderIndex = tourZone.OrderIndex,
            Name = poi.Name,
            Description = translation?.Description,
            Language = translation?.Language,
            ImageUrl = poi.ImageContent is { Length: > 0 } ? $"/api/pois/{poi.Id}/image?v={poi.ImageUpdatedAt?.Ticks ?? 0}" : poi.ImageUrl,
            Latitude = poi.Latitude,
            Longitude = poi.Longitude,
            Radius = poi.Radius,
            ZoneType = poi.ZoneType,
            ShopId = poi.ShopId,
            ShopName = poi.Shop?.Name,
        };
    }

    private static TourTranslationDto ToTranslationDto(TourTranslation translation)
    {
        return new TourTranslationDto
        {
            Id = translation.Id,
            TourId = translation.TourId ?? Guid.Empty,
            Language = translation.Language ?? string.Empty,
            Name = translation.Name,
            Description = translation.Description,
            CreatedAt = translation.CreatedAt,
            UpdatedAt = translation.UpdatedAt,
        };
    }

    private static bool IsPublicPoi(Poi? poi)
    {
        return poi is not null && poi.IsActive && !poi.IsHidden && !poi.IsLocked;
    }

    private static string NormalizeLang(string? lang)
    {
        return string.IsNullOrWhiteSpace(lang) ? "vi" : lang.Trim().ToLowerInvariant();
    }

    private static string NormalizeRequired(string value, string message)
    {
        var normalized = value.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new TourException(message);
        }

        return normalized;
    }
}
