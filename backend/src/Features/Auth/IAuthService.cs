public interface IAuthService
{
  Task<RegisterResponse> RegisterAsync(RegisterRequest request);
  Task<LoginResponse> LoginAsync(LoginRequest request);
  Task<AuthUserResponse> GetCurrentUserAsync(string accessToken);
  Task<LoginResponse> RefreshAsync(string refreshToken);
}
