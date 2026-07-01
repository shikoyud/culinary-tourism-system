using Microsoft.EntityFrameworkCore;

public class ReviewService : IReviewService
{
    private readonly AppDbContext _db;

    public ReviewService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ReviewDto>> GetApprovedByPoiAsync(Guid poiId)
    {
        await EnsurePublicPoiExistsAsync(poiId);

        var reviews = await IncludePoi(_db.Reviews)
            .Where(r => r.ZoneId == poiId && r.IsApproved)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return reviews.Select(ToDto).ToList();
    }

    public async Task<ReviewDto> CreateAsync(Guid poiId, CreateReviewRequest request)
    {
        await EnsurePublicPoiExistsAsync(poiId);

        var review = new Review
        {
            Id = Guid.NewGuid(),
            GuestId = NormalizeGuestId(request.GuestId),
            ZoneId = poiId,
            Rating = ValidateRating(request.Rating),
            Comment = NormalizeComment(request.Comment),
            IsApproved = true,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync();

        var created = await IncludePoi(_db.Reviews).SingleAsync(r => r.Id == review.Id);
        return ToDto(created);
    }

    public async Task<ReviewDto> UpdateAsync(Guid id, UpdateReviewRequest request)
    {
        var review = await IncludePoi(_db.Reviews).SingleOrDefaultAsync(r => r.Id == id);
        if (review is null)
        {
            throw NotFound();
        }

        if (request.Rating.HasValue)
        {
            review.Rating = ValidateRating(request.Rating.Value);
        }

        if (request.Comment is not null)
        {
            review.Comment = NormalizeComment(request.Comment);
        }

        if (request.IsApproved.HasValue)
        {
            review.IsApproved = request.IsApproved.Value;
        }

        review.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(review);
    }

    public async Task<ReviewDto> SetApprovedAsync(Guid id, bool isApproved)
    {
        var review = await IncludePoi(_db.Reviews).SingleOrDefaultAsync(r => r.Id == id);
        if (review is null)
        {
            throw NotFound();
        }

        review.IsApproved = isApproved;
        review.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(review);
    }

    public async Task DeleteAsync(Guid id)
    {
        var review = await _db.Reviews.SingleOrDefaultAsync(r => r.Id == id);
        if (review is null)
        {
            throw NotFound();
        }

        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();
    }

    private static IQueryable<Review> IncludePoi(IQueryable<Review> query)
    {
        return query.Include(r => r.Poi);
    }

    private async Task EnsurePublicPoiExistsAsync(Guid poiId)
    {
        var exists = await _db.Pois.AnyAsync(p => p.Id == poiId && p.IsActive && !p.IsHidden && !p.IsLocked);
        if (!exists)
        {
            throw new ReviewException("POI was not found.", StatusCodes.Status404NotFound);
        }
    }

    private static ReviewDto ToDto(Review review)
    {
        return new ReviewDto
        {
            Id = review.Id,
            GuestId = review.GuestId ?? string.Empty,
            PoiId = review.ZoneId ?? Guid.Empty,
            PoiName = review.Poi?.Name,
            Rating = review.Rating ?? 0,
            Comment = review.Comment,
            IsApproved = review.IsApproved,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt,
        };
    }

    private static string NormalizeGuestId(string guestId)
    {
        var normalized = guestId.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ReviewException("GuestId is required.");
        }

        return normalized;
    }

    private static string? NormalizeComment(string? comment)
    {
        var normalized = comment?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static int ValidateRating(int rating)
    {
        if (rating is < 1 or > 5)
        {
            throw new ReviewException("Rating must be between 1 and 5.");
        }

        return rating;
    }

    private static ReviewException NotFound()
    {
        return new ReviewException("Review was not found.", StatusCodes.Status404NotFound);
    }
}
