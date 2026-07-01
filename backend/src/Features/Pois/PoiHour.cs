public class PoiHour
{
    public Guid Id { get; set; }

    public Guid PoiId { get; set; }

    public int DayOfWeek { get; set; }

    public TimeOnly OpenTime { get; set; }

    public TimeOnly CloseTime { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Poi? Poi { get; set; }
}
