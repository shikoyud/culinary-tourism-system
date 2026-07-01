using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;

    public UsersController(IUserService userService, IAuthService authService)
    {
        _userService = userService;
        _authService = authService;
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetMe()
    {
        var currentUser = await GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _userService.GetMeAsync(currentUser.Id));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("me")]
    public async Task<ActionResult<UserDto>> UpdateMe(UpdateMeRequest request)
    {
        var currentUser = await GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { error = "Missing or invalid access token." });
        }

        try
        {
            return Ok(await _userService.UpdateMeAsync(currentUser.Id, request));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserDto>>> GetUsers([FromQuery] UserQuery query)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        return Ok(await _userService.GetUsersAsync(query));
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateUser(CreateUserRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            var user = await _userService.CreateAsync(request);
            return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDto>> GetUser(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _userService.GetByIdAsync(id));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserDto>> UpdateUser(Guid id, UpdateUserRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _userService.UpdateAsync(id, request));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<UserDto>> ActivateUser(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _userService.SetActiveAsync(id, true));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<UserDto>> DeactivateUser(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _userService.SetActiveAsync(id, false));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpPut("{id:guid}/shops")]
    public async Task<ActionResult<UserDto>> AssignUserShops(Guid id, AssignUserShopsRequest request)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            return Ok(await _userService.AssignShopsAsync(id, request));
        }
        catch (UserException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteUser(Guid id)
    {
        var admin = await GetAdminUserAsync();
        if (admin is null)
        {
            return Forbidden();
        }

        try
        {
            await _userService.DeleteAsync(id);
            return NoContent();
        }
        catch (UserException e)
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

    private ObjectResult ToError(UserException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }

    private ObjectResult Forbidden()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin role is required." });
    }
}
