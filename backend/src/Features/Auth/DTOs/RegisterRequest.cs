using System.ComponentModel.DataAnnotations;

public class RegisterRequest
{
  [Required]
  [MinLength(3)]
  [MaxLength(100)]
  public string Username { get; set; } = string.Empty;

  [Required]
  [MaxLength(200)]
  public string FullName { get; set; } = string.Empty;

  [Required]
  [EmailAddress]
  [MaxLength(320)]
  public string Email { get; set; } = string.Empty;

  [Required]
  [MinLength(8)]
  public string Password { get; set; } = string.Empty;
}
