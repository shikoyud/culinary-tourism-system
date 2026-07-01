using System.ComponentModel.DataAnnotations;

public class ScanQrCodeRequest
{
    [Required]
    public string Token { get; set; } = string.Empty;

    public string? GuestId { get; set; }

    public string? SessionId { get; set; }

    public string? Language { get; set; }

    public string? Referrer { get; set; }

    public Dictionary<string, string?> Metadata { get; set; } = new();
}
