using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
const string FrontendDevCorsPolicy = "FrontendDev";

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.Configure<NarrationGenerationOptions>(builder.Configuration.GetSection("NarrationGeneration"));
builder.Services.Configure<TranslationOptions>(builder.Configuration.GetSection("Translation"));
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendDevCorsPolicy, policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:5173",
                "http://192.168.100.8:5173"
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPoiService, PoiService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IShopService, ShopService>();
builder.Services.AddScoped<IAudioService, AudioService>();
builder.Services.AddScoped<ITourService, TourService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();
builder.Services.AddScoped<IQrCodeService, QrCodeService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddSingleton<ILocalizationJobQueue, LocalizationJobQueue>();
builder.Services.AddScoped<IZoneLocalizationOrchestrator, ZoneLocalizationOrchestrator>();
builder.Services.AddHostedService<ZoneLocalizationWorker>();
builder.Services.AddHostedService<LocalizationStartupBackfillService>();
builder.Services.AddHttpClient<ITranslationService, OpenAiTranslationService>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IConfiguration>().GetSection("Translation").Get<TranslationOptions>() ?? new TranslationOptions();
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(AppendTrailingSlash(options.BaseUrl));
    }
});
var narrationOptions = builder.Configuration.GetSection("NarrationGeneration").Get<NarrationGenerationOptions>() ?? new NarrationGenerationOptions();
if (string.Equals(narrationOptions.Provider, "supertonic", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddHttpClient<INarrationTtsClient, SupertonicClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<IConfiguration>().GetSection("NarrationGeneration").Get<NarrationGenerationOptions>() ?? new NarrationGenerationOptions();
        if (!string.IsNullOrWhiteSpace(options.SupertonicBaseUrl))
        {
            client.BaseAddress = new Uri(AppendTrailingSlash(options.SupertonicBaseUrl));
        }
    });
}
else
{
    builder.Services.AddScoped<INarrationTtsClient, EdgeTtsClient>();
}
builder.Services.AddHttpClient("supertonic-health", (serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IConfiguration>().GetSection("NarrationGeneration").Get<NarrationGenerationOptions>() ?? new NarrationGenerationOptions();
    if (!string.IsNullOrWhiteSpace(options.SupertonicBaseUrl))
    {
        client.BaseAddress = new Uri(AppendTrailingSlash(options.SupertonicBaseUrl));
    }
});
builder.Services.AddHttpClient<TranslationHealthCheck>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IConfiguration>().GetSection("Translation").Get<TranslationOptions>() ?? new TranslationOptions();
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(AppendTrailingSlash(options.BaseUrl));
    }
});
builder.Services
    .AddHealthChecks()
    .AddCheck<NarrationTtsHealthCheck>("tts", failureStatus: HealthStatus.Degraded)
    .AddCheck<TranslationHealthCheck>("translation", failureStatus: HealthStatus.Degraded);
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
app.MapOpenApi();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors(FrontendDevCorsPolicy);
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

static string AppendTrailingSlash(string url)
{
    return url.EndsWith("/") ? url : $"{url}/";
}
