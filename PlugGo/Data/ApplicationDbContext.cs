using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PlugGo.Models;
using PlugGo.Models.Forum;

namespace PlugGo.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<ChargingStation> ChargingStations { get; set; }
        public DbSet<Connector> Connectors { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<StationRequest> StationRequests { get; set; }
        public DbSet<StationStatus> StationStatuses { get; set; }
        public DbSet<Prediction> Predictions { get; set; }
        public DbSet<UserProfile> UserProfiles { get; set; }
        public DbSet<StationRequestPhoto> StationRequestPhotos => Set<StationRequestPhoto>();
        public DbSet<AppAsset> AppAssets { get; set; } = default!;

        public DbSet<ForumTopic> ForumTopics => Set<ForumTopic>();
        public DbSet<ForumPost> ForumPosts => Set<ForumPost>();
        public DbSet<ForumBan> ForumBans => Set<ForumBan>();
        public DbSet<ForumAttachment> ForumAttachments => Set<ForumAttachment>();

        public DbSet<ForbiddenWord> ForbiddenWords => Set<ForbiddenWord>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            base.OnModelCreating(b);

            // ---- Индекси за форума
            b.Entity<ForumTopic>().HasIndex(x => new { x.IsApproved, x.IsDeleted, x.LastPostUtc });
            b.Entity<ForumTopic>().HasIndex(x => x.Title);
            b.Entity<ForumPost>().HasIndex(x => new { x.TopicId, x.CreatedUtc });
            b.Entity<ForumBan>().HasIndex(x => new { x.UserId, x.IsRevoked, x.ExpiresUtc });

            b.Entity<ForbiddenWord>().HasIndex(x => new { x.IsActive, x.Word });

            // ---- Decimal precision за Connector (махат warning-ите)
            b.Entity<Connector>()
                .Property(x => x.PowerKW)
                .HasPrecision(18, 3);

            b.Entity<Connector>()
                .Property(x => x.PricePerKWh)
                .HasPrecision(18, 4);

            b.Entity<ChargingStation>()
                .Property(x => x.PriceEurPerKwh)
                .HasPrecision(18, 4);

            b.Entity<StationRequest>()
                .Property(x => x.PriceEurPerKwh)
                .HasPrecision(18, 4);

            // ---- Явно nvarchar(max) за форум текстове
            b.Entity<ForumPost>()
                .Property(x => x.Content)
                .HasColumnType("nvarchar(max)");

            b.Entity<ForumPost>()
                .Property(x => x.RawContent)
                .HasColumnType("nvarchar(max)");

            b.Entity<ForumTopic>()
                .Property(x => x.Body)
                .HasColumnType("nvarchar(max)");

            b.Entity<ForumTopic>()
                .Property(x => x.RawBody)
                .HasColumnType("nvarchar(max)");

            // ---- ForumAttachment.Data -> varbinary(max)
            b.Entity<ForumAttachment>()
                .Property(a => a.Data)
                .HasColumnType("varbinary(max)");
        }
    }
}