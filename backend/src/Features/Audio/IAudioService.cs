public interface IAudioService
{
    Task<IReadOnlyList<AudioLanguageDto>> GetLanguagesAsync();
    Task<IReadOnlyList<NarrationDto>> GetPublicPoiAudioAsync(Guid poiId, string? lang);
    Task<NarrationDto> GetPublicAudioAsync(Guid id);
    Task<AudioFileContentDto> GetPublicAudioFileAsync(Guid id);
    Task<NarrationDto> CreatePoiAudioAsync(Guid poiId, CreateNarrationRequest request, AuthUserResponse user);
    Task<NarrationDto> UpdateAudioAsync(Guid id, UpdateNarrationRequest request, AuthUserResponse user);
    Task DeleteAudioAsync(Guid id);
    Task<QueueLocalizationResultDto> QueueNarrationGenerationAsync(Guid id, AuthUserResponse user, bool forceManualOverride);
    Task<NarrationDto> ApproveAsync(Guid id, AuthUserResponse user);
    Task<NarrationDto> RejectAsync(Guid id, AuthUserResponse user);
    Task<AudioPackManifestDto> GetPackManifestAsync(string? lang);
}
