using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services.Forums;

namespace PlugGo.Controllers
{
    // ViewModel за списъка с банове/таймаути
    public class ForumBanListItemVm
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;
        public string? UserEmail { get; set; }
        public string? UserName { get; set; }

        public string? Reason { get; set; }

        public DateTime CreatedUtc { get; set; }
        public DateTime? ExpiresUtc { get; set; }
        public bool IsRevoked { get; set; }

        public string? IssuedByEmail { get; set; }

        public bool IsActive { get; set; }

        public bool IsPermanent => !IsRevoked && ExpiresUtc == null;
    }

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

        // ✅ НОВО: брояч на чакащите теми (за badge в менюто)
        [HttpGet]
        public async Task<IActionResult> PendingTopicsCount()
        {
            var count = await _db.ForumTopics
                .AsNoTracking()
                .Where(t => !t.IsApproved && !t.IsDeleted)
                .CountAsync();

            return Json(new { count });
        }

        // =========================
        // АРХИВ НА ИЗТРИТИТЕ ТЕМИ
        // =========================
        public async Task<IActionResult> Deleted(string? q)
        {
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

            return View(list);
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

        [HttpPost]
        public async Task<IActionResult> DeleteTopic(int id)
        {
            await _svc.SoftDeleteTopicAsync(id, CancellationToken.None);
            return Ok();
        }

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

        // Използва се от JS-а във форума
        [HttpPost]
        public async Task<IActionResult> Ban(string userId, int? hours, bool permanent, string? reason)
        {
            try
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
            catch (InvalidOperationException ex)
            {
                // HTTP 400 – front-end може да покаже msg, ако искаш по-нататък
                return BadRequest(ex.Message);
            }
        }

        // =========================
        // ПАНЕЛ ЗА БАНОВЕ / ТАЙМАУТИ
        // =========================

        public async Task<IActionResult> Bans(string scope = "active", string? q = null)
        {
            var now = DateTime.UtcNow;

            var bansQuery = _db.ForumBans
                .AsNoTracking()
                .AsQueryable();

            scope = (scope ?? "active").ToLowerInvariant();

            switch (scope)
            {
                case "expired":
                    bansQuery = bansQuery.Where(b =>
                        !b.IsRevoked &&
                        b.ExpiresUtc != null &&
                        b.ExpiresUtc <= now);
                    break;

                case "revoked":
                    bansQuery = bansQuery.Where(b => b.IsRevoked);
                    break;

                case "all":
                    break;

                default: // active
                    bansQuery = bansQuery.Where(b =>
                        !b.IsRevoked &&
                        (b.ExpiresUtc == null || b.ExpiresUtc > now));
                    scope = "active";
                    break;
            }

            var list = await (
                from b in bansQuery
                join u in _db.Users on b.UserId equals u.Id into userJoin
                from u in userJoin.DefaultIfEmpty()
                join m in _db.Users on b.IssuedById equals m.Id into modJoin
                from m in modJoin.DefaultIfEmpty()
                orderby b.CreatedUtc descending
                select new ForumBanListItemVm
                {
                    Id = b.Id,
                    UserId = b.UserId,
                    UserEmail = u != null ? u.Email : null,
                    UserName = u != null ? u.UserName : null,
                    Reason = b.Reason,
                    CreatedUtc = b.CreatedUtc,
                    ExpiresUtc = b.ExpiresUtc,
                    IsRevoked = b.IsRevoked,
                    IssuedByEmail = m != null ? m.Email : null,
                    IsActive = !b.IsRevoked && (b.ExpiresUtc == null || b.ExpiresUtc > now)
                })
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                list = list
                    .Where(x =>
                        (!string.IsNullOrEmpty(x.UserEmail) && x.UserEmail.ToLower().Contains(term)) ||
                        (!string.IsNullOrEmpty(x.UserName) && x.UserName.ToLower().Contains(term)) ||
                        (!string.IsNullOrEmpty(x.Reason) && x.Reason.ToLower().Contains(term)))
                    .ToList();
            }

            ViewBag.Scope = scope;
            ViewBag.Query = q ?? string.Empty;

            return View(list);
        }

        [HttpPost]
        public async Task<IActionResult> Unban(int id)
        {
            await _svc.UnbanUserAsync(id, CancellationToken.None);
            TempData["Info"] = "Банът беше премахнат.";
            return RedirectToAction(nameof(Bans), new { scope = "active" });
        }

        [HttpPost]
        public async Task<IActionResult> ChangeBanExpiry(int id, int? hours, bool makePermanent = false, string? scope = "active", string? q = null)
        {
            var ban = await _db.ForumBans.FirstOrDefaultAsync(b => b.Id == id);
            if (ban == null) return NotFound();

            var now = DateTime.UtcNow;

            if (makePermanent)
            {
                // Този запис става пермабан.
                ban.ExpiresUtc = null;
                ban.IsRevoked = false;

                // Всички други активни банове/таймаути за същия потребител ги ревокираме.
                var others = await _db.ForumBans
                    .Where(b =>
                        b.UserId == ban.UserId &&
                        b.Id != ban.Id &&
                        !b.IsRevoked &&
                        (b.ExpiresUtc == null || b.ExpiresUtc > now))
                    .ToListAsync();

                foreach (var b in others)
                    b.IsRevoked = true;
            }
            else
            {
                if (!hours.HasValue || hours.Value <= 0)
                {
                    TempData["Error"] = "Въведи валиден брой часове (> 0).";
                    return RedirectToAction(nameof(Bans), new { scope, q });
                }

                var baseTime = ban.ExpiresUtc.HasValue && ban.ExpiresUtc.Value > now
                    ? ban.ExpiresUtc.Value
                    : now;

                ban.ExpiresUtc = baseTime.AddHours(hours.Value);
                ban.IsRevoked = false;
            }

            await _db.SaveChangesAsync();
            TempData["Info"] = "Банът беше обновен успешно.";
            return RedirectToAction(nameof(Bans), new { scope, q });
        }
    }
}
