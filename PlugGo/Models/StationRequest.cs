namespace PlugGo.Models
{
    public enum RequestStatus { Pending, Approved, Rejected }

    public class StationRequest
    {
        public int Id { get; set; }
        public string RequestedByUserId { get; set; } = default!;
        public string Name { get; set; } = default!;
        public string? Address { get; set; }
        public double Lat { get; set; }
        public double Lng { get; set; }

        public string? Notes { get; set; }
        public RequestStatus Status { get; set; } = RequestStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
