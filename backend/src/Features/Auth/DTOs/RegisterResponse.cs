public class RegisterResponse
{
  public bool Success { get; set; }

  public string Message { get; set; } = string.Empty;

  public Guid UserId { get; set; }

  public string Username { get; set; } = string.Empty;

  public string Email { get; set; } = string.Empty;

  public string Role { get; set; } = string.Empty;

  public bool IsActive { get; set; }
}
