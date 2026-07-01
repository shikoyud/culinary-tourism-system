public class ReviewDto
{
    public Guid Id { get; set; }

    public string GuestId { get; set; } = string.Empty;

    public Guid PoiId { get; set; }

    public string? PoiName { get; set; }

    public int Rating { get; set; }

    public string? Comment { get; set; }

    public bool IsApproved { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
