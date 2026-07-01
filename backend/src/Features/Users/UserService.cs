using Microsoft.EntityFrameworkCore;

public class UserService : IUserService
{
    private readonly AppDbContext _db;

    public UserService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<UserDto> GetMeAsync(Guid userId)
    {
        return await GetByIdAsync(userId);
    }

    public async Task<UserDto> UpdateMeAsync(Guid userId, UpdateMeRequest request)
    {
        var user = await GetUserOrThrowAsync(userId);

        if (request.FullName is not null)
        {
            user.FullName = request.FullName.Trim();
        }

        if (request.Email is not null)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            await EnsureEmailAvailableAsync(email, user.Id);
            user.Email = email;
        }

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        await _db.SaveChangesAsync();
        return await GetByIdAsync(user.Id);
    }

    public async Task<PagedResponse<UserDto>> GetUsersAsync(UserQuery query)
    {
        var users = BuildQuery(query);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await users.CountAsync();

        var items = await users
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Username)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var userIds = items.Select(u => u.Id).ToList();
        var shopsByUser = await GetShopsByUserAsync(userIds);

        return new PagedResponse<UserDto>
        {
            Items = items.Select(u => ToDto(u, shopsByUser)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request)
    {
        ValidateRole(request.Role);

        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        await EnsureUsernameAvailableAsync(username, null);
        await EnsureEmailAvailableAsync(email, null);
        await EnsureShopsExistAsync(request.ShopIds);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = request.Role,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Users.Add(user);
        AddShopLinks(user.Id, request.ShopIds);
        await _db.SaveChangesAsync();

        return await GetByIdAsync(user.Id);
    }

    public async Task<UserDto> GetByIdAsync(Guid id)
    {
        var user = await GetUserOrThrowAsync(id);
        var shopsByUser = await GetShopsByUserAsync(new[] { user.Id });

        return ToDto(user, shopsByUser);
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request)
    {
        var user = await GetUserOrThrowAsync(id);

        if (request.Username is not null)
        {
            var username = request.Username.Trim();
            if (string.IsNullOrWhiteSpace(username))
            {
                throw new UserException("Username is required.");
            }

            await EnsureUsernameAvailableAsync(username, user.Id);
            user.Username = username;
        }

        if (request.FullName is not null)
        {
            user.FullName = request.FullName.Trim();
        }

        if (request.Email is not null)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            await EnsureEmailAvailableAsync(email, user.Id);
            user.Email = email;
        }

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        if (request.Role is not null)
        {
            ValidateRole(request.Role.Value);
            user.Role = request.Role.Value;
        }

        if (request.IsActive is not null)
        {
            user.IsActive = request.IsActive.Value;
        }

        await _db.SaveChangesAsync();
        return await GetByIdAsync(user.Id);
    }

    public async Task<UserDto> SetActiveAsync(Guid id, bool isActive)
    {
        var user = await GetUserOrThrowAsync(id);
        user.IsActive = isActive;
        await _db.SaveChangesAsync();

        return await GetByIdAsync(user.Id);
    }

    public async Task<UserDto> AssignShopsAsync(Guid id, AssignUserShopsRequest request)
    {
        var user = await GetUserOrThrowAsync(id);
        var shopIds = request.ShopIds.Distinct().ToList();
        await EnsureShopsExistAsync(shopIds);

        var existingLinks = _db.UserShops.Where(us => us.UserId == user.Id);
        _db.UserShops.RemoveRange(existingLinks);
        AddShopLinks(user.Id, shopIds);
        await _db.SaveChangesAsync();

        return await GetByIdAsync(user.Id);
    }

    public async Task DeleteAsync(Guid id)
    {
        var user = await GetUserOrThrowAsync(id);
        var hasNarrations = await _db.Narrations.AnyAsync(n => n.UpdatedBy == id);
        if (hasNarrations)
        {
            throw new UserException(
                "User has narration history and cannot be deleted. Deactivate the account instead.",
                StatusCodes.Status409Conflict);
        }

        var links = _db.UserShops.Where(us => us.UserId == id);
        _db.UserShops.RemoveRange(links);
        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
    }

    private IQueryable<User> BuildQuery(UserQuery query)
    {
        var users = _db.Users.AsQueryable();

        if (query.Role is not null)
        {
            users = users.Where(u => u.Role == query.Role);
        }

        if (query.IsActive is not null)
        {
            users = users.Where(u => u.IsActive == query.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLower();
            users = users.Where(u =>
                u.Username.ToLower().Contains(keyword)
                || u.FullName.ToLower().Contains(keyword)
                || u.Email.ToLower().Contains(keyword));
        }

        return users;
    }

    private async Task<User> GetUserOrThrowAsync(Guid id)
    {
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Id == id);
        if (user is null)
        {
            throw new UserException("User was not found.", StatusCodes.Status404NotFound);
        }

        return user;
    }

    private async Task EnsureUsernameAvailableAsync(string username, Guid? currentUserId)
    {
        var exists = await _db.Users.AnyAsync(u => u.Username == username && u.Id != currentUserId);
        if (exists)
        {
            throw new UserException("Username already exists.", StatusCodes.Status409Conflict);
        }
    }

    private async Task EnsureEmailAvailableAsync(string email, Guid? currentUserId)
    {
        var exists = await _db.Users.AnyAsync(u => u.Email == email && u.Id != currentUserId);
        if (exists)
        {
            throw new UserException("Email already exists.", StatusCodes.Status409Conflict);
        }
    }

    private async Task EnsureShopsExistAsync(IReadOnlyCollection<Guid> shopIds)
    {
        if (shopIds.Count == 0)
        {
            return;
        }

        var distinctShopIds = shopIds.Distinct().ToList();
        var existingCount = await _db.Shops.CountAsync(s => distinctShopIds.Contains(s.Id));
        if (existingCount != distinctShopIds.Count)
        {
            throw new UserException("One or more shops were not found.", StatusCodes.Status404NotFound);
        }
    }

    private void AddShopLinks(Guid userId, IEnumerable<Guid> shopIds)
    {
        foreach (var shopId in shopIds.Distinct())
        {
            _db.UserShops.Add(new UserShop
            {
                UserId = userId,
                ShopId = shopId,
            });
        }
    }

    private async Task<Dictionary<Guid, List<UserShopDto>>> GetShopsByUserAsync(IEnumerable<Guid> userIds)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, List<UserShopDto>>();
        }

        var rows = await _db.UserShops
            .Where(us => ids.Contains(us.UserId))
            .Join(
                _db.Shops,
                us => us.ShopId,
                shop => shop.Id,
                (us, shop) => new
                {
                    us.UserId,
                    Shop = new UserShopDto
                    {
                        Id = shop.Id,
                        Name = shop.Name,
                        Address = shop.Address,
                    },
                })
            .ToListAsync();

        return rows
            .GroupBy(row => row.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => row.Shop).OrderBy(shop => shop.Name).ToList());
    }

    private static UserDto ToDto(User user, Dictionary<Guid, List<UserShopDto>> shopsByUser)
    {
        return new UserDto
        {
            Id = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            RoleName = GetRoleName(user.Role),
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Shops = shopsByUser.TryGetValue(user.Id, out var shops) ? shops : new List<UserShopDto>(),
        };
    }

    private static void ValidateRole(int role)
    {
        if (role is not (0 or 1))
        {
            throw new UserException("Role must be 0 (Admin) or 1 (Vendor).");
        }
    }

    private static string GetRoleName(int role)
    {
        return role switch
        {
            0 => "Admin",
            1 => "Vendor",
            _ => "Unknown",
        };
    }
}
