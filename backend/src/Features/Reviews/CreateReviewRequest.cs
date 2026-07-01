using System.ComponentModel.DataAnnotations;

public class CreateReviewRequest
{
    [Required]
    public string GuestId { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; }

    public string? Comment { get; set; }
}
