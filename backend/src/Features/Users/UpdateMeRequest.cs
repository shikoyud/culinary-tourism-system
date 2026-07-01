using System.ComponentModel.DataAnnotations;

public class UpdateMeRequest
{
    [MaxLength(200)]
    public string? FullName { get; set; }

    [EmailAddress]
    [MaxLength(320)]
    public string? Email { get; set; }

    [MinLength(8)]
    public string? Password { get; set; }
}
