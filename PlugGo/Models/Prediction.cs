namespace PlugGo.Models
{
    public class Prediction
    {
        public int Id { get; set; }
        public int StationId { get; set; }
        public ChargingStation Station { get; set; } = default!;

        public DateTime TargetDate { get; set; }
        public byte Hour { get; set; }
        public double PredictedLoad { get; set; }
    }
}
