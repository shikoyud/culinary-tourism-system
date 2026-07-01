using System.ComponentModel.DataAnnotations;

public class UpdateReviewRequest
{
    [Range(1, 5)]
    public int? Rating { get; set; }

    public string? Comment { get; set; }

    public bool? IsApproved { get; set; }
}
