using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ReviewsController : ControllerBase
{
    private readonly IReviewService _reviewService;
    private readonly IAuthService _authService;

    public ReviewsController(IReviewService reviewService, IAuthService authService)
    {
        _reviewService = reviewService;
        _authService = authService;
    }

    [HttpGet("/api/pois/{poiId:guid}/reviews")]
    public async Task<ActionResult<IReadOnlyList<ReviewDto>>> GetPoiReviews(Guid poiId)
    {
        try
        {
            return Ok(await _reviewService.GetApprovedByPoiAsync(poiId));
        }
        catch (ReviewException e)
        {
            return ToError(e);
        }
    }

    [HttpPost("/api/pois/{poiId:guid}/reviews")]
    public async Task<ActionResult<ReviewDto>> CreatePoiReview(Guid poiId, CreateReviewRequest request)
    {
        try
        {
            var review = await _reviewService.CreateAsync(poiId, request);
            return CreatedAtAction(nameof(GetPoiReviews), new { poiId }, review);
        }
        catch (ReviewException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ReviewDto>> UpdateReview(Guid id, UpdateReviewRequest request)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _reviewService.UpdateAsync(id, request));
        }
        catch (ReviewException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/approve")]
    public async Task<ActionResult<ReviewDto>> ApproveReview(Guid id)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _reviewService.SetApprovedAsync(id, true));
        }
        catch (ReviewException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/reject")]
    public async Task<ActionResult<ReviewDto>> RejectReview(Guid id)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _reviewService.SetApprovedAsync(id, false));
        }
        catch (ReviewException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteReview(Guid id)
    {
        if (await GetAdminUserAsync() is null)
        {
            return Forbidden();
        }

        try
        {
            await _reviewService.DeleteAsync(id);
            return NoContent();
        }
        catch (ReviewException e)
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

    private ObjectResult ToError(ReviewException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
