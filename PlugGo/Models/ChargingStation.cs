using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models
{
    public class ChargingStation
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = default!;

        public string? Address { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        public string? OperatorName { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<Connector> Connectors { get; set; } = new();
    }
}
