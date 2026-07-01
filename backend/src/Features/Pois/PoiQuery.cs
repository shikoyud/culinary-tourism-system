public class PoiQuery
{
    public string? Keyword { get; set; }

    public int? CategoryId { get; set; }

    public int? ZoneType { get; set; }

    public Guid? ShopId { get; set; }

    public string? Lang { get; set; } = "vi";

    public decimal? Lat { get; set; }

    public decimal? Lng { get; set; }

    public int? Radius { get; set; }

    public string? Sort { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
