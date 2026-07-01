public interface IPoiService
{
    Task<PagedResponse<PoiDto>> GetPublicAsync(PoiQuery query);
    Task<PoiDto> GetPublicByIdAsync(Guid id, string? lang);
    Task<PagedResponse<PoiDto>> GetMyAsync(AuthUserResponse user, PoiQuery query);
    Task<PoiDto> CreateAsync(CreatePoiRequest request, AuthUserResponse user);
    Task<PoiDto> UpdateAsync(Guid id, UpdatePoiRequest request, AuthUserResponse user);
    Task DeleteAsync(Guid id, AuthUserResponse user);
    Task<PoiDto> SetActiveAsync(Guid id, bool isActive);
    Task<PoiDto> SetLockedAsync(Guid id, bool isLocked, string? reason);
    Task<PoiDto> SetHiddenAsync(Guid id, bool isHidden);
    Task<IReadOnlyList<PoiTranslationDto>> GetTranslationsAsync(Guid poiId, bool includeNonPublic);
    Task<PoiTranslationDto> GetTranslationAsync(Guid poiId, string lang);
    Task<PoiTranslationDto> UpsertTranslationAsync(Guid poiId, string lang, PoiTranslationRequest request, AuthUserResponse user);
    Task DeleteTranslationAsync(Guid poiId, string lang);
    Task<QueueLocalizationResultDto> QueueLocalizationAsync(Guid poiId, AuthUserResponse user, bool forceManualOverride);
    Task<IReadOnlyList<PoiHourDto>> GetHoursAsync(Guid poiId);
    Task<IReadOnlyList<PoiHourDto>> ReplaceHoursAsync(Guid poiId, ReplacePoiHoursRequest request, AuthUserResponse user);
    Task<PoiHourDto> AddHourAsync(Guid poiId, PoiHourRequest request, AuthUserResponse user);
    Task<PoiHourDto> UpdateHourAsync(Guid id, PoiHourRequest request, AuthUserResponse user);
    Task DeleteHourAsync(Guid id, AuthUserResponse user);
    Task<PoiImageFile> GetImageAsync(Guid poiId);
    Task<PoiDto> UploadImageAsync(Guid poiId, IFormFile file, AuthUserResponse user);
    Task<PoiDto> DeleteImageAsync(Guid poiId, AuthUserResponse user);
}

public record PoiImageFile(byte[] Content, string ContentType, string FileName, DateTime? UpdatedAt);
