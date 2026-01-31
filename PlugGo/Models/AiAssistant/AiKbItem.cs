namespace PlugGo.Models.AiAssistant
{
    public class AiKbItem
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
        public string Answer { get; set; } = string.Empty;
    }
}
