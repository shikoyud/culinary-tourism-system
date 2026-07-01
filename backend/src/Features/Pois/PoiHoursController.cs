using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/poi-hours")]
public class PoiHoursController : ControllerBase
{
    private readonly IPoiService _poiService;
    private readonly IAuthService _authService;

    public PoiHoursController(IPoiService poiService, IAuthService authService)
    {
        _poiService = poiService;
        _authService = authService;
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PoiHourDto>> Update(Guid id, PoiHourRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            return Ok(await _poiService.UpdateHourAsync(id, request, user));
        }
        catch (PoiException e)
        {
            return StatusCode(e.StatusCode, new { error = e.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            await _poiService.DeleteHourAsync(id, user);
            return NoContent();
        }
        catch (PoiException e)
        {
            return StatusCode(e.StatusCode, new { error = e.Message });
        }
    }

    private async Task<AuthUserResponse?> GetCurrentUserAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authorization["Bearer ".Length..].Trim()
            : Request.Cookies.TryGetValue("access_token", out var cookie) ? cookie : null;
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            return await _authService.GetCurrentUserAsync(token);
        }
        catch (AuthException)
        {
            return null;
        }
    }
}
