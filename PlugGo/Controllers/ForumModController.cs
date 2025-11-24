using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services;
using PlugGo.Services.Forums;

namespace PlugGo.Controllers
{
    [Authorize(Policy = "CanModerateForum")]
    public class ForumModController : Controller
    {
        private readonly IForumService _svc;
        private readonly ApplicationDbContext _db;

        public ForumModController(IForumService svc, ApplicationDbContext db)
        {
            _svc = svc;
            _db = db;
        }

        // =========================
        // ОПАШКА ЗА ОДОБРЕНИЕ
        // =========================
        public async Task<IActionResult> Queue(string? q, int page = 1)
        {
            var (topics, total) = await _svc.GetTopicsAsync(
                q,
                page,
                30,
                includePending: true,
                CancellationToken.None);

            var pending = topics
                .Where(t => !t.IsApproved && !t.IsDeleted)
                .ToList();

            ViewBag.Total = pending.Count;
            return View(pending);
        }

        // =========================
        // АРХИВ НА ИЗТРИТИТЕ ТЕМИ
        // =========================
        public async Task<IActionResult> Deleted(string? q)
        {
            // директно от базата – само IsDeleted = true
            var query = _db.ForumTopics
                .AsNoTracking()
                .Where(t => t.IsDeleted);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var lower = q.Trim().ToLower();
                query = query.Where(t =>
                    t.Title.ToLower().Contains(lower) ||
                    (t.Body != null && t.Body.ToLower().Contains(lower)) ||
                    (t.AuthorDisplayName != null && t.AuthorDisplayName.ToLower().Contains(lower)));
            }

            var list = await query
                .OrderByDescending(t => t.LastPostUtc ?? t.CreatedUtc)
                .ToListAsync();

            ViewBag.Query = q;
            ViewBag.Total = list.Count;

            return View(list); // Views/ForumMod/Deleted.cshtml
        }

        // =========================
        // МОДЕРАЦИОННИ ДЕЙСТВИЯ
        // =========================

        [HttpPost]
        public async Task<IActionResult> Approve(int id)
        {
            await _svc.ApproveTopicAsync(id, User.GetUserId(), CancellationToken.None);
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> Lock(int id, bool lockIt)
        {
            await _svc.LockTopicAsync(id, lockIt, CancellationToken.None);
            return Ok();
        }

        // "Меко" изтриване на тема (отива в архива)
        [HttpPost]
        public async Task<IActionResult> DeleteTopic(int id)
        {
            await _svc.SoftDeleteTopicAsync(id, CancellationToken.None);
            return Ok();
        }

        // ✅ ВЪЗСТАНОВЯВАНЕ НА ТЕМА ОТ АРХИВА
        [HttpPost]
        public async Task<IActionResult> RestoreTopic(int id)
        {
            var topic = await _db.ForumTopics.FirstOrDefaultAsync(t => t.Id == id);
            if (topic == null) return NotFound();

            topic.IsDeleted = false;
            await _db.SaveChangesAsync();

            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> DeletePost(long id)
        {
            await _svc.DeletePostAsync(id, CancellationToken.None);
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> Ban(string userId, int? hours, bool permanent, string? reason)
        {
            DateTime? exp = permanent ? null : DateTime.UtcNow.AddHours(hours ?? 6);
            await _svc.BanUserAsync(
                userId,
                exp,
                reason ?? string.Empty,
                User.GetUserId(),
                CancellationToken.None);

            return Ok();
        }
    }
}
