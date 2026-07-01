using Microsoft.AspNetCore.Mvc;
namespace Auth.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok("pong");
    }

    [HttpPost("register")]  
    public async Task<ActionResult<RegisterResponse>> Register(RegisterRequest request)
    {
        try
        {
            var result = await _authService.RegisterAsync(request);
            return CreatedAtAction(nameof(Me), result);
        }
        catch (AuthException e)
        {
            return Conflict(new { error = e.Message });
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        try
        {
            var result = await _authService.LoginAsync(request);
            SetAuthCookies(result);

            return Ok(result);
        }
        catch (AuthException e)
        {
            return Unauthorized(new { error = e.Message });
        }
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("access_token");
        Response.Cookies.Delete("refresh_token");

        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<AuthUserResponse>> Me()
    {
        var token = GetTokenFromRequest("access_token");
        if (string.IsNullOrWhiteSpace(token))
        {
            return Unauthorized(new { error = "Missing access token." });
        }

        try
        {
            var user = await _authService.GetCurrentUserAsync(token);
            return Ok(user);
        }
        catch (AuthException e)
        {
            return Unauthorized(new { error = e.Message });
        }
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshRequest? request)
    {
        var token = !string.IsNullOrWhiteSpace(request?.RefreshToken)
            ? request.RefreshToken
            : GetTokenFromRequest("refresh_token");

        if (string.IsNullOrWhiteSpace(token))
        {
            return Unauthorized(new { error = "Missing refresh token." });
        }

        try
        {
            var result = await _authService.RefreshAsync(token);
            SetAuthCookies(result);

            return Ok(result);
        }
        catch (AuthException e)
        {
            return Unauthorized(new { error = e.Message });
        }
    }

    private string? GetTokenFromRequest(string cookieName)
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authorization["Bearer ".Length..].Trim();
        }

        return Request.Cookies.TryGetValue(cookieName, out var token) ? token : null;
    }

    private void SetAuthCookies(LoginResponse response)
    {
        Response.Cookies.Append("access_token", response.AccessToken, CreateCookieOptions(response.AccessTokenExpiresAt));
        Response.Cookies.Append("refresh_token", response.RefreshToken, CreateCookieOptions(response.RefreshTokenExpiresAt));
    }

    private CookieOptions CreateCookieOptions(DateTime expiresAt)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt,
        };
    }
}
