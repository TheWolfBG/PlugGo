using PlugGo.Models.AiAssistant;

namespace PlugGo.Services.AiAssistant
{
    public interface IAiAssistantService
    {
        Task<AiChatResponse> AskAsync(AiChatRequest request);
        IReadOnlyList<string> GetQuickQuestions();
    }
}
