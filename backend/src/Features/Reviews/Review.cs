public class Review
{
    public Guid Id { get; set; }

    public string? GuestId { get; set; }

    public Guid? ZoneId { get; set; }

    public int? Rating { get; set; }

    public string? Comment { get; set; }

    public bool IsApproved { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public Poi? Poi { get; set; }
}
