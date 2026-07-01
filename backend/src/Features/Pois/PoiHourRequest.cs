using System.ComponentModel.DataAnnotations;

public class PoiHourRequest
{
    [Range(0, 6)]
    public int DayOfWeek { get; set; }

    public TimeOnly OpenTime { get; set; }

    public TimeOnly CloseTime { get; set; }
}

public class ReplacePoiHoursRequest
{
    public List<PoiHourRequest> Hours { get; set; } = new();
}
