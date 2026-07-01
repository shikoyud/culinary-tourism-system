public interface IReviewService
{
    Task<IReadOnlyList<ReviewDto>> GetApprovedByPoiAsync(Guid poiId);
    Task<ReviewDto> CreateAsync(Guid poiId, CreateReviewRequest request);
    Task<ReviewDto> UpdateAsync(Guid id, UpdateReviewRequest request);
    Task<ReviewDto> SetApprovedAsync(Guid id, bool isApproved);
    Task DeleteAsync(Guid id);
}
