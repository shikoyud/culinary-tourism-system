public class FavoriteDto
{
    public Guid Id { get; set; }

    public string GuestId { get; set; } = string.Empty;

    public Guid PoiId { get; set; }

    public DateTime CreatedAt { get; set; }

    public PoiDto? Poi { get; set; }
}
