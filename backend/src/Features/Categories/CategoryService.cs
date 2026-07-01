using Microsoft.EntityFrameworkCore;

public class CategoryService : ICategoryService
{
    private static readonly IReadOnlyList<Category> DefaultCategories = new List<Category>
    {
        new() { Id = 0, Name = "Street Food", Icon = "utensils", Description = "Small street-side food stops and casual vendors." },
        new() { Id = 1, Name = "Seafood", Icon = "fish", Description = "Seafood restaurants and seafood-focused food stops." },
        new() { Id = 2, Name = "Noodles", Icon = "soup", Description = "Noodle dishes, soups, and related specialties." },
        new() { Id = 3, Name = "Rice Dishes", Icon = "bowl", Description = "Rice plates, rice bowls, and rice-based specialties." },
        new() { Id = 4, Name = "Desserts", Icon = "ice-cream", Description = "Sweets, desserts, and after-meal snacks." },
        new() { Id = 5, Name = "Drinks", Icon = "cup-soda", Description = "Juice, tea, drinks, and refreshment stops." },
        new() { Id = 6, Name = "Cafe", Icon = "coffee", Description = "Coffee shops and cafe stops." },
        new() { Id = 7, Name = "Restaurant", Icon = "store", Description = "Full-service restaurants and larger venues." },
        new() { Id = 8, Name = "Market", Icon = "shopping-bag", Description = "Markets and food shopping areas." },
        new() { Id = 9, Name = "Cultural Stop", Icon = "map-pin", Description = "Landmarks or context stops in a culinary tour." },
    };

    private readonly AppDbContext _db;

    public CategoryService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync()
    {
        var counts = await GetActivePoiCountsAsync();
        var categories = DefaultCategories
            .Select(category => ToDto(category, counts))
            .ToList();

        foreach (var zoneType in counts.Keys.Where(id => categories.All(c => c.Id != id)).OrderBy(id => id))
        {
            categories.Add(new CategoryDto
            {
                Id = zoneType,
                Name = $"Category {zoneType}",
                Icon = "map-pin",
                Description = "Category discovered from existing POI data.",
                ActivePoiCount = counts[zoneType],
            });
        }

        return categories.OrderBy(c => c.Id).ToList();
    }

    public async Task<CategoryDto> GetByIdAsync(int id)
    {
        var counts = await GetActivePoiCountsAsync();
        var category = DefaultCategories.FirstOrDefault(c => c.Id == id);
        if (category is not null)
        {
            return ToDto(category, counts);
        }

        if (counts.TryGetValue(id, out var count))
        {
            return new CategoryDto
            {
                Id = id,
                Name = $"Category {id}",
                Icon = "map-pin",
                Description = "Category discovered from existing POI data.",
                ActivePoiCount = count,
            };
        }

        throw new CategoryException("Category was not found.", StatusCodes.Status404NotFound);
    }

    private async Task<Dictionary<int, int>> GetActivePoiCountsAsync()
    {
        return await _db.Pois
            .Where(p => p.ZoneType != null && p.IsActive && !p.IsHidden && !p.IsLocked)
            .GroupBy(p => p.ZoneType!.Value)
            .Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Id, row => row.Count);
    }

    private static CategoryDto ToDto(Category category, IReadOnlyDictionary<int, int> counts)
    {
        return new CategoryDto
        {
            Id = category.Id,
            Name = category.Name,
            Icon = category.Icon,
            Description = category.Description,
            ActivePoiCount = counts.TryGetValue(category.Id, out var count) ? count : 0,
        };
    }
}
