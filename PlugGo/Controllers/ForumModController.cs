using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Services;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services.Forums;       // <— това е важно
namespace PlugGo.Controllers

{
    [Authorize(Policy = "CanModerateForum")]
    public class ForumModController : Controller
    {
        private readonly IForumService _svc;
        public ForumModController(IForumService svc) { _svc = svc; }


        public async Task<IActionResult> Queue(string? q, int page = 1)
        {
            var (topics, total) = await _svc.GetTopicsAsync(q, page, 30, includePending: true, CancellationToken.None);
            var pending = topics.Where(t => !t.IsApproved && !t.IsDeleted).ToList();
            ViewBag.Total = pending.Count; return View(pending);
        }


        [HttpPost]
        public async Task<IActionResult> Approve(int id) { await _svc.ApproveTopicAsync(id, User.GetUserId(), CancellationToken.None); return RedirectToAction(nameof(Queue)); }
        [HttpPost]
        public async Task<IActionResult> Lock(int id, bool lockIt) { await _svc.LockTopicAsync(id, lockIt, CancellationToken.None); return Ok(); }
        [HttpPost]
        public async Task<IActionResult> DeleteTopic(int id) { await _svc.SoftDeleteTopicAsync(id, CancellationToken.None); return Ok(); }
        [HttpPost]
        public async Task<IActionResult> DeletePost(long id) { await _svc.DeletePostAsync(id, CancellationToken.None); return Ok(); }
        [HttpPost]
        public async Task<IActionResult> Ban(string userId, int? hours, bool permanent, string? reason)
        { DateTime? exp = permanent ? null : DateTime.UtcNow.AddHours(hours ?? 6); await _svc.BanUserAsync(userId, exp, reason ?? "", User.GetUserId(), CancellationToken.None); return Ok(); }
    }
}
