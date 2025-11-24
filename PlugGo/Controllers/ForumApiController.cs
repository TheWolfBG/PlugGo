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

        // ===== Съобщения в тема (вече връща и authorId, роли на автора и EDIT време) =====
        [HttpGet("topic/{id}/messages")]
        public async Task<IActionResult> Messages(int id)
        {
            var topic = await _db.ForumTopics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
            if (topic == null || topic.IsDeleted) return NotFound();

            // Ако темата не е одобрена, я виждат само Admin, ForumModerator И Owner
            if (!topic.IsApproved &&
                !(User.IsInRole(ForumRoles.Admin) ||
                  User.IsInRole(ForumRoles.ForumModerator) ||
                  User.IsInRole(ForumRoles.Owner)))
            {
                return Forbid();
            }

            // всички Admin/ForumModerator/Owner userId-та и поотделно
            var roleRecords = await (from ur in _db.UserRoles
                                     join r in _db.Roles on ur.RoleId equals r.Id
                                     where r.Name == ForumRoles.Admin
                                        || r.Name == ForumRoles.ForumModerator
                                        || r.Name == ForumRoles.Owner
                                     select new { ur.UserId, r.Name })
                                    .ToListAsync();

            var adminIds = roleRecords
                .Where(x => x.Name == ForumRoles.Admin)
                .Select(x => x.UserId)
                .ToHashSet();

            var modIds = roleRecords
                .Where(x => x.Name == ForumRoles.ForumModerator)
                .Select(x => x.UserId)
                .ToHashSet();

            var ownerIds = roleRecords
                .Where(x => x.Name == ForumRoles.Owner)
                .Select(x => x.UserId)
                .ToHashSet();

            var posts = await _db.ForumPosts
                .Include(p => p.Attachments)
                .Where(p => p.TopicId == id && !p.IsDeleted)
                .OrderBy(p => p.CreatedUtc).ThenBy(p => p.Id)
                .ToListAsync();

            var data = posts.Select(p => new
            {
                id = p.Id,
                authorId = p.AuthorId,

                // роли на автора
                authorIsOwner = ownerIds.Contains(p.AuthorId),
                authorIsAdmin = adminIds.Contains(p.AuthorId),
                authorIsForumModerator = modIds.Contains(p.AuthorId),
                authorIsStaff = ownerIds.Contains(p.AuthorId) ||
                                adminIds.Contains(p.AuthorId) ||
                                modIds.Contains(p.AuthorId),

                rawContent = p.Content,
                htmlContent = System.Net.WebUtility.HtmlEncode(p.Content).Replace("\n", "<br/>"),
                authorDisplayName = p.AuthorDisplayName,

                // показвай EditedUtc ако има; така stamp-ът се ъпдейтва визуално
                createdLocal = DateTime.SpecifyKind(p.EditedUtc ?? p.CreatedUtc, DateTimeKind.Utc).ToLocalTime(),
                edited = p.EditedUtc != null,

                // Авторът може да си редактира
                canEdit = User.Identity!.IsAuthenticated && p.AuthorId == User.GetUserId(),

                // Триене: Admin, ForumModerator И Owner (бекенд-флаг, JS може да го ползва)
                canDelete =
                    User.IsInRole(ForumRoles.Admin) ||
                    User.IsInRole(ForumRoles.ForumModerator) ||
                    User.IsInRole(ForumRoles.Owner),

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
