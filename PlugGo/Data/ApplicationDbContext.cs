using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PlugGo.Models;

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


    }
}
