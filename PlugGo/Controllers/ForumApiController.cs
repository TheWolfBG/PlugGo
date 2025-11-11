using Microsoft.AspNetCore.Mvc;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using PlugGo.Services.Forums;

namespace PlugGo.Controllers
{
    [Route("api/forum")]
    [ApiController]
    public class ForumApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IForumService _svc;

        public ForumApiController(ApplicationDbContext db, IForumService svc)
        {
            _db = db;
            _svc = svc;
        }

        // ===== Съобщения в тема (вече връща и authorId, authorIsStaff и показва EDIT време) =====
        [HttpGet("topic/{id}/messages")]
        public async Task<IActionResult> Messages(int id)
        {
            var topic = await _db.ForumTopics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
            if (topic == null || topic.IsDeleted) return NotFound();
            if (!topic.IsApproved &&
                !(User.IsInRole(ForumRoles.Admin) || User.IsInRole(ForumRoles.ForumModerator)))
                return Forbid();

            // всички Admin/ForumModerator userId-та, за да не показваме бан/таймаут върху тях
            var staffIds = await (from ur in _db.UserRoles
                                  join r in _db.Roles on ur.RoleId equals r.Id
                                  where r.Name == ForumRoles.Admin || r.Name == ForumRoles.ForumModerator
                                  select ur.UserId).ToListAsync();

            var posts = await _db.ForumPosts
                .Include(p => p.Attachments)
                .Where(p => p.TopicId == id && !p.IsDeleted)
                .OrderBy(p => p.CreatedUtc).ThenBy(p => p.Id)
                .ToListAsync();

            var data = posts.Select(p => new
            {
                id = p.Id,
                authorId = p.AuthorId,
                authorIsStaff = staffIds.Contains(p.AuthorId), // ⬅ важно за менюто ⋯
                rawContent = p.Content,
                htmlContent = System.Net.WebUtility.HtmlEncode(p.Content).Replace("\n", "<br/>"),
                authorDisplayName = p.AuthorDisplayName,
                // показвай EditedUtc ако има; така Stamp-ът се ъпдейтва визуално
                createdLocal = DateTime.SpecifyKind(p.EditedUtc ?? p.CreatedUtc, DateTimeKind.Utc).ToLocalTime(),
                edited = p.EditedUtc != null,
                canEdit = User.Identity!.IsAuthenticated && p.AuthorId == User.GetUserId(),
                canDelete = User.IsInRole(ForumRoles.Admin) || User.IsInRole(ForumRoles.ForumModerator),
                attachments = p.Attachments.Select(a => new
                {
                    path = a.StoredPath,
                    fileName = a.FileName,
                    isImage = a.IsImage
                })
            });

            return Ok(data);
        }

        // ===== Статус на текущия потребител (таймаут/бан) =====
        [HttpGet("me/status")]
        public async Task<IActionResult> MeStatus()
        {
            var uid = User.GetUserId();
            if (string.IsNullOrEmpty(uid)) return Ok(new { isBanned = false });

            var now = DateTime.UtcNow;
            var ban = await _db.ForumBans
                .Where(b => b.UserId == uid && !b.IsRevoked && (b.ExpiresUtc == null || b.ExpiresUtc > now))
                .OrderByDescending(b => b.CreatedUtc)
                .FirstOrDefaultAsync();

            if (ban == null) return Ok(new { isBanned = false });

            return Ok(new
            {
                isBanned = true,
                isPermanent = ban.ExpiresUtc == null,
                untilUtc = ban.ExpiresUtc,
                reason = ban.Reason
            });
        }
    }
}
