namespace PlugGo.Models
{
    public class UserProfile
    {
        public int Id { get; set; }
        public string ApplicationUserId { get; set; } = default!;
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? CarModel { get; set; }

        public string? City { get; set; }
        public string? Language { get; set; } // "bg" / "en"
        public string? Bio { get; set; }

        public string? VehicleType { get; set; } // "EV" / "PHEV" / "Hybrid"
        public string? VehicleBrand { get; set; }
        public string? VehicleModel { get; set; }
        public int? VehicleYear { get; set; }
        public string? VehicleTrim { get; set; }

        // Пример: "Type2,CCS,CHAdeMO"
        public string? PreferredConnectorsCsv { get; set; }

        public byte[]? ProfilePhotoData { get; set; }
        public string? ProfilePhotoContentType { get; set; } // image/jpeg, image/png
        public string? ProfilePhotoFileName { get; set; }
        public DateTime? ProfilePhotoUploadedUtc { get; set; }

    }
}
