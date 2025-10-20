namespace PlugGo.Models
{
    public class StationStatus
    {
        public int Id { get; set; }
        public int StationId { get; set; }
        public ChargingStation Station { get; set; } = default!;

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public int AvailableConnectors { get; set; }
        public int QueueLength { get; set; }
    }
}
