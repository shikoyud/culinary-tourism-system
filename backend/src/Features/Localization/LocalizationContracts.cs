using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

public static class LocalizationLanguageCatalog
{
    public static readonly IReadOnlyList<LocalizationLanguage> All = new List<LocalizationLanguage>
    {
        new("vi", "Vietnamese"),
        new("en", "English"),
        new("ko", "Korean"),
        new("ja", "Japanese"),
        new("ar", "Arabic"),
        new("de", "German"),
        new("el", "Greek"),
        new("es", "Spanish"),
        new("fr", "French"),
        new("id", "Indonesian"),
        new("it", "Italian"),
        new("ru", "Russian"),
    };

    public static bool Contains(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        return All.Any(l => string.Equals(l.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static string NormalizeOrThrow(string language, string message)
    {
        var normalized = language.Trim().ToLowerInvariant();
        if (!Contains(normalized))
        {
            throw new AudioException(message);
        }

        return normalized;
    }
}

public sealed record LocalizationLanguage(string Code, string Name);

public sealed class NarrationGenerationOptions
{
    public bool Enabled { get; set; } = false;
    public string Provider { get; set; } = "edge";
    public string SupertonicBaseUrl { get; set; } = "http://127.0.0.1:8000";
    public string EdgeTtsCommand { get; set; } = "edge-tts";
    public Dictionary<string, string> EdgeVoiceMap { get; set; } = new()
    {
        ["vi"] = "vi-VN-HoaiMyNeural",
        ["en"] = "en-US-JennyNeural",
        ["ko"] = "ko-KR-SunHiNeural",
        ["ja"] = "ja-JP-NanamiNeural",
        ["ar"] = "ar-SA-ZariyahNeural",
        ["de"] = "de-DE-KatjaNeural",
        ["el"] = "el-GR-AthinaNeural",
        ["es"] = "es-ES-ElviraNeural",
        ["fr"] = "fr-FR-DeniseNeural",
        ["id"] = "id-ID-GadisNeural",
        ["it"] = "it-IT-ElsaNeural",
        ["ru"] = "ru-RU-SvetlanaNeural",
    };
    public string DefaultMediaType { get; set; } = "mp3";
    public string DefaultVoiceId { get; set; } = "vi-VN-HoaiMyNeural";
    public string DefaultModel { get; set; } = "supertone";
}

public sealed class TranslationOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
}

public sealed record LocalizationJob(
    LocalizationJobKind Kind,
    Guid PoiId,
    string? Language,
    Guid? NarrationId,
    Guid? RequestedByUserId,
    bool ApproveGeneratedContent,
    bool ForceManualOverride);

public enum LocalizationJobKind
{
    PoiAll,
    PoiLanguage,
    Narration,
}

public sealed class QueueLocalizationRequest
{
    public bool ForceManualOverride { get; set; } = true;
}

public sealed class QueueLocalizationResultDto
{
    public string Scope { get; set; } = string.Empty;
    public Guid? PoiId { get; set; }
    public Guid? NarrationId { get; set; }
    public string? Language { get; set; }
    public string Status { get; set; } = "queued";
    public bool ForceManualOverride { get; set; }
}

public sealed class BackfillLocalizationResultDto
{
    public int QueuedPois { get; set; }
    public string Status { get; set; } = "queued";
}

public sealed class GeneratedAudioAsset
{
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "audio/ogg";
    public string FileExtension { get; set; } = "ogg";
}

public sealed class AudioFileContentDto
{
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "application/octet-stream";
    public string FileName { get; set; } = "audio.bin";
}

public static class LocalizationTextFingerprint
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(
            ' ',
            value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    public static string Hash(string? value)
    {
        var normalized = Normalize(value);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

public interface ITranslationService
{
    Task<string> TranslateAsync(string sourceText, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken);
}

public interface INarrationTtsClient
{
    Task<GeneratedAudioAsset> GenerateAsync(string text, string language, string? voiceId, CancellationToken cancellationToken);
}

public interface ILocalizationJobQueue
{
    ValueTask QueueAsync(LocalizationJob job, CancellationToken cancellationToken = default);
    IAsyncEnumerable<LocalizationJob> ReadAllAsync(CancellationToken cancellationToken);
}

public interface IZoneLocalizationOrchestrator
{
    ValueTask QueuePoiAsync(Guid poiId, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default);
    ValueTask QueuePoiLanguageAsync(Guid poiId, string language, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default);
    ValueTask QueueNarrationAsync(Guid narrationId, AuthUserResponse requestedBy, bool forceManualOverride, CancellationToken cancellationToken = default);
    Task<int> QueueBackfillAsync(AuthUserResponse requestedBy, CancellationToken cancellationToken = default);
    Task ProcessAsync(LocalizationJob job, CancellationToken cancellationToken);
}

public sealed class LocalizationJobQueue : ILocalizationJobQueue
{
    private readonly Channel<LocalizationJob> _channel = Channel.CreateUnbounded<LocalizationJob>();

    public ValueTask QueueAsync(LocalizationJob job, CancellationToken cancellationToken = default)
    {
        return _channel.Writer.WriteAsync(job, cancellationToken);
    }

    public IAsyncEnumerable<LocalizationJob> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
