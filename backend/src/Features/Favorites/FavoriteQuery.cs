using System.ComponentModel.DataAnnotations;

public class FavoriteQuery
{
    [Required]
    public string GuestId { get; set; } = string.Empty;

    public string? Lang { get; set; } = "vi";
}
