public interface IUserService
{
    Task<UserDto> GetMeAsync(Guid userId);
    Task<UserDto> UpdateMeAsync(Guid userId, UpdateMeRequest request);
    Task<PagedResponse<UserDto>> GetUsersAsync(UserQuery query);
    Task<UserDto> CreateAsync(CreateUserRequest request);
    Task<UserDto> GetByIdAsync(Guid id);
    Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request);
    Task<UserDto> SetActiveAsync(Guid id, bool isActive);
    Task<UserDto> AssignShopsAsync(Guid id, AssignUserShopsRequest request);
    Task DeleteAsync(Guid id);
}
