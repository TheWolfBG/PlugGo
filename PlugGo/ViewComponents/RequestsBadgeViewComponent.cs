using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;

namespace PlugGo.ViewComponents
{
    public class RequestsBadgeViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _um;

        public RequestsBadgeViewComponent(ApplicationDbContext db, UserManager<IdentityUser> um)
        {
            _db = db;
            _um = um;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            if (!(User?.Identity?.IsAuthenticated ?? false))
                return View(0);

            // DEBUG: ако подадеш ?debugBadge=1 в URL, форсираме 7
            if (HttpContext.Request.Query.TryGetValue("debugBadge", out var dbg) && dbg == "1")
                return View(7);

            var uid = _um.GetUserId(HttpContext.User)!;

            var count = await _db.StationRequests
                .AsNoTracking()
                .Where(r => r.UserId == uid
                            && r.Status != PlugGo.Models.StationRequestStatus.Pending
                            && !r.SeenByUser)
                .CountAsync();

            return View(count);
        }
    }
}
