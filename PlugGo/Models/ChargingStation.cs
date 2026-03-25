namespace PlugGo.Models
{
    public enum StationSource { Google = 0, App = 1 }

    public class ChargingStation
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public double Lat { get; set; }
        public double Lng { get; set; }
        public string? Description { get; set; }
        public string? PhotoContentType { get; set; }
        public byte[]? PhotoImageData { get; set; }
        public string? OpeningHours { get; set; }           // "Mon-Fri 9-18; Sat 10-16"
        public string? ConnectorTypesCsv { get; set; }      // "Type2,CCS,CHAdeMO"
        public decimal? PriceEurPerKwh { get; set; }
        public StationSource Source { get; set; } = StationSource.Google;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string OwnerId { get; set; } = string.Empty;
        public bool IsApproved { get; set; } = false;

        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedBy { get; set; }
    }
}
