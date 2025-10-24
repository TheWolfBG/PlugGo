namespace PlugGo.Models
{
    public class StationMapDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Address { get; set; }
        public double Lat { get; set; }
        public double Lng { get; set; }
        public string? OperatorName { get; set; }

        // агрегирано от конекторите
        public string[] ConnectorTypes { get; set; } = Array.Empty<string>();
        public string[] Currents { get; set; } = Array.Empty<string>(); // AC/DC
        public decimal MinPowerKw { get; set; }
        public decimal MaxPowerKw { get; set; }

        // от последния статус (ако има)
        public bool IsAvailable { get; set; }
        public int? QueueLength { get; set; }
    }
}
