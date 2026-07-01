public interface IAnalyticsService
{
    Task<AnalyticsCollectResponse> CollectAsync(AnalyticsEventBatchRequest request);
    Task<AnalyticsOverviewDto> GetOverviewAsync();
    Task<IReadOnlyList<AnalyticsTrafficPointDto>> GetTrafficAsync(AnalyticsQuery query);
    Task<IReadOnlyList<PoiAnalyticsDto>> GetPoiAnalyticsAsync(AnalyticsQuery query);
    Task<IReadOnlyList<PoiListenAnalyticsDto>> GetPoiListenAnalyticsAsync(AnalyticsQuery query);
    Task<ShopAnalyticsDto> GetShopAnalyticsAsync(Guid shopId, AuthUserResponse user);
    Task<IReadOnlyList<HeatmapPointDto>> GetHeatmapAsync(AnalyticsQuery query);
    Task<IReadOnlyList<QrAnalyticsDto>> GetQrAnalyticsAsync(AnalyticsQuery query);
    Task<IReadOnlyList<QrScanEventDto>> GetQrScanEventsAsync(AnalyticsQuery query);
    Task<IReadOnlyList<QrDeviceSessionDto>> GetQrDeviceSessionsAsync(AnalyticsQuery query);
    Task<IReadOnlyList<QrLiveLocationDto>> GetQrLiveLocationsAsync(AnalyticsQuery query);
    Task<QrLocationOverviewDto> GetQrLocationOverviewAsync(AnalyticsQuery query);
    Task<IReadOnlyList<PoiVisitAnalyticsDto>> GetPoiVisitAnalyticsAsync(AnalyticsQuery query);
    Task<QrRouteAnalyticsResponse> GetQrRouteAnalyticsAsync(AnalyticsQuery query);
    Task<string> ExportCsvAsync(string? type);
}
