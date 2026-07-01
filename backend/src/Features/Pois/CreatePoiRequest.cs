using System.ComponentModel.DataAnnotations;

public class CreatePoiRequest
{
    [Required]
    public Guid ShopId { get; set; }

    [Required]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string DescriptionVi { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    [Range(-90, 90)]
    public decimal Latitude { get; set; }

    [Range(-180, 180)]
    public decimal Longitude { get; set; }

    [Range(0, int.MaxValue)]
    public int? Radius { get; set; }

    public int? OrderIndex { get; set; }

    public int? ZoneType { get; set; }

    public bool IsMain { get; set; }

    public int? ActiveTime { get; set; }

    public bool? IsActive { get; set; }

    public List<PoiHourRequest> Hours { get; set; } = new();
}
