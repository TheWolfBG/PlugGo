namespace PlugGo.Models.AiAssistant
{
    public class AiUserContext
    {
        public string? UserId { get; set; }

        public string? FullName { get; set; }
        public string? City { get; set; }
        public string? Language { get; set; }

        public string? VehicleType { get; set; }   // EV / PHEV / Hybrid (optional)
        public string? VehicleBrand { get; set; }
        public string? VehicleModel { get; set; }
        public int? VehicleYear { get; set; }
        public string? VehicleTrim { get; set; }

        public List<string> PreferredConnectors { get; set; } = new();

        public bool HasAnyVehicleData()
        {
            return !string.IsNullOrWhiteSpace(VehicleType)
                || !string.IsNullOrWhiteSpace(VehicleBrand)
                || !string.IsNullOrWhiteSpace(VehicleModel)
                || VehicleYear.HasValue
                || !string.IsNullOrWhiteSpace(VehicleTrim)
                || PreferredConnectors.Count > 0;
        }
    }
}
