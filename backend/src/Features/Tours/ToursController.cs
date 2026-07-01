using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ToursController : ControllerBase
{
    private readonly ITourService _tourService;
    private readonly IAuthService _authService;

    public ToursController(ITourService tourService, IAuthService authService)
    {
        _tourService = tourService;
        _authService = authService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<TourDto>>> GetTours([FromQuery] TourQuery query)
    {
        return Ok(await _tourService.GetPublicAsync(query));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TourDto>> GetTour(Guid id, [FromQuery] string? lang)
    {
        try
        {
            return Ok(await _tourService.GetPublicByIdAsync(id, lang));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpPost]
    public async Task<ActionResult<TourDto>> CreateTour(CreateTourRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            var tour = await _tourService.CreateAsync(request);
            return CreatedAtAction(nameof(GetTour), new { id = tour.Id }, tour);
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TourDto>> UpdateTour(Guid id, UpdateTourRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _tourService.UpdateAsync(id, request));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteTour(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _tourService.DeleteAsync(id);
            return NoContent();
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/pois")]
    public async Task<ActionResult<IReadOnlyList<TourPoiDto>>> GetTourPois(Guid id, [FromQuery] string? lang)
    {
        try
        {
            return Ok(await _tourService.GetPoisAsync(id, lang));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/pois")]
    public async Task<ActionResult<IReadOnlyList<TourPoiDto>>> ReplaceTourPois(
        Guid id,
        ReplaceTourPoisRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _tourService.ReplacePoisAsync(id, request));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("{id:guid}/pois/{poiId:guid}")]
    public async Task<ActionResult<IReadOnlyList<TourPoiDto>>> AddTourPoi(
        Guid id,
        Guid poiId,
        TourPoiRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _tourService.AddPoiAsync(id, poiId, request));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}/pois/{poiId:guid}")]
    public async Task<IActionResult> DeleteTourPoi(Guid id, Guid poiId)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _tourService.DeletePoiAsync(id, poiId);
            return NoContent();
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/translations")]
    public async Task<ActionResult<IReadOnlyList<TourTranslationDto>>> GetTranslations(Guid id)
    {
        try
        {
            return Ok(await _tourService.GetTranslationsAsync(id));
        }
        catch (TourException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/translations/{lang}")]
    public async Task<ActionResult<TourTranslationDto>> UpsertTranslation(
        Guid id,
        string lang,
        TourTranslationRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _tourService.UpsertTranslationAsync(id, lang, request));
        }
        catch (TourException e)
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
            await _tourService.DeleteTranslationAsync(id, lang);
            return NoContent();
        }
        catch (TourException e)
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

    private ObjectResult ToError(TourException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
