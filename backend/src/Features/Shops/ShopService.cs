using Microsoft.EntityFrameworkCore;

public class ShopService : IShopService
{
    private readonly AppDbContext _db;

    public ShopService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResponse<ShopDto>> GetPublicAsync(ShopQuery query, string? lang)
    {
        var shops = BuildQuery(query);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await shops.CountAsync();
        var items = await IncludeDetails(shops)
            .OrderBy(s => s.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResponse<ShopDto>
        {
            Items = items.Select(s => ToDto(s, includePois: query.IncludePois, lang)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    public async Task<ShopDto> GetByIdAsync(Guid id, string? lang)
    {
        var shop = await IncludeDetails(_db.Shops).SingleOrDefaultAsync(s => s.Id == id);
        if (shop is null)
        {
            throw new ShopException("Shop was not found.", StatusCodes.Status404NotFound);
        }

        return ToDto(shop, includePois: true, lang);
    }

    public async Task<PagedResponse<ShopDto>> GetMyAsync(AuthUserResponse user, ShopQuery query)
    {
        EnsureVendorOrAdmin(user);

        var shops = BuildQuery(query);
        if (!IsAdmin(user))
        {
            shops = shops.Where(s => s.UserShops.Any(us => us.UserId == user.Id));
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await shops.CountAsync();
        var items = await IncludeDetails(shops)
            .OrderBy(s => s.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResponse<ShopDto>
        {
            Items = items.Select(s => ToDto(s, includePois: query.IncludePois, query: null)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    public async Task<ShopDto> CreateAsync(CreateShopRequest request)
    {
        var name = NormalizeRequired(request.Name, "Shop name is required.");
        var shop = new Shop
        {
            Id = Guid.NewGuid(),
            Name = name,
            Address = request.Address,
            PhoneNumber = request.PhoneNumber,
            ImageUrl = request.ImageUrl,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Shops.Add(shop);
        await _db.SaveChangesAsync();

        return await GetByIdAsync(shop.Id, null);
    }

    public async Task<ShopDto> UpdateAsync(Guid id, UpdateShopRequest request, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);

        var shop = await _db.Shops.SingleOrDefaultAsync(s => s.Id == id);
        if (shop is null)
        {
            throw new ShopException("Shop was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManageShopAsync(id, user);

        if (request.Name is not null)
        {
            shop.Name = NormalizeRequired(request.Name, "Shop name is required.");
        }

        if (request.Address is not null) shop.Address = request.Address;
        if (request.PhoneNumber is not null) shop.PhoneNumber = request.PhoneNumber;
        if (request.ImageUrl is not null) shop.ImageUrl = request.ImageUrl;

        await _db.SaveChangesAsync();
        return await GetByIdAsync(shop.Id, null);
    }

    public async Task DeleteAsync(Guid id)
    {
        var shop = await _db.Shops.SingleOrDefaultAsync(s => s.Id == id);
        if (shop is null)
        {
            throw new ShopException("Shop was not found.", StatusCodes.Status404NotFound);
        }

        var hasPois = await _db.Pois.AnyAsync(p => p.ShopId == id);
        if (hasPois)
        {
            throw new ShopException(
                "Shop has POIs and cannot be deleted. Move or delete those POIs first.",
                StatusCodes.Status409Conflict);
        }

        _db.UserShops.RemoveRange(_db.UserShops.Where(us => us.ShopId == id));
        _db.Shops.Remove(shop);
        await _db.SaveChangesAsync();
    }

    private IQueryable<Shop> BuildQuery(ShopQuery query)
    {
        var shops = _db.Shops.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLower();
            shops = shops.Where(s =>
                s.Name.ToLower().Contains(keyword)
                || (s.Address != null && s.Address.ToLower().Contains(keyword))
                || (s.PhoneNumber != null && s.PhoneNumber.ToLower().Contains(keyword)));
        }

        return shops;
    }

    private static IQueryable<Shop> IncludeDetails(IQueryable<Shop> shops)
    {
        return shops
            .Include(s => s.Pois)
                .ThenInclude(p => p.Translations)
            .Include(s => s.UserShops);
    }

    private async Task EnsureShopExistsAsync(Guid shopId)
    {
        var exists = await _db.Shops.AnyAsync(s => s.Id == shopId);
        if (!exists)
        {
            throw new ShopException("Shop was not found.", StatusCodes.Status404NotFound);
        }
    }

    private async Task EnsureCanManageShopAsync(Guid shopId, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);
        await EnsureShopExistsAsync(shopId);

        if (IsAdmin(user))
        {
            return;
        }

        var ownsShop = await _db.UserShops.AnyAsync(us => us.UserId == user.Id && us.ShopId == shopId);
        if (!ownsShop)
        {
            throw new ShopException("You can only manage your own shops.", StatusCodes.Status403Forbidden);
        }
    }

    private static ShopDto ToDto(Shop shop, bool includePois, string? query)
    {
        return new ShopDto
        {
            Id = shop.Id,
            Name = shop.Name,
            Address = shop.Address,
            PhoneNumber = shop.PhoneNumber,
            ImageUrl = shop.ImageUrl,
            CreatedAt = shop.CreatedAt,
            PoiCount = shop.Pois.Count(p => p.IsActive && !p.IsHidden && !p.IsLocked),
            Pois = includePois
                ? shop.Pois
                    .Where(p => p.IsActive && !p.IsHidden && !p.IsLocked)
                    .OrderBy(p => p.OrderIndex ?? int.MaxValue)
                    .ThenBy(p => p.Name)
                    .Select(p => ToPoiDto(p, query))
                    .ToList()
                : new List<PoiDto>(),
        };
    }

    private static PoiDto ToPoiDto(Poi poi, string? lang)
    {
        var normalizedLang = string.IsNullOrWhiteSpace(lang) ? "vi" : lang.Trim().ToLowerInvariant();
        var translation = poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, normalizedLang, StringComparison.OrdinalIgnoreCase))
            ?? poi.Translations.FirstOrDefault();

        return new PoiDto
        {
            Id = poi.Id,
            ShopId = poi.ShopId,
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

    private static void EnsureVendorOrAdmin(AuthUserResponse user)
    {
        if (user.Role is not (0 or 1))
        {
            throw new ShopException("Vendor or Admin role is required.", StatusCodes.Status403Forbidden);
        }
    }

    private static bool IsAdmin(AuthUserResponse user) => user.Role == 0;

    private static string NormalizeRequired(string value, string message)
    {
        var normalized = value.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ShopException(message);
        }

        return normalized;
    }

}
