using Microsoft.EntityFrameworkCore;

public class AudioService : IAudioService
{
    private readonly AppDbContext _db;
    private readonly IZoneLocalizationOrchestrator _localizationOrchestrator;

    public AudioService(AppDbContext db, IZoneLocalizationOrchestrator localizationOrchestrator)
    {
        _db = db;
        _localizationOrchestrator = localizationOrchestrator;
    }

    public Task<IReadOnlyList<AudioLanguageDto>> GetLanguagesAsync()
    {
        IReadOnlyList<AudioLanguageDto> languages = LocalizationLanguageCatalog.All
            .Select(l => new AudioLanguageDto { Code = l.Code, Name = l.Name })
            .OrderBy(l => l.Code)
            .ToList();

        return Task.FromResult(languages);
    }

    public async Task<IReadOnlyList<NarrationDto>> GetPublicPoiAudioAsync(Guid poiId, string? lang)
    {
        await EnsurePublicPoiExistsAsync(poiId);

        var narrations = _db.Narrations
            .Where(n => n.ZoneId == poiId && n.ApprovalStatus != null && n.ApprovalStatus.ToLower() == "approved");

        if (!string.IsNullOrWhiteSpace(lang))
        {
            var normalizedLang = NormalizeLang(lang);
            narrations = narrations.Where(n => n.Language != null && n.Language.ToLower() == normalizedLang);
        }

        var items = await narrations
            .OrderBy(n => n.Language)
            .ToListAsync();

        return items.Select(ToDto).ToList();
    }

    public async Task<NarrationDto> GetPublicAudioAsync(Guid id)
    {
        var narration = await _db.Narrations
            .Include(n => n.Poi)
            .SingleOrDefaultAsync(n => n.Id == id
                && n.ApprovalStatus != null
                && n.ApprovalStatus.ToLower() == "approved"
                && n.Poi != null
                && n.Poi.IsActive
                && !n.Poi.IsHidden
                && !n.Poi.IsLocked);

        if (narration is null)
        {
            throw new AudioException("Audio narration was not found.", StatusCodes.Status404NotFound);
        }

        return ToDto(narration);
    }

    public async Task<AudioFileContentDto> GetPublicAudioFileAsync(Guid id)
    {
        var narration = await _db.Narrations
            .Include(n => n.Poi)
            .SingleOrDefaultAsync(n => n.Id == id
                && n.ApprovalStatus != null
                && n.ApprovalStatus.ToLower() == "approved"
                && n.Poi != null
                && n.Poi.IsActive
                && !n.Poi.IsHidden
                && !n.Poi.IsLocked);

        if (narration is null)
        {
            throw new AudioException("Audio narration was not found.", StatusCodes.Status404NotFound);
        }

        if (narration.AudioContent is { Length: > 0 })
        {
            return new AudioFileContentDto
            {
                Content = narration.AudioContent,
                ContentType = string.IsNullOrWhiteSpace(narration.ContentType) ? "application/octet-stream" : narration.ContentType,
                FileName = string.IsNullOrWhiteSpace(narration.FileName) ? $"{narration.Id}.bin" : narration.FileName,
            };
        }

        if (!string.IsNullOrWhiteSpace(narration.FileUrl)
            && Uri.TryCreate(narration.FileUrl, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            throw new AudioException(narration.FileUrl, StatusCodes.Status307TemporaryRedirect);
        }

        throw new AudioException("Audio file is not available.", StatusCodes.Status404NotFound);
    }

    public async Task<NarrationDto> CreatePoiAudioAsync(Guid poiId, CreateNarrationRequest request, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);
        EnsureSupportedLanguage(request.Language);

        var poi = await _db.Pois.SingleOrDefaultAsync(p => p.Id == poiId);
        if (poi is null)
        {
            throw new AudioException("POI was not found.", StatusCodes.Status404NotFound);
        }

        await EnsureCanManagePoiAsync(poi, user);

        var normalizedLanguage = NormalizeLang(request.Language);
        var narration = new Narration
        {
            Id = Guid.NewGuid(),
            ZoneId = poiId,
            Language = normalizedLanguage,
            Text = NormalizeRequired(request.Text, "Narration text is required."),
            TextHash = LocalizationTextFingerprint.Hash(request.Text),
            VoiceId = request.VoiceId,
            FileUrl = NormalizeOptional(request.FileUrl),
            AudioStatus = string.IsNullOrWhiteSpace(request.FileUrl) ? "pending" : "ready",
            ApprovalStatus = IsAdmin(user) ? "approved" : "pending",
            UpdatedBy = user.Id,
            UpdatedAt = DateTime.UtcNow,
            GeneratedAt = null,
            GenerationError = null,
            IsManualOverride = true,
        };

        _db.Narrations.Add(narration);
        await _db.SaveChangesAsync();

        return ToDto(narration);
    }

    public async Task<NarrationDto> UpdateAudioAsync(Guid id, UpdateNarrationRequest request, AuthUserResponse user)
    {
        EnsureVendorOrAdmin(user);

        var narration = await _db.Narrations
            .Include(n => n.Poi)
            .SingleOrDefaultAsync(n => n.Id == id);

        if (narration is null)
        {
            throw new AudioException("Audio narration was not found.", StatusCodes.Status404NotFound);
        }

        if (narration.Poi is null)
        {
            throw new AudioException("Audio narration is not assigned to a POI.", StatusCodes.Status409Conflict);
        }

        await EnsureCanManagePoiAsync(narration.Poi, user);

        var requiresRegeneration = false;

        if (request.Language is not null)
        {
            EnsureSupportedLanguage(request.Language);
            narration.Language = NormalizeLang(request.Language);
            requiresRegeneration = true;
        }

        if (request.Text is not null)
        {
            narration.Text = NormalizeRequired(request.Text, "Narration text is required.");
            narration.TextHash = LocalizationTextFingerprint.Hash(narration.Text);
            requiresRegeneration = true;
        }

        if (request.VoiceId is not null)
        {
            narration.VoiceId = NormalizeOptional(request.VoiceId);
            requiresRegeneration = true;
        }

        if (request.FileUrl is not null)
        {
            narration.FileUrl = NormalizeOptional(request.FileUrl);
            narration.AudioContent = null;
            narration.ContentType = null;
            narration.FileName = null;
            narration.FileSizeBytes = null;
            narration.GeneratedAt = null;
            narration.GenerationError = null;
            narration.AudioStatus = string.IsNullOrWhiteSpace(narration.FileUrl) ? "pending" : "ready";
            requiresRegeneration = false;
        }
        else if (requiresRegeneration)
        {
            narration.FileUrl = null;
            narration.AudioContent = null;
            narration.ContentType = null;
            narration.FileName = null;
            narration.FileSizeBytes = null;
            narration.GeneratedAt = null;
            narration.GenerationError = null;
            narration.AudioStatus = "pending";
        }

        if (request.Text is null && !string.IsNullOrWhiteSpace(narration.Text) && string.IsNullOrWhiteSpace(narration.TextHash))
        {
            narration.TextHash = LocalizationTextFingerprint.Hash(narration.Text);
        }

        if (IsAdmin(user) && request.AudioStatus is not null)
        {
            narration.AudioStatus = request.AudioStatus.Trim();
        }

        if (!IsAdmin(user))
        {
            narration.ApprovalStatus = "pending";
        }

        narration.IsManualOverride = true;
        narration.UpdatedBy = user.Id;
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(narration);
    }

    public async Task DeleteAudioAsync(Guid id)
    {
        var narration = await _db.Narrations.SingleOrDefaultAsync(n => n.Id == id);
        if (narration is null)
        {
            throw new AudioException("Audio narration was not found.", StatusCodes.Status404NotFound);
        }

        _db.Narrations.Remove(narration);
        await _db.SaveChangesAsync();
    }

    public async Task<QueueLocalizationResultDto> QueueNarrationGenerationAsync(Guid id, AuthUserResponse user, bool forceManualOverride)
    {
        EnsureAdmin(user);

        var narration = await GetNarrationOrThrowAsync(id);
        if (string.IsNullOrWhiteSpace(narration.Text) || string.IsNullOrWhiteSpace(narration.Language))
        {
            throw new AudioException("Narration text and language are required before audio can be generated.");
        }

        narration.AudioStatus = "queued";
        narration.GenerationError = null;
        narration.UpdatedBy = user.Id;
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _localizationOrchestrator.QueueNarrationAsync(id, user, forceManualOverride);

        return new QueueLocalizationResultDto
        {
            Scope = "narration",
            NarrationId = id,
            Language = narration.Language,
            Status = "queued",
            ForceManualOverride = forceManualOverride,
        };
    }

    public async Task<NarrationDto> ApproveAsync(Guid id, AuthUserResponse user)
    {
        EnsureAdmin(user);

        var narration = await GetNarrationOrThrowAsync(id);
        narration.ApprovalStatus = "approved";
        narration.UpdatedBy = user.Id;
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(narration);
    }

    public async Task<NarrationDto> RejectAsync(Guid id, AuthUserResponse user)
    {
        EnsureAdmin(user);

        var narration = await GetNarrationOrThrowAsync(id);
        narration.ApprovalStatus = "rejected";
        narration.UpdatedBy = user.Id;
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ToDto(narration);
    }

    public async Task<AudioPackManifestDto> GetPackManifestAsync(string? lang)
    {
        var normalizedLang = string.IsNullOrWhiteSpace(lang) ? null : NormalizeLang(lang);
        var query = _db.Narrations
            .Include(n => n.Poi)
            .Where(n => n.ApprovalStatus != null
                && n.ApprovalStatus.ToLower() == "approved"
                && (n.AudioContent != null || (n.FileUrl != null && n.FileUrl != ""))
                && n.Poi != null
                && n.Poi.IsActive
                && !n.Poi.IsHidden
                && !n.Poi.IsLocked);

        if (normalizedLang is not null)
        {
            query = query.Where(n => n.Language != null && n.Language.ToLower() == normalizedLang);
        }

        var narrations = await query
            .OrderBy(n => n.Language)
            .ThenBy(n => n.Poi!.Name)
            .ToListAsync();

        var items = narrations
            .Select(n => new AudioPackItemDto
            {
                NarrationId = n.Id,
                PoiId = n.ZoneId ?? Guid.Empty,
                PoiName = n.Poi!.Name,
                Language = n.Language,
                FileUrl = BuildFileUrl(n),
                UpdatedAt = n.UpdatedAt,
            })
            .ToList();

        return new AudioPackManifestDto
        {
            Language = normalizedLang,
            GeneratedAt = DateTime.UtcNow,
            Items = items,
        };
    }

    private async Task<Narration> GetNarrationOrThrowAsync(Guid id)
    {
        var narration = await _db.Narrations.SingleOrDefaultAsync(n => n.Id == id);
        if (narration is null)
        {
            throw new AudioException("Audio narration was not found.", StatusCodes.Status404NotFound);
        }

        return narration;
    }

    private async Task EnsurePublicPoiExistsAsync(Guid poiId)
    {
        var exists = await _db.Pois.AnyAsync(p => p.Id == poiId && p.IsActive && !p.IsHidden && !p.IsLocked);
        if (!exists)
        {
            throw new AudioException("POI was not found.", StatusCodes.Status404NotFound);
        }
    }

    private async Task EnsureCanManagePoiAsync(Poi poi, AuthUserResponse user)
    {
        if (IsAdmin(user))
        {
            return;
        }

        if (poi.ShopId is null)
        {
            throw new AudioException("This POI is not assigned to a shop.", StatusCodes.Status403Forbidden);
        }

        if (poi.CreatedByUserId != user.Id)
        {
            throw new AudioException("You can only manage audio for POIs that you created.", StatusCodes.Status403Forbidden);
        }
    }

    private static NarrationDto ToDto(Narration narration)
    {
        return new NarrationDto
        {
            Id = narration.Id,
            Language = narration.Language,
            Text = narration.Text,
            VoiceId = narration.VoiceId,
            FileUrl = BuildFileUrl(narration),
            AudioStatus = narration.AudioStatus,
            ApprovalStatus = narration.ApprovalStatus,
            GeneratedAt = narration.GeneratedAt,
            GenerationError = narration.GenerationError,
            IsManualOverride = narration.IsManualOverride,
        };
    }

    private static string? BuildFileUrl(Narration narration)
    {
        if (narration.AudioContent is { Length: > 0 })
        {
            return $"/api/audio/{narration.Id}/file";
        }

        return narration.FileUrl;
    }

    private static void EnsureVendorOrAdmin(AuthUserResponse user)
    {
        if (user.Role is not (0 or 1))
        {
            throw new AudioException("Vendor or Admin role is required.", StatusCodes.Status403Forbidden);
        }
    }

    private static void EnsureAdmin(AuthUserResponse user)
    {
        if (!IsAdmin(user))
        {
            throw new AudioException("Admin role is required.", StatusCodes.Status403Forbidden);
        }
    }

    private static void EnsureSupportedLanguage(string language)
    {
        LocalizationLanguageCatalog.NormalizeOrThrow(language, "Unsupported narration language.");
    }

    private static bool IsAdmin(AuthUserResponse user) => user.Role == 0;

    private static string NormalizeLang(string lang)
    {
        return string.IsNullOrWhiteSpace(lang) ? "vi" : lang.Trim().ToLowerInvariant();
    }

    private static string NormalizeRequired(string value, string message)
    {
        var normalized = value.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new AudioException(message);
        }

        return normalized;
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
