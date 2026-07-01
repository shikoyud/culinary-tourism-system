using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ShopsController : ControllerBase
{
    private readonly IShopService _shopService;
    private readonly IAuthService _authService;

    public ShopsController(IShopService shopService, IAuthService authService)
    {
        _shopService = shopService;
        _authService = authService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<ShopDto>>> GetShops(
        [FromQuery] ShopQuery query,
        [FromQuery] string? lang)
    {
        return Ok(await _shopService.GetPublicAsync(query, lang));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShopDto>> GetShop(Guid id, [FromQuery] string? lang)
    {
        try
        {
            return Ok(await _shopService.GetByIdAsync(id, lang));
        }
        catch (ShopException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("my")]
    public async Task<ActionResult<PagedResponse<ShopDto>>> GetMyShops([FromQuery] ShopQuery query)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _shopService.GetMyAsync(user, query));
        }
        catch (ShopException e)
        {
            return ToError(e);
        }
    }

    [HttpPost]
    public async Task<ActionResult<ShopDto>> CreateShop(CreateShopRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            var shop = await _shopService.CreateAsync(request);
            return CreatedAtAction(nameof(GetShop), new { id = shop.Id }, shop);
        }
        catch (ShopException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ShopDto>> UpdateShop(Guid id, UpdateShopRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _shopService.UpdateAsync(id, request, user));
        }
        catch (ShopException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteShop(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _shopService.DeleteAsync(id);
            return NoContent();
        }
        catch (ShopException e)
        {
            return ToError(e);
        }
    }

    private async Task<AuthUserResponse?> GetAdminUserAsync()
    {
        var user = await GetCurrentUserAsync();
        return user?.Role == 0 ? user : null;
    }

    private async Task<AuthUserResponse?> GetCurrentUserAsync()
    {
        var token = GetTokenFromRequest("access_token");
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            return await _authService.GetCurrentUserAsync(token);
        }
        catch (AuthException)
        {
            return null;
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

    private ObjectResult ToError(ShopException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
