public class GuestFavorite
{
    public Guid Id { get; set; }

    public string? GuestId { get; set; }

    public Guid? ZoneId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Poi? Poi { get; set; }
}
