using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Infrastructure.Auth;
using PlugGo.Services;
using PlugGo.Services.Forums;
using System.Net;

namespace PlugGo.Controllers
{
    [Authorize]
    public class ForumController : Controller
    {
        private readonly IForumService _svc;
        private readonly IContentCensorService _censor;

        public ForumController(IForumService svc, IContentCensorService censor)
        {
            _svc = svc;
            _censor = censor;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index(string? q, int page = 1, int pageSize = 20)
        {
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

            var canModerate =
                User.IsInRole(ForumRoles.Admin) ||
                User.IsInRole(ForumRoles.ForumModerator) ||
                User.IsInRole(ForumRoles.Owner);

            // ✅ динамичен HTML според ролята
            var html = canModerate
                ? await _censor.RenderPrivilegedHtmlAsync(post.RawContent)
                : await _censor.RenderPublicHtmlAsync(post.RawContent);

            var payload = new
            {
                id = post.Id,

                // за edit на автора — пазим raw
                rawContent = post.RawContent,

                // за показване в клиента
                htmlContent = html,

                authorDisplayName = post.AuthorDisplayName,
                createdLocal = DateTime.SpecifyKind(post.CreatedUtc, DateTimeKind.Utc).ToLocalTime(),
                edited = post.EditedUtc != null,

                canEdit = true,

                canDelete =
                    User.IsInRole(ForumRoles.Admin) ||
                    User.IsInRole(ForumRoles.ForumModerator) ||
                    User.IsInRole(ForumRoles.Owner),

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
