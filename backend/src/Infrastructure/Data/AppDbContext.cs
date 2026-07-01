using Microsoft.EntityFrameworkCore;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Shop> Shops { get; set; }
    public DbSet<UserShop> UserShops { get; set; }
    public DbSet<PoiHour> PoiHours { get; set; }
    public DbSet<Poi> Pois { get; set; }
    public DbSet<ZoneTranslation> ZoneTranslations { get; set; }
    public DbSet<Narration> Narrations { get; set; }
    public DbSet<Tour> Tours { get; set; }
    public DbSet<TourZone> TourZones { get; set; }
    public DbSet<TourTranslation> TourTranslations { get; set; }
    public DbSet<GuestFavorite> GuestFavorites { get; set; }
    public DbSet<Review> Reviews { get; set; }
    public DbSet<QrDeepLink> QrDeepLinks { get; set; }
    public DbSet<QrScanEvent> QrScanEvents { get; set; }
    public DbSet<QrLocationSession> QrLocationSessions { get; set; }
    public DbSet<QrLocationSample> QrLocationSamples { get; set; }
    public DbSet<PoiVisitEvent> PoiVisitEvents { get; set; }
    public DbSet<AnalyticsEvent> AnalyticsEvents { get; set; }
    public DbSet<AppSetting> AppSettings { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<Shop>(entity =>
        {
            entity.ToTable("Shops");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired();
        });

        modelBuilder.Entity<UserShop>(entity =>
        {
            entity.ToTable("UserShops");
            entity.HasKey(e => new { e.UserId, e.ShopId });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
            entity.HasOne(e => e.Shop).WithMany(e => e.UserShops).HasForeignKey(e => e.ShopId);
        });

        modelBuilder.Entity<PoiHour>(entity =>
        {
            entity.ToTable("PoiHours");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.PoiId, e.DayOfWeek }).IsUnique();
            entity.HasOne(e => e.Poi).WithMany(e => e.Hours).HasForeignKey(e => e.PoiId);
        });

        modelBuilder.Entity<Poi>(entity =>
        {
            entity.ToTable("Zones");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired();
            entity.Property(e => e.Latitude).HasColumnType("decimal");
            entity.Property(e => e.Longitude).HasColumnType("decimal");
            entity.Property(e => e.ImageContent).HasColumnType("bytea");
            entity.HasOne(e => e.Shop).WithMany(e => e.Pois).HasForeignKey(e => e.ShopId);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedByUserId);
        });

        modelBuilder.Entity<ZoneTranslation>(entity =>
        {
            entity.ToTable("ZoneTranslations");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ZoneId, e.Language }).IsUnique();
            entity.HasOne(e => e.Poi).WithMany(e => e.Translations).HasForeignKey(e => e.ZoneId);
        });

        modelBuilder.Entity<Narration>(entity =>
        {
            entity.ToTable("Narrations");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ZoneId, e.Language }).IsUnique();
            entity.Property(e => e.AudioContent).HasColumnType("bytea");
            entity.Property(e => e.IsManualOverride).HasDefaultValue(false);
            entity.HasOne(e => e.Poi).WithMany(e => e.Narrations).HasForeignKey(e => e.ZoneId);
        });

        modelBuilder.Entity<Tour>(entity =>
        {
            entity.ToTable("Tours");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired();
        });

        modelBuilder.Entity<TourZone>(entity =>
        {
            entity.ToTable("TourZones");
            entity.HasKey(e => new { e.TourId, e.ZoneId });
            entity.HasOne(e => e.Tour).WithMany(e => e.TourZones).HasForeignKey(e => e.TourId);
            entity.HasOne(e => e.Poi).WithMany(e => e.TourZones).HasForeignKey(e => e.ZoneId);
        });

        modelBuilder.Entity<TourTranslation>(entity =>
        {
            entity.ToTable("TourTranslations");
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Tour).WithMany(e => e.Translations).HasForeignKey(e => e.TourId);
        });

        modelBuilder.Entity<GuestFavorite>(entity =>
        {
            entity.ToTable("GuestFavorites");
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Poi).WithMany(e => e.GuestFavorites).HasForeignKey(e => e.ZoneId);
        });

        modelBuilder.Entity<Review>(entity =>
        {
            entity.ToTable("Reviews");
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Poi).WithMany(e => e.Reviews).HasForeignKey(e => e.ZoneId);
        });

        modelBuilder.Entity<QrDeepLink>(entity =>
        {
            entity.ToTable("QrDeepLinks");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.TargetType, e.TargetId }).IsUnique();
            entity.Property(e => e.TokenHash).IsRequired();
        });

        modelBuilder.Entity<QrScanEvent>(entity =>
        {
            entity.ToTable("QrScanEvents");
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.QrCode).WithMany(e => e.ScanEvents).HasForeignKey(e => e.QrCodeId);
        });

        modelBuilder.Entity<QrLocationSession>(entity =>
        {
            entity.ToTable("QrLocationSessions");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.QrScanEventId).IsUnique();
            entity.HasIndex(e => e.TrackingTokenHash).IsUnique();
            entity.Property(e => e.TrackingTokenHash).IsRequired();
            entity.Property(e => e.Status).IsRequired();
            entity.HasOne(e => e.QrScanEvent).WithOne(e => e.LocationSession).HasForeignKey<QrLocationSession>(e => e.QrScanEventId);
        });

        modelBuilder.Entity<QrLocationSample>(entity =>
        {
            entity.ToTable("QrLocationSamples");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.LocationSessionId, e.CreatedAt });
            entity.Property(e => e.Latitude).HasColumnType("decimal(9,6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9,6)");
            entity.HasOne(e => e.LocationSession).WithMany(e => e.Samples).HasForeignKey(e => e.LocationSessionId);
        });

        modelBuilder.Entity<PoiVisitEvent>(entity =>
        {
            entity.ToTable("PoiVisitEvents");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.LocationSessionId, e.PoiId }).IsUnique();
            entity.HasOne(e => e.LocationSession).WithMany(e => e.PoiVisits).HasForeignKey(e => e.LocationSessionId);
            entity.HasOne(e => e.Poi).WithMany(e => e.VisitEvents).HasForeignKey(e => e.PoiId);
            entity.HasOne(e => e.LocationSample).WithMany(e => e.PoiVisits).HasForeignKey(e => e.LocationSampleId);
        });

        modelBuilder.Entity<AnalyticsEvent>(entity =>
        {
            entity.ToTable("AnalyticsEvents");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Type).IsRequired();
            entity.HasIndex(e => new { e.Type, e.OccurredAt });
            entity.HasIndex(e => new { e.PoiId, e.OccurredAt });
        });

        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.ToTable("AppSettings");
            entity.HasKey(e => e.Key);
        });
    }
}
