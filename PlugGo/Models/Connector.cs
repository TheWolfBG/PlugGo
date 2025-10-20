namespace PlugGo.Models
{
    public enum CurrentType { AC = 1, DC = 2 }
    public enum ConnectorType { Type1 = 1, Type2 = 2, CCS = 3, CHAdeMO = 4, Schuko = 5 }

    public class Connector
    {
        public int Id { get; set; }
        public int StationId { get; set; }
        public ChargingStation Station { get; set; } = default!;

        public ConnectorType Type { get; set; }
        public CurrentType Current { get; set; }
        public decimal PowerKW { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal? PricePerKWh { get; set; }
    }
}
