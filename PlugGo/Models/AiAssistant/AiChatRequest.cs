namespace PlugGo.Models.AiAssistant
{
    public class AiChatRequest
    {
        public string Message { get; set; } = string.Empty;

        public string? ConnectorType { get; set; }
        public bool? IsDc { get; set; }
        public int? PowerKw { get; set; }
    }
}
