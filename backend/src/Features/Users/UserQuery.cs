public class UserQuery
{
    public int? Role { get; set; }

    public bool? IsActive { get; set; }

    public string? Keyword { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
