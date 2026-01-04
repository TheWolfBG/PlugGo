using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services;
using PlugGo.Services.Forums;

namespace PlugGo.Controllers
{
    [Route("api/forum")]
    [ApiController]
    public class ForumApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IForumService _svc;
        private readonly IContentCensorService _censor;

        public ForumApiController(ApplicationDbContext db, IForumService svc, IContentCensorService censor)
        {
            _db = db;
            _svc = svc;
            _censor = censor;
        }

        // ===== Съобщения в тема (връща роли на автора, edit време и ban статус) =====
        // ✅ НОВО: htmlContent минава през ContentCensorService динамично според ролята на ВИЖДАЩИЯ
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

            // ✅ зрителят има ли привилегия (да вижда думата, маркирана в червено)
            var viewerIsPrivileged =
                User.IsInRole(ForumRoles.Admin) ||
                User.IsInRole(ForumRoles.ForumModerator) ||
                User.IsInRole(ForumRoles.Owner);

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

            // ==== BAN / TIMEOUT статус за авторите (виждат го само мод/админ/owner) ====
            var canSeeBans = viewerIsPrivileged;

            var banMap = new Dictionary<string, Models.Forum.ForumBan?>();
            if (canSeeBans && posts.Count > 0)
            {
                var now = DateTime.UtcNow;
                var authorIds = posts
                    .Select(p => p.AuthorId)
                    .Where(idStr => !string.IsNullOrEmpty(idStr))
                    .Distinct()
                    .ToList();

                var activeBans = await _db.ForumBans
                    .Where(b =>
                        authorIds.Contains(b.UserId) &&
                        !b.IsRevoked &&
                        (b.ExpiresUtc == null || b.ExpiresUtc > now))
                    .OrderByDescending(b => b.CreatedUtc)
                    .ToListAsync();

                foreach (var b in activeBans)
                {
                    // Вземаме най-новия активен бан на потребителя
                    if (!banMap.ContainsKey(b.UserId))
                        banMap[b.UserId] = b;
                }
            }

            // ✅ НОВО: htmlContent се генерира динамично тук
            var result = new List<object>(posts.Count);

            foreach (var p in posts)
            {
                Models.Forum.ForumBan? ban = null;
                if (canSeeBans && banMap.TryGetValue(p.AuthorId, out var found))
                    ban = found;

                // ВИЖДАЩИЯТ определя какво получава в htmlContent:
                // - публичен: ****
                // - привилегирован: думата, но маркирана в <span class="fw-hit">
                var htmlContent = viewerIsPrivileged
                    ? await _censor.RenderPrivilegedHtmlAsync(p.Content)
                    : await _censor.RenderPublicHtmlAsync(p.Content);

                result.Add(new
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

                    rawContent = p.Content, // ✅ raw за edit
                    htmlContent = htmlContent, // ✅ динамичен html

                    authorDisplayName = p.AuthorDisplayName,

                    // показвай EditedUtc ако има; така stamp-ът се ъпдейтва визуално
                    createdLocal = DateTime.SpecifyKind(p.EditedUtc ?? p.CreatedUtc, DateTimeKind.Utc).ToLocalTime(),
                    edited = p.EditedUtc != null,

                    // Авторът може да си редактира
                    canEdit = User.Identity!.IsAuthenticated && p.AuthorId == User.GetUserId(),

                    // Триене: Admin, ForumModerator И Owner
                    canDelete =
                        User.IsInRole(ForumRoles.Admin) ||
                        User.IsInRole(ForumRoles.ForumModerator) ||
                        User.IsInRole(ForumRoles.Owner),

                    // ==== BAN статус за автора – виждат го само модераторите ====
                    authorIsBanned = canSeeBans && ban != null,
                    authorBanIsPermanent = canSeeBans && ban != null && ban!.ExpiresUtc == null,
                    authorBanUntilUtc = canSeeBans && ban != null ? ban!.ExpiresUtc : null,
                    authorBanReason = canSeeBans && ban != null ? ban!.Reason : null,

                    // Вместо path -> ID (ще се тегли през /api/forum/attachment/{id})
                    attachments = p.Attachments.Select(a => new
                    {
                        id = a.Id,
                        fileName = a.FileName,
                        isImage = a.IsImage
                    })
                });
            }

            return Ok(result);
        }

        // ===== Връщане на attachment от базата (изображения/файлове) =====
        [HttpGet("attachment/{id:long}")]
        public async Task<IActionResult> Attachment(long id)
        {
            var att = await _db.ForumAttachments
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (att == null)
                return NotFound();

            return File(att.Data, att.ContentType, att.FileName, enableRangeProcessing: true);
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
