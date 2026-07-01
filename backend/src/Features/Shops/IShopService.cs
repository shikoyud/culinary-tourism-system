public interface IShopService
{
    Task<PagedResponse<ShopDto>> GetPublicAsync(ShopQuery query, string? lang);
    Task<ShopDto> GetByIdAsync(Guid id, string? lang);
    Task<PagedResponse<ShopDto>> GetMyAsync(AuthUserResponse user, ShopQuery query);
    Task<ShopDto> CreateAsync(CreateShopRequest request);
    Task<ShopDto> UpdateAsync(Guid id, UpdateShopRequest request, AuthUserResponse user);
    Task DeleteAsync(Guid id);
}
