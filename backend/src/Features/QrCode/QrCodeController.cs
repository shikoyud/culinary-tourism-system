using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/qrcode")]
public class QrCodeController : ControllerBase
{
    private readonly IQrCodeService _qrCodeService;
    private readonly IAuthService _authService;

    public QrCodeController(IQrCodeService qrCodeService, IAuthService authService)
    {
        _qrCodeService = qrCodeService;
        _authService = authService;
    }

    [HttpPost]
    public async Task<ActionResult<QrCodeCreatedDto>> CreateQrCode(CreateQrCodeRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            var qr = await _qrCodeService.CreateAsync(request);
            return CreatedAtAction(nameof(GetQrCode), new { id = qr.Id }, qr);
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<QrCodeDto>>> GetQrCodes([FromQuery] QrCodeQuery query)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _qrCodeService.GetAsync(query));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QrCodeDto>> GetQrCode(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _qrCodeService.GetByIdAsync(id));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("scan")]
    public async Task<ActionResult<QrScanResponse>> ScanQrCode(ScanQrCodeRequest request)
    {
        try
        {
            return Ok(await _qrCodeService.ScanAsync(request));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("location")]
    public async Task<ActionResult<QrLocationSampleResponse>> RecordLocation(QrLocationSampleRequest request)
    {
        try
        {
            return Ok(await _qrCodeService.RecordLocationAsync(request));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("location/status")]
    public async Task<IActionResult> UpdateLocationStatus(QrLocationStatusRequest request)
    {
        try
        {
            await _qrCodeService.UpdateLocationStatusAsync(request);
            return NoContent();
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<QrCodeDto>> ActivateQrCode(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _qrCodeService.SetActiveAsync(id, true));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<QrCodeDto>> DeactivateQrCode(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _qrCodeService.SetActiveAsync(id, false));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("{id:guid}/regenerate")]
    public async Task<ActionResult<QrCodeCreatedDto>> RegenerateQrCode(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _qrCodeService.RegenerateAsync(id));
        }
        catch (QrCodeException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteQrCode(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _qrCodeService.DeleteAsync(id);
            return NoContent();
        }
        catch (QrCodeException e)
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

    private ObjectResult ToError(QrCodeException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
