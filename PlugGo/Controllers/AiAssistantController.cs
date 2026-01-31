using Microsoft.AspNetCore.Mvc;
using PlugGo.Models.AiAssistant;
using PlugGo.Services.AiAssistant;

namespace PlugGo.Controllers
{
    [Route("ai")]
    public class AiAssistantController : Controller
    {
        private readonly IAiAssistantService _ai;

        public AiAssistantController(IAiAssistantService ai)
        {
            _ai = ai;
        }

        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] AiChatRequest request)
        {
            var result = await _ai.AskAsync(request);
            return Json(result);
        }

        [HttpGet("quick")]
        public IActionResult Quick()
        {
            return Json(_ai.GetQuickQuestions());
        }
    }
}
