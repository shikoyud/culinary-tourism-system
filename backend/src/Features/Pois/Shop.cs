public class Shop
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Address { get; set; }

    public string? PhoneNumber { get; set; }

    public string? ImageUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Poi> Pois { get; set; } = new List<Poi>();

    public ICollection<UserShop> UserShops { get; set; } = new List<UserShop>();
}
