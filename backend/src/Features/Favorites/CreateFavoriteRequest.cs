using System.ComponentModel.DataAnnotations;

public class CreateFavoriteRequest
{
    [Required]
    public string GuestId { get; set; } = string.Empty;

    [Required]
    public Guid PoiId { get; set; }
}
