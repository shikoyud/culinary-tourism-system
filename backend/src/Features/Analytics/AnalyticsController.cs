using System.Text;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analyticsService;
    private readonly IAuthService _authService;

    public AnalyticsController(IAnalyticsService analyticsService, IAuthService authService)
    {
        _analyticsService = analyticsService;
        _authService = authService;
    }

    [HttpPost("events")]
    public async Task<ActionResult<AnalyticsCollectResponse>> CollectEvents(AnalyticsEventBatchRequest request)
    {
        return Accepted(await _analyticsService.CollectAsync(request));
    }

    [HttpGet("overview")]
    public async Task<ActionResult<AnalyticsOverviewDto>> GetOverview()
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetOverviewAsync());
    }

    [HttpGet("traffic")]
    public async Task<ActionResult<IReadOnlyList<AnalyticsTrafficPointDto>>> GetTraffic([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        try
        {
            return Ok(await _analyticsService.GetTrafficAsync(query));
        }
        catch (AnalyticsException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("pois")]
    public async Task<ActionResult<IReadOnlyList<PoiAnalyticsDto>>> GetPoiAnalytics([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetPoiAnalyticsAsync(query));
    }

    [HttpGet("poi-listens")]
    public async Task<ActionResult<IReadOnlyList<PoiListenAnalyticsDto>>> GetPoiListenAnalytics([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetPoiListenAnalyticsAsync(query));
    }

    [HttpGet("shops/{shopId:guid}")]
    public async Task<ActionResult<ShopAnalyticsDto>> GetShopAnalytics(Guid shopId)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _analyticsService.GetShopAnalyticsAsync(shopId, user));
        }
        catch (AnalyticsException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("heatmap")]
    public async Task<ActionResult<IReadOnlyList<HeatmapPointDto>>> GetHeatmap([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetHeatmapAsync(query));
    }

    [HttpGet("qr")]
    public async Task<ActionResult<IReadOnlyList<QrAnalyticsDto>>> GetQrAnalytics([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetQrAnalyticsAsync(query));
    }

    [HttpGet("qr/scans")]
    public async Task<ActionResult<IReadOnlyList<QrScanEventDto>>> GetQrScanEvents([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetQrScanEventsAsync(query));
    }

    [HttpGet("qr/devices")]
    public async Task<ActionResult<IReadOnlyList<QrDeviceSessionDto>>> GetQrDeviceSessions([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        return Ok(await _analyticsService.GetQrDeviceSessionsAsync(query));
    }

    [HttpGet("qr/locations/live")]
    public async Task<ActionResult<IReadOnlyList<QrLiveLocationDto>>> GetQrLiveLocations([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null) return Forbidden("Admin role is required.");
        return Ok(await _analyticsService.GetQrLiveLocationsAsync(query));
    }

    [HttpGet("qr/location-overview")]
    public async Task<ActionResult<QrLocationOverviewDto>> GetQrLocationOverview([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null) return Forbidden("Admin role is required.");
        return Ok(await _analyticsService.GetQrLocationOverviewAsync(query));
    }

    [HttpGet("qr/poi-visits")]
    public async Task<ActionResult<IReadOnlyList<PoiVisitAnalyticsDto>>> GetQrPoiVisits([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null) return Forbidden("Admin role is required.");
        return Ok(await _analyticsService.GetPoiVisitAnalyticsAsync(query));
    }

    [HttpGet("qr/routes")]
    public async Task<ActionResult<QrRouteAnalyticsResponse>> GetQrRoutes([FromQuery] AnalyticsQuery query)
    {
        if (await GetAdminUserAsync() is null) return Forbidden("Admin role is required.");
        return Ok(await _analyticsService.GetQrRouteAnalyticsAsync(query));
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string? type)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden("Admin role is required.");
        }

        try
        {
            var csv = await _analyticsService.ExportCsvAsync(type);
            var fileName = $"analytics-{(string.IsNullOrWhiteSpace(type) ? "overview" : type.Trim().ToLowerInvariant())}.csv";
            return File(Encoding.UTF8.GetBytes(csv), "text/csv", fileName);
        }
        catch (AnalyticsException e)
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

    private ObjectResult ToError(AnalyticsException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden(string message)
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = message });
    }
}
