using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AudioController : ControllerBase
{
    private readonly IAudioService _audioService;
    private readonly IAuthService _authService;

    public AudioController(IAudioService audioService, IAuthService authService)
    {
        _audioService = audioService;
        _authService = authService;
    }

    [HttpGet("languages")]
    public async Task<ActionResult<IReadOnlyList<AudioLanguageDto>>> GetLanguages()
    {
        return Ok(await _audioService.GetLanguagesAsync());
    }

    [HttpGet("/api/pois/{poiId:guid}/audio")]
    public async Task<ActionResult<IReadOnlyList<NarrationDto>>> GetPoiAudio(Guid poiId, [FromQuery] string? lang)
    {
        try
        {
            return Ok(await _audioService.GetPublicPoiAudioAsync(poiId, lang));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NarrationDto>> GetAudio(Guid id)
    {
        try
        {
            return Ok(await _audioService.GetPublicAudioAsync(id));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> GetAudioFile(Guid id)
    {
        try
        {
            var audio = await _audioService.GetPublicAudioFileAsync(id);
            return File(audio.Content, audio.ContentType, audio.FileName, enableRangeProcessing: true);
        }
        catch (AudioException e) when (e.StatusCode == StatusCodes.Status307TemporaryRedirect)
        {
            return Redirect(e.Message);
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("/api/pois/{poiId:guid}/audio")]
    public async Task<ActionResult<NarrationDto>> CreatePoiAudio(Guid poiId, CreateNarrationRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            var narration = await _audioService.CreatePoiAudioAsync(poiId, request, user);
            return CreatedAtAction(nameof(GetAudio), new { id = narration.Id }, narration);
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<NarrationDto>> UpdateAudio(Guid id, UpdateNarrationRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _audioService.UpdateAudioAsync(id, request, user));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAudio(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _audioService.DeleteAudioAsync(id);
            return NoContent();
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("{id:guid}/generate")]
    public async Task<ActionResult<QueueLocalizationResultDto>> GenerateAudio(Guid id, QueueLocalizationRequest? request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _audioService.QueueNarrationGenerationAsync(id, admin, request?.ForceManualOverride ?? true));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/approve")]
    public async Task<ActionResult<NarrationDto>> ApproveAudio(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _audioService.ApproveAsync(id, admin));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/reject")]
    public async Task<ActionResult<NarrationDto>> RejectAudio(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _audioService.RejectAsync(id, admin));
        }
        catch (AudioException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("pack-manifest")]
    public async Task<ActionResult<AudioPackManifestDto>> GetPackManifest([FromQuery] string? lang)
    {
        return Ok(await _audioService.GetPackManifestAsync(lang));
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

    private ObjectResult ToError(AudioException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
