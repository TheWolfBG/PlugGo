using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services.Forums;
using System.Net;

namespace PlugGo.Controllers
{
    [Authorize]
    public class ForumController : Controller
    {
        private readonly IForumService _svc;

        public ForumController(IForumService svc)
        {
            _svc = svc;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index(string? q, int page = 1, int pageSize = 20)
        {
            // Owner има пълни права – вижда и чакащите за одобрение теми
            var includePending =
                User.IsInRole(ForumRoles.Admin) ||
                User.IsInRole(ForumRoles.ForumModerator) ||
                User.IsInRole(ForumRoles.Owner);

            var (topics, total) = await _svc.GetTopicsAsync(q, page, pageSize, includePending, CancellationToken.None);

            ViewBag.Query = q;
            ViewBag.Page = page;
            ViewBag.Total = total;
            ViewBag.PageSize = pageSize;

            return View(topics);
        }

        [HttpGet]
        public IActionResult Create() => View();

        public class CreateTopicVm
        {
            public string Title { get; set; } = string.Empty;
            public string Body { get; set; } = string.Empty;
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateTopicVm vm)
        {
            if (string.IsNullOrWhiteSpace(vm.Title) || string.IsNullOrWhiteSpace(vm.Body))
            {
                ModelState.AddModelError("", "Попълни заглавие и описание");
                return View(vm);
            }

            var id = await _svc.CreateTopicAsync(
                User.GetUserId(),
                User.GetDisplayName(),
                vm.Title,
                vm.Body,
                CancellationToken.None);

            TempData["Info"] = "Темата е изпратена за одобрение.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [AllowAnonymous]
        public async Task<IActionResult> Details(int id)
        {
            var t = await _svc.GetTopicAsync(id);
            if (t == null || t.IsDeleted)
                return NotFound();

            // Ако темата не е одобрена – виждат я:
            // Admin, ForumModerator, Owner или авторът
            if (!t.IsApproved &&
                !(User.IsInRole(ForumRoles.Admin) ||
                  User.IsInRole(ForumRoles.ForumModerator) ||
                  User.IsInRole(ForumRoles.Owner) ||
                  t.AuthorId == User.GetUserId()))
            {
                return Forbid();
            }

            return View(t);
        }

        [HttpPost]
        public async Task<IActionResult> PostMessage(int topicId, string content, List<IFormFile>? files)
        {
            if (await _svc.IsUserBannedAsync(User.GetUserId(), CancellationToken.None))
                return BadRequest("Блокиран профил.");

            var fileStreams = new List<(Stream, string, string, long)>();

            if (files != null)
            {
                var allowed = new[]
                {
                    "image/",
                    "application/pdf",
                    "application/vnd.openxmlformats-officedocument",
                    "text/plain",
                    "application/msword",
                    "application/vnd.ms-excel",
                    "application/zip"
                };

                foreach (var f in files)
                {
                    if (f.Length == 0) continue;

                    if (!(allowed.Any(a => f.ContentType.StartsWith(a)) ||
                          f.ContentType == "application/vnd.openxmlformats-officedocument.wordprocessingml.document"))
                        continue;

                    fileStreams.Add((f.OpenReadStream(), f.FileName, f.ContentType, f.Length));
                }
            }

            var post = await _svc.CreatePostAsync(
                topicId,
                User.GetUserId(),
                User.GetDisplayName(),
                content,
                fileStreams,
                CancellationToken.None);

            // Връщаме същия формат като API /messages, за да апенднем веднага в клиента
            var payload = new
            {
                id = post.Id,
                rawContent = post.Content,
                htmlContent = WebUtility.HtmlEncode(post.Content).Replace("\n", "<br/>"),
                authorDisplayName = post.AuthorDisplayName,
                createdLocal = DateTime.SpecifyKind(post.CreatedUtc, DateTimeKind.Utc).ToLocalTime(),
                edited = post.EditedUtc != null,

                // авторът току-що го е пуснал – той може да редактира
                canEdit = true,

                // триене: Admin, ForumModerator И Owner
                canDelete =
                    User.IsInRole(ForumRoles.Admin) ||
                    User.IsInRole(ForumRoles.ForumModerator) ||
                    User.IsInRole(ForumRoles.Owner),

                // файловете вече са записани; може да върнем и тях при нужда
                attachments = Array.Empty<object>()
            };

            return Ok(payload);
        }

        [HttpPost]
        public async Task<IActionResult> EditMessage(long id, string content)
        {
            var p = await _svc.EditPostAsync(id, User.GetUserId(), content, CancellationToken.None);
            return p == null ? Forbid() : Ok();
        }
        [Authorize]
        public async Task<IActionResult> MyTopics()
        {
            var userId = User.GetUserId();

            // Взимаме ВСИЧКИ теми на потребителя (вкл. неодобрени/изтрити)
            var (topics, _) = await _svc.GetTopicsAsync(
                q: null,
                page: 1,
                pageSize: 200,
                includePending: true,
                CancellationToken.None);

            var mine = topics
                .Where(t => t.AuthorId == userId)
                .OrderByDescending(t => t.CreatedUtc)
                .ToList();

            return View(mine);
        }
    }
}
