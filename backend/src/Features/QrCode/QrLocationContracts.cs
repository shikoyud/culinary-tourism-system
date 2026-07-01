using System.ComponentModel.DataAnnotations;

public class QrLocationSampleRequest
{
    [Required]
    public string TrackingToken { get; set; } = string.Empty;

    [Range(-90, 90)]
    public decimal Latitude { get; set; }

    [Range(-180, 180)]
    public decimal Longitude { get; set; }

    [Range(0, 10000)]
    public double AccuracyMeters { get; set; }

    public DateTime ClientRecordedAt { get; set; }
}

public class QrLocationStatusRequest
{
    [Required]
    public string TrackingToken { get; set; } = string.Empty;

    [Required]
    public string Status { get; set; } = string.Empty;
}

public class QrLocationSampleResponse
{
    public bool Accepted { get; set; }
    public DateTime? NextAcceptedAt { get; set; }
    public int NewPoiVisits { get; set; }
    public string Status { get; set; } = string.Empty;
}
