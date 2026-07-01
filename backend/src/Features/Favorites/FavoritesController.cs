using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class FavoritesController : ControllerBase
{
    private readonly IFavoriteService _favoriteService;

    public FavoritesController(IFavoriteService favoriteService)
    {
        _favoriteService = favoriteService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FavoriteDto>>> GetFavorites([FromQuery] FavoriteQuery query)
    {
        try
        {
            return Ok(await _favoriteService.GetByGuestAsync(query));
        }
        catch (FavoriteException e)
        {
            return ToError(e);
        }
    }

    [HttpPost]
    public async Task<ActionResult<FavoriteDto>> AddFavorite(CreateFavoriteRequest request)
    {
        try
        {
            var favorite = await _favoriteService.AddAsync(request);
            return CreatedAtAction(nameof(GetFavorites), new { guestId = favorite.GuestId }, favorite);
        }
        catch (FavoriteException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteFavorite(Guid id)
    {
        try
        {
            await _favoriteService.DeleteByIdAsync(id);
            return NoContent();
        }
        catch (FavoriteException e)
        {
            return ToError(e);
        }
    }

    [HttpDelete]
    public async Task<IActionResult> DeleteFavoriteByGuestAndPoi([FromQuery] string guestId, [FromQuery] Guid poiId)
    {
        try
        {
            await _favoriteService.DeleteByGuestAndPoiAsync(guestId, poiId);
            return NoContent();
        }
        catch (FavoriteException e)
        {
            return ToError(e);
        }
    }

    private ObjectResult ToError(FavoriteException exception)
    {
        return StatusCode(exception.StatusCode, new { error = exception.Message });
    }
}
