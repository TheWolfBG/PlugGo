using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Models;
using PlugGo.Models.AiAssistant;
using PlugGo.Services.AiAssistant;

namespace PlugGo.Controllers
{
    [Route("ai")]
    public class AiAssistantController : Controller
    {
        private readonly IAiAssistantService _ai;
        private readonly ApplicationDbContext _db;

        public AiAssistantController(IAiAssistantService ai, ApplicationDbContext db)
        {
            _ai = ai;
            _db = db;
        }

        [Authorize]
        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] AiChatRequest request)
        {
            var userId = User.GetUserId();

            var profile = await _db.UserProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ApplicationUserId == userId);

            var ctx = BuildContext(profile, userId);

            var result = await _ai.AskAsync(request, ctx);
            return Json(result);
        }

        [HttpGet("quick")]
        public IActionResult Quick()
        {
            return Json(_ai.GetQuickQuestions());
        }

        private AiUserContext BuildContext(UserProfile? p, string userId)
        {
            var ctx = new AiUserContext
            {
                UserId = userId
            };

            if (p == null)
                return ctx;

            ctx.FullName = p.FullName;
            ctx.City = p.City;
            ctx.Language = p.Language;

            ctx.VehicleType = p.VehicleType;
            ctx.VehicleBrand = p.VehicleBrand;
            ctx.VehicleModel = p.VehicleModel;
            ctx.VehicleYear = p.VehicleYear;
            ctx.VehicleTrim = p.VehicleTrim;

            ctx.PreferredConnectors = AiConnectorParser.ParseCsv(p.PreferredConnectorsCsv);

            return ctx;
        }
    }
}
