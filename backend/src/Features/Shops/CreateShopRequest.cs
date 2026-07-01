using System.ComponentModel.DataAnnotations;

public class CreateShopRequest
{
    [Required]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    public string? Address { get; set; }

    public string? PhoneNumber { get; set; }

    public string? ImageUrl { get; set; }
}
