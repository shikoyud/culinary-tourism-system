public interface IAdminService
{
    Task<AdminDashboardDto> GetDashboardAsync();
    Task<IReadOnlyList<PendingVendorDto>> GetPendingVendorsAsync();
    Task<UserDto> ApproveVendorAsync(Guid id);
    Task<UserDto> RejectVendorAsync(Guid id, AdminRejectRequest? request);
    Task<IReadOnlyList<PendingPoiDto>> GetPendingPoisAsync();
    Task<PoiDto> ApprovePoiAsync(Guid id);
    Task<PoiDto> RejectPoiAsync(Guid id, AdminRejectRequest? request);
    Task<BackfillLocalizationResultDto> QueueLocalizationBackfillAsync(AuthUserResponse user);
    Task<IReadOnlyList<PendingAudioDto>> GetAudioAsync();
    Task<IReadOnlyList<PendingAudioDto>> GetPendingAudioAsync();
    Task<IReadOnlyList<AppSettingDto>> GetSettingsAsync();
    Task<AppSettingDto> UpsertSettingAsync(string key, UpdateAppSettingRequest request);
}
