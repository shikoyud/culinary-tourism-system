using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

public sealed class OpenAiTranslationService : ITranslationService
{
    private readonly HttpClient _httpClient;
    private readonly IOptions<TranslationOptions> _options;

    public OpenAiTranslationService(HttpClient httpClient, IOptions<TranslationOptions> options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public async Task<string> TranslateAsync(string sourceText, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
    {
        if (string.Equals(sourceLanguage, targetLanguage, StringComparison.OrdinalIgnoreCase))
        {
            return sourceText.Trim();
        }

        var options = _options.Value;
        if (string.IsNullOrWhiteSpace(options.BaseUrl) || string.IsNullOrWhiteSpace(options.Model))
        {
            throw new InvalidOperationException("Translation service is not configured.");
        }

        var systemPrompt = "You translate culinary tourism descriptions accurately. Preserve place names, keep the tone natural, and return only the translated text.";
        var userPrompt = $"Translate this text from {sourceLanguage} to {targetLanguage}. Return only the translation.\n\n{sourceText}";
        var useOllamaNative = UsesOllamaNativeEndpoint();

        using var request = new HttpRequestMessage(HttpMethod.Post, useOllamaNative ? "api/chat" : "chat/completions");
        if (!useOllamaNative && !string.IsNullOrWhiteSpace(options.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        }

        request.Content = useOllamaNative
            ? JsonContent.Create(new
            {
                model = options.Model,
                stream = false,
                options = new
                {
                    temperature = 0
                },
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = systemPrompt
                    },
                    new
                    {
                        role = "user",
                        content = userPrompt
                    }
                }
            })
            : JsonContent.Create(new
            {
                model = options.Model,
                temperature = 0,
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = systemPrompt
                    },
                    new
                    {
                        role = "user",
                        content = userPrompt
                    }
                }
            });

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Translation service failed with status {(int)response.StatusCode}: {body}");
        }

        using var document = JsonDocument.Parse(body);
        var content = useOllamaNative
            ? document.RootElement
                .GetProperty("message")
                .GetProperty("content")
                .GetString()
            : document.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("Translation service returned an empty response.");
        }

        return content.Trim();
    }

    private bool UsesOllamaNativeEndpoint()
    {
        var path = _httpClient.BaseAddress?.AbsolutePath.Trim('/');
        return !string.Equals(path, "v1", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class EdgeTtsClient : INarrationTtsClient
{
    private readonly IOptions<NarrationGenerationOptions> _options;

    public EdgeTtsClient(IOptions<NarrationGenerationOptions> options)
    {
        _options = options;
    }

    public async Task<GeneratedAudioAsset> GenerateAsync(string text, string language, string? voiceId, CancellationToken cancellationToken)
    {
        var options = _options.Value;
        var mediaType = string.IsNullOrWhiteSpace(options.DefaultMediaType)
            ? "mp3"
            : options.DefaultMediaType.Trim().ToLowerInvariant();
        var extension = mediaType == "ogg" ? "ogg" : "mp3";
        var outputPath = Path.Combine(Path.GetTempPath(), $"cts-tts-{Guid.NewGuid():N}.{extension}");

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = string.IsNullOrWhiteSpace(options.EdgeTtsCommand) ? "edge-tts" : options.EdgeTtsCommand.Trim(),
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
                EnableRaisingEvents = true,
            };

            process.StartInfo.ArgumentList.Add("--text");
            process.StartInfo.ArgumentList.Add(text);
            process.StartInfo.ArgumentList.Add("--voice");
            process.StartInfo.ArgumentList.Add(ResolveVoice(language, voiceId, options));
            process.StartInfo.ArgumentList.Add("--write-media");
            process.StartInfo.ArgumentList.Add(outputPath);

            if (!process.Start())
            {
                throw new InvalidOperationException("Could not start edge-tts.");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (process.ExitCode != 0)
            {
                var message = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                throw new InvalidOperationException($"Edge TTS failed with exit code {process.ExitCode}: {message.Trim()}");
            }

            if (!File.Exists(outputPath))
            {
                throw new InvalidOperationException("Edge TTS finished without creating an audio file.");
            }

            var bytes = await File.ReadAllBytesAsync(outputPath, cancellationToken);
            if (bytes.Length == 0)
            {
                throw new InvalidOperationException("Edge TTS created an empty audio file.");
            }

            return new GeneratedAudioAsset
            {
                Content = bytes,
                ContentType = ToContentType(extension),
                FileExtension = extension,
            };
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }

    private static string ResolveVoice(string language, string? voiceId, NarrationGenerationOptions options)
    {
        if (!string.IsNullOrWhiteSpace(voiceId) && voiceId.Contains('-', StringComparison.Ordinal) && voiceId.Contains("Neural", StringComparison.OrdinalIgnoreCase))
        {
            return voiceId.Trim();
        }

        var normalized = string.IsNullOrWhiteSpace(language) ? "vi" : language.Trim().ToLowerInvariant();
        return options.EdgeVoiceMap.TryGetValue(normalized, out var mappedVoice) && !string.IsNullOrWhiteSpace(mappedVoice)
            ? mappedVoice
            : options.DefaultVoiceId;
    }

    private static string ToContentType(string extension)
    {
        return extension switch
        {
            "ogg" => "audio/ogg",
            _ => "audio/mpeg",
        };
    }
}

public sealed class SupertonicClient : INarrationTtsClient
{
    private readonly HttpClient _httpClient;
    private readonly IOptions<NarrationGenerationOptions> _options;

    public SupertonicClient(HttpClient httpClient, IOptions<NarrationGenerationOptions> options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public async Task<GeneratedAudioAsset> GenerateAsync(string text, string language, string? voiceId, CancellationToken cancellationToken)
    {
        var options = _options.Value;
        if (string.IsNullOrWhiteSpace(options.SupertonicBaseUrl))
        {
            throw new InvalidOperationException("Supertonic base URL is not configured.");
        }

        var chosenVoice = string.IsNullOrWhiteSpace(voiceId) ? options.DefaultVoiceId : voiceId.Trim();
        var mediaType = string.IsNullOrWhiteSpace(options.DefaultMediaType) ? "ogg" : options.DefaultMediaType.Trim().ToLowerInvariant();

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/audio/speech");
        request.Content = new StringContent(JsonSerializer.Serialize(new
        {
            model = options.DefaultModel,
            input = text,
            voice = chosenVoice,
            response_format = mediaType,
            language,
        }), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var message = Encoding.UTF8.GetString(bytes);
            throw new InvalidOperationException($"Supertonic TTS failed with status {(int)response.StatusCode}: {message}");
        }

        return new GeneratedAudioAsset
        {
            Content = bytes,
            ContentType = ToContentType(mediaType),
            FileExtension = mediaType,
        };
    }

    private static string ToContentType(string mediaType)
    {
        return mediaType switch
        {
            "wav" => "audio/wav",
            "flac" => "audio/flac",
            "mp3" => "audio/mpeg",
            _ => "audio/ogg",
        };
    }
}

public sealed class ZoneLocalizationOrchestrator : IZoneLocalizationOrchestrator
{
    private const string VietnameseCode = "vi";

    private readonly AppDbContext _db;
    private readonly ILocalizationJobQueue _queue;
    private readonly ITranslationService _translationService;
    private readonly INarrationTtsClient _ttsClient;
    private readonly IOptions<NarrationGenerationOptions> _generationOptions;

    public ZoneLocalizationOrchestrator(
        AppDbContext db,
        ILocalizationJobQueue queue,
        ITranslationService translationService,
        INarrationTtsClient ttsClient,
        IOptions<NarrationGenerationOptions> generationOptions)
    {
        _db = db;
        _queue = queue;
        _translationService = translationService;
        _ttsClient = ttsClient;
        _generationOptions = generationOptions;
    }

    public ValueTask QueuePoiAsync(Guid poiId, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default)
    {
        return _queue.QueueAsync(new LocalizationJob(
            LocalizationJobKind.PoiAll,
            poiId,
            null,
            null,
            requestedBy.Id,
            requestedBy.Role == 0,
            forceManualOverride), cancellationToken);
    }

    public ValueTask QueuePoiLanguageAsync(Guid poiId, string language, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default)
    {
        return _queue.QueueAsync(new LocalizationJob(
            LocalizationJobKind.PoiLanguage,
            poiId,
            language.Trim().ToLowerInvariant(),
            null,
            requestedBy.Id,
            requestedBy.Role == 0,
            forceManualOverride), cancellationToken);
    }

    public ValueTask QueueNarrationAsync(Guid narrationId, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default)
    {
        return _queue.QueueAsync(new LocalizationJob(
            LocalizationJobKind.Narration,
            Guid.Empty,
            null,
            narrationId,
            requestedBy.Id,
            requestedBy.Role == 0,
            forceManualOverride), cancellationToken);
    }

    public async Task<int> QueueBackfillAsync(AuthUserResponse requestedBy, CancellationToken cancellationToken = default)
    {
        var pois = await _db.Pois
            .Include(p => p.Translations)
            .Include(p => p.Narrations)
            .ToListAsync(cancellationToken);
        var poiIds = pois
            .Where(NeedsLocalizationRefresh)
            .Select(p => p.Id)
            .ToList();

        foreach (var poiId in poiIds)
        {
            await QueuePoiAsync(poiId, requestedBy, forceManualOverride: false, cancellationToken);
        }

        return poiIds.Count;
    }

    public async Task ProcessAsync(LocalizationJob job, CancellationToken cancellationToken)
    {
        if (!_generationOptions.Value.Enabled)
        {
            return;
        }

        switch (job.Kind)
        {
            case LocalizationJobKind.PoiAll:
                await GenerateForPoiAsync(job.PoiId, job, cancellationToken);
                break;
            case LocalizationJobKind.PoiLanguage:
                if (string.IsNullOrWhiteSpace(job.Language))
                {
                    return;
                }

                await GenerateForPoiLanguageAsync(job.PoiId, job.Language, job, cancellationToken);
                break;
            case LocalizationJobKind.Narration:
                if (job.NarrationId is null)
                {
                    return;
                }

                await RegenerateNarrationAsync(job.NarrationId.Value, job, cancellationToken);
                break;
        }
    }

    private async Task GenerateForPoiAsync(Guid poiId, LocalizationJob job, CancellationToken cancellationToken)
    {
        foreach (var language in LocalizationLanguageCatalog.All)
        {
            await GenerateForPoiLanguageAsync(poiId, language.Code, job, cancellationToken);
        }
    }

    private async Task GenerateForPoiLanguageAsync(Guid poiId, string language, LocalizationJob job, CancellationToken cancellationToken)
    {
        var poi = await _db.Pois
            .Include(p => p.Translations)
            .Include(p => p.Narrations)
            .SingleOrDefaultAsync(p => p.Id == poiId, cancellationToken);

        if (poi is null)
        {
            return;
        }

        var vietnameseTranslation = poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, VietnameseCode, StringComparison.OrdinalIgnoreCase));
        var sourceText = vietnameseTranslation?.Description?.Trim();
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            return;
        }
        var sourceTextHash = !string.IsNullOrWhiteSpace(vietnameseTranslation!.SourceTextHash)
            ? vietnameseTranslation.SourceTextHash
            : LocalizationTextFingerprint.Hash(sourceText);
        vietnameseTranslation.SourceTextHash = sourceTextHash;

        var normalizedLanguage = language.Trim().ToLowerInvariant();
        var narration = poi.Narrations
            .FirstOrDefault(n => string.Equals(n.Language, normalizedLanguage, StringComparison.OrdinalIgnoreCase));
        if (narration is null)
        {
            narration = new Narration
            {
                Id = Guid.NewGuid(),
                ZoneId = poi.Id,
                Language = normalizedLanguage,
            };
            _db.Narrations.Add(narration);
            poi.Narrations.Add(narration);
        }

        try
        {
            var translation = poi.Translations
                .FirstOrDefault(t => string.Equals(t.Language, normalizedLanguage, StringComparison.OrdinalIgnoreCase));
            var hasFreshTranslation = translation is not null
                && !string.IsNullOrWhiteSpace(translation.Description)
                && string.Equals(translation.SourceTextHash, sourceTextHash, StringComparison.OrdinalIgnoreCase);
            var translatedText = hasFreshTranslation
                ? translation!.Description!.Trim()
                : normalizedLanguage == VietnameseCode
                    ? sourceText
                    : await _translationService.TranslateAsync(sourceText, "Vietnamese", ToLanguageName(normalizedLanguage), cancellationToken);
            if (translation is null)
            {
                translation = new ZoneTranslation
                {
                    Id = Guid.NewGuid(),
                    ZoneId = poi.Id,
                    Language = normalizedLanguage,
                    CreatedAt = DateTime.UtcNow,
                };
                _db.ZoneTranslations.Add(translation);
            }

            translation.Description = translatedText;
            translation.SourceTextHash = sourceTextHash;
            translation.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            if (narration.IsManualOverride && !job.ForceManualOverride)
            {
                narration.Text = translatedText;
                narration.UpdatedBy = NormalizeUpdatedBy(job.RequestedByUserId);
                narration.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            if (ShouldSkipGeneration(narration, translatedText, job))
            {
                return;
            }

            await GenerateNarrationAssetAsync(poi, narration, translatedText, job, cancellationToken);
        }
        catch (Exception exception)
        {
            await MarkNarrationFailedAsync(narration, job, exception.Message, cancellationToken);
        }
    }

    private async Task RegenerateNarrationAsync(Guid narrationId, LocalizationJob job, CancellationToken cancellationToken)
    {
        var narration = await _db.Narrations
            .Include(n => n.Poi)
            .ThenInclude(p => p!.Translations)
            .SingleOrDefaultAsync(n => n.Id == narrationId, cancellationToken);

        if (narration is null || narration.Poi is null || string.IsNullOrWhiteSpace(narration.Language))
        {
            return;
        }

        var normalizedLanguage = narration.Language.Trim().ToLowerInvariant();
        var translation = narration.Poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, normalizedLanguage, StringComparison.OrdinalIgnoreCase));
        var vietnameseTranslation = narration.Poi.Translations
            .FirstOrDefault(t => string.Equals(t.Language, VietnameseCode, StringComparison.OrdinalIgnoreCase));
        try
        {
            var text = translation?.Description;
            var sourceText = vietnameseTranslation?.Description?.Trim();
            var sourceTextHash = string.IsNullOrWhiteSpace(sourceText)
                ? null
                : !string.IsNullOrWhiteSpace(vietnameseTranslation!.SourceTextHash)
                    ? vietnameseTranslation.SourceTextHash
                    : LocalizationTextFingerprint.Hash(sourceText);
            if (vietnameseTranslation is not null && !string.IsNullOrWhiteSpace(sourceTextHash))
            {
                vietnameseTranslation.SourceTextHash = sourceTextHash;
            }

            var needsTranslationRefresh = string.IsNullOrWhiteSpace(text)
                || string.IsNullOrWhiteSpace(sourceTextHash)
                || !string.Equals(translation?.SourceTextHash, sourceTextHash, StringComparison.OrdinalIgnoreCase);
            if (needsTranslationRefresh)
            {
                if (string.IsNullOrWhiteSpace(sourceText))
                {
                    return;
                }

                text = normalizedLanguage == VietnameseCode
                    ? sourceText
                    : await _translationService.TranslateAsync(sourceText, "Vietnamese", ToLanguageName(normalizedLanguage), cancellationToken);

                if (translation is null)
                {
                    translation = new ZoneTranslation
                    {
                        Id = Guid.NewGuid(),
                        ZoneId = narration.Poi.Id,
                        Language = normalizedLanguage,
                        CreatedAt = DateTime.UtcNow,
                    };
                    _db.ZoneTranslations.Add(translation);
                }

                translation.Description = text;
                translation.SourceTextHash = sourceTextHash;
                translation.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }

            await GenerateNarrationAssetAsync(narration.Poi, narration, text, job, cancellationToken);
        }
        catch (Exception exception)
        {
            await MarkNarrationFailedAsync(narration, job, exception.Message, cancellationToken);
        }
    }

    private async Task GenerateNarrationAssetAsync(Poi poi, Narration narration, string text, LocalizationJob job, CancellationToken cancellationToken)
    {
        narration.AudioStatus = "generating";
        narration.GenerationError = null;
        narration.Text = text;
        narration.TextHash = LocalizationTextFingerprint.Hash(text);
        narration.IsManualOverride = false;
        narration.UpdatedBy = NormalizeUpdatedBy(job.RequestedByUserId);
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var generated = await _ttsClient.GenerateAsync(
                text,
                narration.Language ?? VietnameseCode,
                narration.VoiceId,
                cancellationToken);

            narration.AudioContent = generated.Content;
            narration.ContentType = generated.ContentType;
            narration.FileName = BuildFileName(poi.Name, narration.Language ?? VietnameseCode, generated.FileExtension);
            narration.FileSizeBytes = generated.Content.LongLength;
            narration.GeneratedAt = DateTime.UtcNow;
            narration.GenerationError = null;
            narration.FileUrl = $"/api/audio/{narration.Id}/file";
            narration.AudioStatus = "ready";
            narration.ApprovalStatus = "approved";
            narration.UpdatedBy = NormalizeUpdatedBy(job.RequestedByUserId);
            narration.UpdatedAt = DateTime.UtcNow;
        }
        catch (Exception exception)
        {
            narration.AudioContent = null;
            narration.ContentType = null;
            narration.FileName = null;
            narration.FileSizeBytes = null;
            narration.GeneratedAt = null;
            narration.FileUrl = null;
            narration.AudioStatus = "failed";
            narration.GenerationError = exception.Message;
            narration.UpdatedBy = NormalizeUpdatedBy(job.RequestedByUserId);
            narration.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static bool ShouldSkipGeneration(Narration narration, string text, LocalizationJob job)
    {
        if (job.ForceManualOverride)
        {
            return false;
        }

        var hasAudio = narration.AudioContent is { Length: > 0 } || !string.IsNullOrWhiteSpace(narration.FileUrl);
        var textHash = LocalizationTextFingerprint.Hash(text);
        return hasAudio
            && string.Equals(narration.AudioStatus, "ready", StringComparison.OrdinalIgnoreCase)
            && string.Equals(narration.ApprovalStatus, "approved", StringComparison.OrdinalIgnoreCase)
            && string.Equals(narration.TextHash, textHash, StringComparison.OrdinalIgnoreCase);
    }

    private async Task MarkNarrationFailedAsync(Narration narration, LocalizationJob job, string error, CancellationToken cancellationToken)
    {
        narration.AudioContent = null;
        narration.ContentType = null;
        narration.FileName = null;
        narration.FileSizeBytes = null;
        narration.GeneratedAt = null;
        narration.FileUrl = null;
        narration.AudioStatus = "failed";
        narration.GenerationError = error;
        narration.TextHash = string.IsNullOrWhiteSpace(narration.Text)
            ? narration.TextHash
            : LocalizationTextFingerprint.Hash(narration.Text);
        narration.UpdatedBy = NormalizeUpdatedBy(job.RequestedByUserId);
        narration.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static Guid? NormalizeUpdatedBy(Guid? userId)
    {
        return userId is null || userId == Guid.Empty ? null : userId;
    }

    private static bool NeedsLocalizationRefresh(Poi poi)
    {
        var vietnameseTranslation = poi.Translations.FirstOrDefault(t =>
            string.Equals(t.Language, VietnameseCode, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(t.Description));
        if (vietnameseTranslation is null)
        {
            return false;
        }

        var sourceTextHash = !string.IsNullOrWhiteSpace(vietnameseTranslation.SourceTextHash)
            ? vietnameseTranslation.SourceTextHash
            : LocalizationTextFingerprint.Hash(vietnameseTranslation.Description);

        foreach (var language in LocalizationLanguageCatalog.All)
        {
            var translation = poi.Translations.FirstOrDefault(t => string.Equals(t.Language, language.Code, StringComparison.OrdinalIgnoreCase));
            if (translation is null
                || string.IsNullOrWhiteSpace(translation.Description)
                || !string.Equals(translation.SourceTextHash, sourceTextHash, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var narration = poi.Narrations.FirstOrDefault(n => string.Equals(n.Language, language.Code, StringComparison.OrdinalIgnoreCase));
            if (narration is null)
            {
                return true;
            }

            if (narration.IsManualOverride)
            {
                continue;
            }

            var hasAudio = narration.AudioContent is { Length: > 0 } || !string.IsNullOrWhiteSpace(narration.FileUrl);
            var expectedTextHash = LocalizationTextFingerprint.Hash(translation.Description);
            if (!hasAudio
                || !string.Equals(narration.AudioStatus, "ready", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(narration.ApprovalStatus, "approved", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(narration.TextHash, expectedTextHash, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string ToLanguageName(string code)
    {
        return LocalizationLanguageCatalog.All
            .FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))
            ?.Name ?? code;
    }

    private static string BuildFileName(string poiName, string language, string extension)
    {
        var safeName = new string((poiName ?? "poi")
            .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
            .ToArray());

        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "poi";
        }

        return $"{safeName}-{language}.{extension}";
    }
}

public sealed class ZoneLocalizationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILocalizationJobQueue _queue;
    private readonly ILogger<ZoneLocalizationWorker> _logger;

    public ZoneLocalizationWorker(
        IServiceProvider serviceProvider,
        ILocalizationJobQueue queue,
        ILogger<ZoneLocalizationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var orchestrator = scope.ServiceProvider.GetRequiredService<IZoneLocalizationOrchestrator>();
                await orchestrator.ProcessAsync(job, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to process localization job {@Job}", job);
            }
        }
    }
}

public sealed class LocalizationStartupBackfillService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptions<NarrationGenerationOptions> _options;
    private readonly ILogger<LocalizationStartupBackfillService> _logger;

    public LocalizationStartupBackfillService(
        IServiceProvider serviceProvider,
        IOptions<NarrationGenerationOptions> options,
        ILogger<LocalizationStartupBackfillService> logger)
    {
        _serviceProvider = serviceProvider;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.Enabled)
        {
            return;
        }

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var orchestrator = scope.ServiceProvider.GetRequiredService<IZoneLocalizationOrchestrator>();
            var count = await orchestrator.QueueBackfillAsync(
                new AuthUserResponse
                {
                    Id = Guid.Empty,
                    Username = "system",
                    FullName = "Startup worker",
                    Email = string.Empty,
                    Role = 0,
                    RoleName = "Admin",
                    IsActive = true,
                },
                stoppingToken);

            _logger.LogInformation("Queued startup narration backfill for {PoiCount} POIs.", count);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to queue startup narration backfill.");
        }
    }
}

public sealed class NarrationTtsHealthCheck : IHealthCheck
{
    private readonly IOptions<NarrationGenerationOptions> _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public NarrationTtsHealthCheck(IOptions<NarrationGenerationOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!_options.Value.Enabled)
        {
            return HealthCheckResult.Healthy("Narration generation disabled.");
        }

        try
        {
            if (string.Equals(_options.Value.Provider, "supertonic", StringComparison.OrdinalIgnoreCase))
            {
                var httpClient = _httpClientFactory.CreateClient("supertonic-health");
                using var response = await httpClient.GetAsync("health", cancellationToken);
                return response.IsSuccessStatusCode
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Degraded($"Supertonic returned {(int)response.StatusCode}.");
            }

            var command = string.IsNullOrWhiteSpace(_options.Value.EdgeTtsCommand)
                ? "edge-tts"
                : _options.Value.EdgeTtsCommand.Trim();
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };
            process.StartInfo.ArgumentList.Add("--version");

            if (!process.Start())
            {
                return HealthCheckResult.Unhealthy("Could not start edge-tts.");
            }

            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode == 0
                ? HealthCheckResult.Healthy("Edge TTS is available.")
                : HealthCheckResult.Unhealthy($"edge-tts exited with code {process.ExitCode}.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("Narration TTS is unreachable.", exception);
        }
    }
}

public sealed class TranslationHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    private readonly IOptions<TranslationOptions> _options;

    public TranslationHealthCheck(HttpClient httpClient, IOptions<TranslationOptions> options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var options = _options.Value;
        if (string.IsNullOrWhiteSpace(options.BaseUrl) || string.IsNullOrWhiteSpace(options.Model))
        {
            return HealthCheckResult.Degraded("Translation service is not configured.");
        }

        try
        {
            using var response = await _httpClient.GetAsync("", cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded($"Translation service returned {(int)response.StatusCode}.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("Translation service is unreachable.", exception);
        }
    }
}
