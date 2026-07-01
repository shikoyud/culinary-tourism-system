using System.ComponentModel.DataAnnotations;

public class UpdateShopRequest
{
    [MaxLength(300)]
    public string? Name { get; set; }

    public string? Address { get; set; }

    public string? PhoneNumber { get; set; }

    public string? ImageUrl { get; set; }
}
