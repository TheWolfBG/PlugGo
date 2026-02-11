using PlugGo.Models.AiAssistant;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PlugGo.Services.AiAssistant
{
    public interface IAiAssistantService
    {
        Task<AiChatResponse> AskAsync(AiChatRequest request, AiUserContext userContext);
        List<string> GetQuickQuestions();
    }
}
