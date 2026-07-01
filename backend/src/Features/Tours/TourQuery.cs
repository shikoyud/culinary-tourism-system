public class TourQuery
{
    public string? Keyword { get; set; }

    public string? Lang { get; set; } = "vi";

    public bool IncludePois { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
