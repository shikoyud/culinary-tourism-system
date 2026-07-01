using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly IAuthService _authService;

    public AdminController(IAdminService adminService, IAuthService authService)
    {
        _adminService = adminService;
        _authService = authService;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetDashboardAsync());
    }

    [HttpGet("pending/vendors")]
    public async Task<ActionResult<IReadOnlyList<PendingVendorDto>>> GetPendingVendors()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetPendingVendorsAsync());
    }

    [HttpPatch("vendors/{id:guid}/approve")]
    public async Task<ActionResult<UserDto>> ApproveVendor(Guid id)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _adminService.ApproveVendorAsync(id));
        }
        catch (AdminException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("vendors/{id:guid}/reject")]
    public async Task<ActionResult<UserDto>> RejectVendor(Guid id, AdminRejectRequest? request)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _adminService.RejectVendorAsync(id, request));
        }
        catch (AdminException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("pending/pois")]
    public async Task<ActionResult<IReadOnlyList<PendingPoiDto>>> GetPendingPois()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetPendingPoisAsync());
    }

    [HttpPatch("pois/{id:guid}/approve")]
    public async Task<ActionResult<PoiDto>> ApprovePoi(Guid id)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _adminService.ApprovePoiAsync(id));
        }
        catch (AdminException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("pois/{id:guid}/reject")]
    public async Task<ActionResult<PoiDto>> RejectPoi(Guid id, AdminRejectRequest? request)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _adminService.RejectPoiAsync(id, request));
        }
        catch (AdminException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("pending/audio")]
    public async Task<ActionResult<IReadOnlyList<PendingAudioDto>>> GetPendingAudio()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetPendingAudioAsync());
    }

    [HttpGet("audio")]
    public async Task<ActionResult<IReadOnlyList<PendingAudioDto>>> GetAudio()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetAudioAsync());
    }

    [HttpPost("localization/backfill")]
    public async Task<ActionResult<BackfillLocalizationResultDto>> QueueLocalizationBackfill()
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.QueueLocalizationBackfillAsync(admin));
    }

    [HttpGet("settings")]
    public async Task<ActionResult<IReadOnlyList<AppSettingDto>>> GetSettings()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        return Ok(await _adminService.GetSettingsAsync());
    }

    [HttpPut("settings/{key}")]
    public async Task<ActionResult<AppSettingDto>> UpsertSetting(string key, UpdateAppSettingRequest request)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _adminService.UpsertSettingAsync(key, request));
        }
        catch (AdminException e)
        {
            return ToError(e);
        }
    }

    private async Task<AuthUserResponse?> GetAdminUserAsync()
    {
        var token = GetTokenFromRequest("access_token");
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var user = await _authService.GetCurrentUserAsync(token);
            return user.Role == 0 ? user : null;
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

    private ObjectResult ToError(AdminException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
