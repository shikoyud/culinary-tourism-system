using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;

    private const string AccessTokenType = "access";
    private const string RefreshTokenType = "refresh";

    public AuthService(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var username = request.Username.Trim();
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Username == username);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new AuthException("Invalid username or password.");
        }

        if (!user.IsActive)
        {
            throw new AuthException("Account is inactive or waiting for admin approval.");
        }

        return CreateLoginResponse(user);
    }

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();

        var exists = await _db.Users.AnyAsync(u => u.Username == username || u.Email == email);
        if (exists)
        {
            throw new AuthException("Username or email already exists.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = 1,
            IsActive = false,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Users.Add(user);

        await _db.SaveChangesAsync();

        return new RegisterResponse
        {
            Success = true,
            Message = "Registration successful. Account is waiting for admin approval.",
            UserId = user.Id,
            Username = user.Username,
            Email = user.Email,
            Role = GetRoleName(user.Role),
            IsActive = user.IsActive,
        };
    }

    public async Task<AuthUserResponse> GetCurrentUserAsync(string accessToken)
    {
        var token = ValidateToken(accessToken, AccessTokenType);
        var user = await GetActiveUserAsync(token.UserId);

        return ToAuthUserResponse(user);
    }

    public async Task<LoginResponse> RefreshAsync(string refreshToken)
    {
        var token = ValidateToken(refreshToken, RefreshTokenType);
        var user = await GetActiveUserAsync(token.UserId);

        return CreateLoginResponse(user);
    }

    private async Task<User> GetActiveUserAsync(Guid userId)
    {
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            throw new AuthException("User no longer exists.");
        }

        if (!user.IsActive)
        {
            throw new AuthException("Account is inactive.");
        }

        return user;
    }

    private LoginResponse CreateLoginResponse(User user)
    {
        var accessExpiresAt = DateTime.UtcNow.AddMinutes(GetIntSetting("Jwt:AccessTokenMinutes", 30));
        var refreshExpiresAt = DateTime.UtcNow.AddDays(GetIntSetting("Jwt:RefreshTokenDays", 7));

        return new LoginResponse
        {
            AccessToken = CreateToken(user, AccessTokenType, accessExpiresAt),
            RefreshToken = CreateToken(user, RefreshTokenType, refreshExpiresAt),
            AccessTokenExpiresAt = accessExpiresAt,
            RefreshTokenExpiresAt = refreshExpiresAt,
            Username = user.Username,
            Role = GetRoleName(user.Role),
        };
    }

    private string CreateToken(User user, string tokenType, DateTime expiresAt)
    {
        var header = new Dictionary<string, object>
        {
            ["alg"] = "HS256",
            ["typ"] = "JWT",
        };

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["username"] = user.Username,
            ["email"] = user.Email,
            ["role"] = user.Role,
            ["roleName"] = GetRoleName(user.Role),
            ["tokenType"] = tokenType,
            ["iat"] = now,
            ["exp"] = new DateTimeOffset(expiresAt).ToUnixTimeSeconds(),
            ["iss"] = GetStringSetting("Jwt:Issuer", "culinary-tourism-system"),
            ["aud"] = GetStringSetting("Jwt:Audience", "culinary-tourism-system-client"),
        };

        var encodedHeader = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header));
        var encodedPayload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var unsignedToken = $"{encodedHeader}.{encodedPayload}";
        var signature = Sign(unsignedToken);

        return $"{unsignedToken}.{signature}";
    }

    private ValidatedToken ValidateToken(string token, string expectedTokenType)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new AuthException("Missing token.");
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            throw new AuthException("Invalid token.");
        }

        var unsignedToken = $"{parts[0]}.{parts[1]}";
        var expectedSignature = Sign(unsignedToken);
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(parts[2]),
                Encoding.ASCII.GetBytes(expectedSignature)))
        {
            throw new AuthException("Invalid token signature.");
        }

        Dictionary<string, JsonElement>? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Base64UrlDecode(parts[1]));
        }
        catch (Exception)
        {
            throw new AuthException("Invalid token payload.");
        }

        if (payload is null)
        {
            throw new AuthException("Invalid token payload.");
        }

        var tokenType = GetPayloadString(payload, "tokenType");
        if (tokenType != expectedTokenType)
        {
            throw new AuthException("Invalid token type.");
        }

        var issuer = GetPayloadString(payload, "iss");
        var audience = GetPayloadString(payload, "aud");
        if (issuer != GetStringSetting("Jwt:Issuer", "culinary-tourism-system")
            || audience != GetStringSetting("Jwt:Audience", "culinary-tourism-system-client"))
        {
            throw new AuthException("Invalid token issuer or audience.");
        }

        var exp = GetPayloadLong(payload, "exp");
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= exp)
        {
            throw new AuthException("Token has expired.");
        }

        var subject = GetPayloadString(payload, "sub");
        if (!Guid.TryParse(subject, out var userId))
        {
            throw new AuthException("Invalid token subject.");
        }

        return new ValidatedToken(userId);
    }

    private string Sign(string value)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(GetJwtSecret()));
        return Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }

    private string GetJwtSecret()
    {
        var secret = _configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            secret = "development-only-change-this-secret-before-production";
        }

        if (secret.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Secret must be at least 32 characters long.");
        }

        return secret;
    }

    private int GetIntSetting(string key, int fallback)
    {
        var value = _configuration[key];
        return int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;
    }

    private string GetStringSetting(string key, string fallback)
    {
        return string.IsNullOrWhiteSpace(_configuration[key]) ? fallback : _configuration[key]!;
    }

    private static AuthUserResponse ToAuthUserResponse(User user)
    {
        return new AuthUserResponse
        {
            Id = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            RoleName = GetRoleName(user.Role),
            IsActive = user.IsActive,
        };
    }

    private static string GetRoleName(int role)
    {
        return role switch
        {
            0 => "Admin",
            1 => "Vendor",
            _ => "Unknown",
        };
    }

    private static string GetPayloadString(Dictionary<string, JsonElement> payload, string key)
    {
        if (!payload.TryGetValue(key, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new AuthException($"Missing token claim: {key}.");
        }

        return value.GetString() ?? string.Empty;
    }

    private static long GetPayloadLong(Dictionary<string, JsonElement> payload, string key)
    {
        if (!payload.TryGetValue(key, out var value) || !value.TryGetInt64(out var result))
        {
            throw new AuthException($"Missing token claim: {key}.");
        }

        return result;
    }

    private static string Base64UrlEncode(byte[] value)
    {
        return Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        var padding = base64.Length % 4;
        if (padding > 0)
        {
            base64 = base64.PadRight(base64.Length + 4 - padding, '=');
        }

        return Convert.FromBase64String(base64);
    }

    private sealed record ValidatedToken(Guid UserId);
}
