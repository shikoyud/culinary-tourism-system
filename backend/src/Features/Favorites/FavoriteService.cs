using Microsoft.EntityFrameworkCore;

public class FavoriteService : IFavoriteService
{
    private readonly AppDbContext _db;

    public FavoriteService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<FavoriteDto>> GetByGuestAsync(FavoriteQuery query)
    {
        var guestId = NormalizeGuestId(query.GuestId);
        var lang = NormalizeLang(query.Lang);

        var favorites = await IncludePoiDetails(_db.GuestFavorites)
            .Where(f => f.GuestId == guestId
                && f.Poi != null
                && f.Poi.IsActive
                && !f.Poi.IsHidden
                && !f.Poi.IsLocked)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync();

        return favorites.Select(f => ToDto(f, lang)).ToList();
    }

    public async Task<FavoriteDto> AddAsync(CreateFavoriteRequest request)
    {
        var guestId = NormalizeGuestId(request.GuestId);
        await EnsurePublicPoiExistsAsync(request.PoiId);

        var existing = await IncludePoiDetails(_db.GuestFavorites)
            .SingleOrDefaultAsync(f => f.GuestId == guestId && f.ZoneId == request.PoiId);

        if (existing is not null)
        {
            return ToDto(existing, "vi");
        }

        var favorite = new GuestFavorite
        {
            Id = Guid.NewGuid(),
            GuestId = guestId,
            ZoneId = request.PoiId,
            CreatedAt = DateTime.UtcNow,
        };

        _db.GuestFavorites.Add(favorite);
        await _db.SaveChangesAsync();

        var created = await IncludePoiDetails(_db.GuestFavorites).SingleAsync(f => f.Id == favorite.Id);
        return ToDto(created, "vi");
    }

    public async Task DeleteByIdAsync(Guid id)
    {
        var favorite = await _db.GuestFavorites.SingleOrDefaultAsync(f => f.Id == id);
        if (favorite is null)
        {
            throw new FavoriteException("Favorite was not found.", StatusCodes.Status404NotFound);
        }

        _db.GuestFavorites.Remove(favorite);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteByGuestAndPoiAsync(string guestId, Guid poiId)
    {
        var normalizedGuestId = NormalizeGuestId(guestId);
        var favorite = await _db.GuestFavorites
            .SingleOrDefaultAsync(f => f.GuestId == normalizedGuestId && f.ZoneId == poiId);

        if (favorite is null)
        {
            throw new FavoriteException("Favorite was not found.", StatusCodes.Status404NotFound);
        }

        _db.GuestFavorites.Remove(favorite);
        await _db.SaveChangesAsync();
    }

    private static IQueryable<GuestFavorite> IncludePoiDetails(IQueryable<GuestFavorite> query)
    {
        return query
            .Include(f => f.Poi)
                .ThenInclude(p => p!.Shop)
            .Include(f => f.Poi)
                .ThenInclude(p => p!.Translations);
    }

    private async Task EnsurePublicPoiExistsAsync(Guid poiId)
    {
        var exists = await _db.Pois.AnyAsync(p => p.Id == poiId && p.IsActive && !p.IsHidden && !p.IsLocked);
        if (!exists)
        {
            throw new FavoriteException("POI was not found.", StatusCodes.Status404NotFound);
        }
    }

    private static FavoriteDto ToDto(GuestFavorite favorite, string lang)
    {
        return new FavoriteDto
        {
            Id = favorite.Id,
            GuestId = favorite.GuestId ?? string.Empty,
            PoiId = favorite.ZoneId ?? Guid.Empty,
            CreatedAt = favorite.CreatedAt,
            Poi = favorite.Poi is null ? null : ToPoiDto(favorite.Poi, lang),
        };
    }

    private static PoiDto ToPoiDto(Poi poi, string lang)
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
            ImageUrl = poi.ImageContent is { Length: > 0 } ? $"/api/pois/{poi.Id}/image?v={poi.ImageUpdatedAt?.Ticks ?? 0}" : poi.ImageUrl,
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
            CreatedAt = poi.CreatedAt,
            UpdatedAt = poi.UpdatedAt,
        };
    }

    private static string NormalizeGuestId(string guestId)
    {
        var normalized = guestId.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new FavoriteException("GuestId is required.");
        }

        return normalized;
    }

    private static string NormalizeLang(string? lang)
    {
        return string.IsNullOrWhiteSpace(lang) ? "vi" : lang.Trim().ToLowerInvariant();
    }
}
