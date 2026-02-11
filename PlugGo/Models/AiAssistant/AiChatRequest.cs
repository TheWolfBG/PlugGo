namespace PlugGo.Models.AiAssistant
{
    public class AiChatRequest
    {
        public string Message { get; set; } = string.Empty;

        public bool IsQuick { get; set; } // NEW

        public string? ConnectorType { get; set; }
        public bool? IsDc { get; set; }
        public int? PowerKw { get; set; }
    }
}
