namespace PlugGo.Models.AiAssistant
{
    public class AiRouteResult
    {
        public string Category { get; set; } = "EV_CHARGING"; // PROFILE / EV_CHARGING / OFFTOPIC
        public bool WantsProfileAnswer { get; set; }
        public string? ProfileField { get; set; } // car/name/city/connectors
        public bool IsAboutPlugGo { get; set; }
    }
}
