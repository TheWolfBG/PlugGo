namespace PlugGo.Models
{
    public enum ReservationStatus { Pending, Confirmed, Cancelled, Completed }

    public class Reservation
    {
        public int Id { get; set; }
        public string UserId { get; set; } = default!;  // FK към AspNetUsers
        public int StationId { get; set; }
        public ChargingStation Station { get; set; } = default!;

        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }

        public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    }
}
