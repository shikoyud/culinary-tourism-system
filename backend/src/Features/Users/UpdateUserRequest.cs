using System.ComponentModel.DataAnnotations;

public class UpdateUserRequest
{
    [MinLength(3)]
    [MaxLength(100)]
    public string? Username { get; set; }

    [MaxLength(200)]
    public string? FullName { get; set; }

    [EmailAddress]
    [MaxLength(320)]
    public string? Email { get; set; }

    [MinLength(8)]
    public string? Password { get; set; }

    [Range(0, 1)]
    public int? Role { get; set; }

    public bool? IsActive { get; set; }
}
