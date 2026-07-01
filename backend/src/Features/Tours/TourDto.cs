public class TourDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? LocalizedName { get; set; }

    public string? Description { get; set; }

    public string? Language { get; set; }

    public string? ImageUrl { get; set; }

    public int? Duration { get; set; }

    public int PoiCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public List<TourPoiDto> Pois { get; set; } = new();
}

public class TourPoiDto
{
    public Guid Id { get; set; }

    public int? OrderIndex { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Language { get; set; }

    public string? ImageUrl { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int? Radius { get; set; }

    public int? ZoneType { get; set; }

    public Guid? ShopId { get; set; }

    public string? ShopName { get; set; }
}

public class TourTranslationDto
{
    public Guid Id { get; set; }

    public Guid TourId { get; set; }

    public string Language { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
