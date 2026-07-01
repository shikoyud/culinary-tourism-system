public class AdminRejectRequest
{
    public string? Reason { get; set; }
}

public class UpdateAppSettingRequest
{
    public string? Value { get; set; }
}

public class AppSettingDto
{
    public string Key { get; set; } = string.Empty;

    public string? Value { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
