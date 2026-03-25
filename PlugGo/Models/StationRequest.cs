namespace PlugGo.Models   
{
    public enum StationRequestStatus { Pending = 0, Approved = 1, Rejected = 2 }

    public enum StationRequestAction { Create = 0, Update = 1, Delete = 2 }
    public class StationRequest
    {
        public int Id { get; set; }
        public string UserId { get; set; } = "";
        public int? ChargingStationId { get; set; }
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public double Lat { get; set; }
        public double Lng { get; set; }

        public string? OpeningHours { get; set; }
        public decimal? PriceEurPerKwh { get; set; }
        public string? ConnectorTypesCsv { get; set; }
        public string? Description { get; set; }   
        public StationRequestAction Action { get; set; } = StationRequestAction.Create;

        public StationRequestStatus Status { get; set; } = StationRequestStatus.Pending;
        public string? AdminNote { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewedById { get; set; }
        public bool SeenByUser { get; set; } = false;
        public DateTime? UserSeenAt { get; set; }

        public ICollection<StationRequestPhoto> Photos { get; set; } = new List<StationRequestPhoto>();

    }

    public class StationRequestPhoto
    {
        public int Id { get; set; }

        public int StationRequestId { get; set; }
        public StationRequest StationRequest { get; set; } = default!;

        public string FileName { get; set; } = "";
        public string ContentType { get; set; } = "";
        public byte[] ImageData { get; set; } = Array.Empty<byte>();
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}

