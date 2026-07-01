public interface ITourService
{
    Task<PagedResponse<TourDto>> GetPublicAsync(TourQuery query);
    Task<TourDto> GetPublicByIdAsync(Guid id, string? lang);
    Task<TourDto> CreateAsync(CreateTourRequest request);
    Task<TourDto> UpdateAsync(Guid id, UpdateTourRequest request);
    Task DeleteAsync(Guid id);
    Task<IReadOnlyList<TourPoiDto>> GetPoisAsync(Guid id, string? lang);
    Task<IReadOnlyList<TourPoiDto>> ReplacePoisAsync(Guid id, ReplaceTourPoisRequest request);
    Task<IReadOnlyList<TourPoiDto>> AddPoiAsync(Guid id, Guid poiId, TourPoiRequest request);
    Task DeletePoiAsync(Guid id, Guid poiId);
    Task<IReadOnlyList<TourTranslationDto>> GetTranslationsAsync(Guid id);
    Task<TourTranslationDto> UpsertTranslationAsync(Guid id, string lang, TourTranslationRequest request);
    Task DeleteTranslationAsync(Guid id, string lang);
}
