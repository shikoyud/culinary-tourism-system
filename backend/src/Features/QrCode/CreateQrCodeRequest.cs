using System.ComponentModel.DataAnnotations;

public class CreateQrCodeRequest
{
    [Required]
    public string TargetType { get; set; } = string.Empty;

    [Required]
    public Guid TargetId { get; set; }

    public string? Label { get; set; }

    public DateTime? ExpiresAt { get; set; }

    [Range(1, int.MaxValue)]
    public int? MaxUses { get; set; }
}
