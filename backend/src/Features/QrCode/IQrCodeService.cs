public interface IQrCodeService
{
    Task<QrCodeCreatedDto> CreateAsync(CreateQrCodeRequest request);
    Task<QrCodeDto> CreateForPoiAsync(Guid poiId, string label, bool isActive);
    Task<QrCodeDto?> GetForTargetAsync(string targetType, Guid targetId);
    Task SetTargetActiveAsync(string targetType, Guid targetId, bool isActive);
    Task<PagedResponse<QrCodeDto>> GetAsync(QrCodeQuery query);
    Task<QrCodeDto> GetByIdAsync(Guid id);
    Task<QrScanResponse> ScanAsync(ScanQrCodeRequest request);
    Task<QrLocationSampleResponse> RecordLocationAsync(QrLocationSampleRequest request);
    Task UpdateLocationStatusAsync(QrLocationStatusRequest request);
    Task<QrCodeDto> SetActiveAsync(Guid id, bool isActive);
    Task<QrCodeCreatedDto> RegenerateAsync(Guid id);
    Task DeleteAsync(Guid id);
}
