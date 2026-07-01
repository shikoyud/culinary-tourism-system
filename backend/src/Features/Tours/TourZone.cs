public class TourZone
{
    public Guid TourId { get; set; }

    public Guid ZoneId { get; set; }

    public int? OrderIndex { get; set; }

    public Tour? Tour { get; set; }

    public Poi? Poi { get; set; }
}
