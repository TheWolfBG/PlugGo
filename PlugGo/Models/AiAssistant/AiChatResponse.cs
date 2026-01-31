namespace PlugGo.Models.AiAssistant
{
    public class AiChatResponse
    {
        public string Answer { get; set; } = string.Empty;
        public List<string> Suggestions { get; set; } = new();
        public string? MatchedTopicId { get; set; }
    }
}
