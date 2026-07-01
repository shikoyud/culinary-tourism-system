public interface IFavoriteService
{
    Task<IReadOnlyList<FavoriteDto>> GetByGuestAsync(FavoriteQuery query);
    Task<FavoriteDto> AddAsync(CreateFavoriteRequest request);
    Task DeleteByIdAsync(Guid id);
    Task DeleteByGuestAndPoiAsync(string guestId, Guid poiId);
}
