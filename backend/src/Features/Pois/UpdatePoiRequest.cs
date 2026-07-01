using System.ComponentModel.DataAnnotations;

public class UpdatePoiRequest
{
    public Guid? ShopId { get; set; }

    [MaxLength(300)]
    public string? Name { get; set; }

    public string? DescriptionVi { get; set; }

    public string? ImageUrl { get; set; }

    [Range(-90, 90)]
    public decimal? Latitude { get; set; }

    [Range(-180, 180)]
    public decimal? Longitude { get; set; }

    [Range(0, int.MaxValue)]
    public int? Radius { get; set; }

    public int? OrderIndex { get; set; }

    public int? ZoneType { get; set; }

    public bool? IsActive { get; set; }

    public bool? IsMain { get; set; }

    public bool? IsLocked { get; set; }

    public bool? IsHidden { get; set; }

    public string? LockReason { get; set; }

    public int? ActiveTime { get; set; }
}
