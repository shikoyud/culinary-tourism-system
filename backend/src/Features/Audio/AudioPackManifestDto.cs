public class AudioPackManifestDto
{
    public string? Language { get; set; }

    public DateTime GeneratedAt { get; set; }

    public IReadOnlyList<AudioPackItemDto> Items { get; set; } = Array.Empty<AudioPackItemDto>();
}

public class AudioPackItemDto
{
    public Guid NarrationId { get; set; }

    public Guid PoiId { get; set; }

    public string PoiName { get; set; } = string.Empty;

    public string? Language { get; set; }

    public string? FileUrl { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
