using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class PoisController : ControllerBase
{
    private readonly IPoiService _poiService;
    private readonly IAuthService _authService;

    public PoisController(IPoiService poiService, IAuthService authService)
    {
        _poiService = poiService;
        _authService = authService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<PoiDto>>> GetPois([FromQuery] PoiQuery query)
    {
        return Ok(await _poiService.GetPublicAsync(query));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PoiDto>> GetPoi(Guid id, [FromQuery] string? lang)
    {
        try
        {
            return Ok(await _poiService.GetPublicByIdAsync(id, lang));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/image")]
    public async Task<IActionResult> GetImage(Guid id)
    {
        try
        {
            var image = await _poiService.GetImageAsync(id);
            if (image.UpdatedAt is not null)
            {
                Response.Headers.LastModified = image.UpdatedAt.Value.ToUniversalTime().ToString("R");
                Response.Headers.CacheControl = "public,max-age=86400";
            }
            return File(image.Content, image.ContentType);
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/image")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<PoiDto>> UploadImage(Guid id, IFormFile file)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            return Ok(await _poiService.UploadImageAsync(id, file, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}/image")]
    public async Task<ActionResult<PoiDto>> DeleteImage(Guid id)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            return Ok(await _poiService.DeleteImageAsync(id, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/hours")]
    public async Task<ActionResult<IReadOnlyList<PoiHourDto>>> GetHours(Guid id)
    {
        try
        {
            return Ok(await _poiService.GetHoursAsync(id));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/hours")]
    public async Task<ActionResult<IReadOnlyList<PoiHourDto>>> ReplaceHours(Guid id, ReplacePoiHoursRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            return Ok(await _poiService.ReplaceHoursAsync(id, request, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("{id:guid}/hours")]
    public async Task<ActionResult<PoiHourDto>> AddHour(Guid id, PoiHourRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized(new { error = "Missing or invalid access token." });

        try
        {
            return Ok(await _poiService.AddHourAsync(id, request, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("my")]
    public async Task<ActionResult<PagedResponse<PoiDto>>> GetMyPois([FromQuery] PoiQuery query)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _poiService.GetMyAsync(user, query));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPost]
    public async Task<ActionResult<PoiDto>> CreatePoi(CreatePoiRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            var poi = await _poiService.CreateAsync(request, user);
            return CreatedAtAction(nameof(GetPoi), new { id = poi.Id }, poi);
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PoiDto>> UpdatePoi(Guid id, UpdatePoiRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _poiService.UpdateAsync(id, request, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeletePoi(Guid id)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            await _poiService.DeleteAsync(id, user);
            return NoContent();
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("{id:guid}/generate-localization")]
    public async Task<ActionResult<QueueLocalizationResultDto>> QueueLocalization(Guid id, QueueLocalizationRequest? request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _poiService.QueueLocalizationAsync(id, user, request?.ForceManualOverride ?? true));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<PoiDto>> ActivatePoi(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetActiveAsync(id, true));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<PoiDto>> DeactivatePoi(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetActiveAsync(id, false));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/lock")]
    public async Task<ActionResult<PoiDto>> LockPoi(Guid id, PoiStateRequest? request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetLockedAsync(id, true, request?.Reason));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/unlock")]
    public async Task<ActionResult<PoiDto>> UnlockPoi(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetLockedAsync(id, false, null));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/hide")]
    public async Task<ActionResult<PoiDto>> HidePoi(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetHiddenAsync(id, true));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/show")]
    public async Task<ActionResult<PoiDto>> ShowPoi(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _poiService.SetHiddenAsync(id, false));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/translations")]
    public async Task<ActionResult<IReadOnlyList<PoiTranslationDto>>> GetTranslations(Guid id)
    {
        var user = await GetCurrentUserAsync();
        var includeNonPublic = user?.Role == 0;

        try
        {
            return Ok(await _poiService.GetTranslationsAsync(id, includeNonPublic));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/translations/{lang}")]
    public async Task<ActionResult<PoiTranslationDto>> GetTranslation(Guid id, string lang)
    {
        try
        {
            return Ok(await _poiService.GetTranslationAsync(id, lang));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/translations/{lang}")]
    public async Task<ActionResult<PoiTranslationDto>> UpsertTranslation(
        Guid id,
        string lang,
        PoiTranslationRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _poiService.UpsertTranslationAsync(id, lang, request, user));
        }
        catch (PoiException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}/translations/{lang}")]
    public async Task<IActionResult> DeleteTranslation(Guid id, string lang)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _poiService.DeleteTranslationAsync(id, lang);
            return NoContent();
        }
        catch (PoiException e)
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

    private ObjectResult ToError(PoiException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
