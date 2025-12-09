using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PlugGo.Controllers
{
    [Authorize(Roles = "Owner")]
    public class OwnerController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public OwnerController(UserManager<IdentityUser> um, RoleManager<IdentityRole> rm)
        {
            _userManager = um;
            _roleManager = rm;
        }

        // GET: /Owner/Users?q=&role=
        public async Task<IActionResult> Users(string? q, string? role)
        {
            var query = _userManager.Users.AsQueryable();

            // Търсене по email / username / id
            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                query = query.Where(u =>
                    u.Email!.Contains(q) ||
                    u.UserName!.Contains(q) ||
                    u.Id == q);
            }

            // ще филтрираме ли по роля?
            var normalizedRole = string.IsNullOrWhiteSpace(role) ? "All" : role!;
            bool filterByRole = normalizedRole != "All";

            // 🔥 Списък с userIds за избраната роля
            List<string> userIdsWithRole = new();

            if (filterByRole)
            {
                // ако ролята съществува – взимаме всички потребители в нея
                if (await _roleManager.RoleExistsAsync(normalizedRole))
                {
                    var usersInRole = await _userManager.GetUsersInRoleAsync(normalizedRole);
                    userIdsWithRole = usersInRole.Select(u => u.Id).ToList();
                }
                // ако ролята не съществува -> списъкът остава празен
            }

            var users = await query
                .OrderBy(u => u.Email)
                .Take(50)
                .Select(u => new OwnerUserVm
                {
                    Id = u.Id,
                    Email = u.Email!,
                    UserName = u.UserName!
                })
                .ToListAsync();

            // ❗ филтрираме по роля винаги, когато има избран филтър
            // ако userIdsWithRole е празен -> ще върне 0 резултата (както и трябва)
            if (filterByRole)
            {
                users = users
                    .Where(u => userIdsWithRole.Contains(u.Id))
                    .ToList();
            }

            // взимаме ролите за всеки user
            foreach (var u in users)
            {
                var user = await _userManager.FindByIdAsync(u.Id);
                u.Roles = (await _userManager.GetRolesAsync(user!))
                    .OrderBy(r => r)
                    .ToList();
            }

            var allRoles = await _roleManager.Roles
                .OrderBy(r => r.Name)
                .Select(r => r.Name!)
                .ToListAsync();

            ViewBag.Q = q ?? "";
            ViewBag.Role = normalizedRole;
            ViewBag.AllRoles = allRoles;

            // подаваме и Id на текущия Owner, за да скрием бутоните при него
            ViewBag.CurrentUserId = _userManager.GetUserId(User);

            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRole([FromForm] string userId, [FromForm] string role)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(role))
                return BadRequest();

            var currentUserId = _userManager.GetUserId(User);

            // по избор: ако НЕ искаш Owner да си пипа собствените роли И за add:
            if (userId == currentUserId)
            {
                return Json(new
                {
                    ok = false,
                    errors = new[] { "Не можеш да променяш собствените си роли." }
                });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            if (!await _roleManager.RoleExistsAsync(role))
                await _roleManager.CreateAsync(new IdentityRole(role));

            var res = await _userManager.AddToRoleAsync(user, role);
            return Json(new { ok = res.Succeeded, errors = res.Errors.Select(e => e.Description) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveRole([FromForm] string userId, [FromForm] string role)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(role))
                return BadRequest();

            var currentUserId = _userManager.GetUserId(User);

            // ❗Тук е най-важната защита – не позволяваме да маха собствени роли
            if (userId == currentUserId)
            {
                return Json(new
                {
                    ok = false,
                    errors = new[] { "Не можеш да премахваш собствените си роли." }
                });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            var res = await _userManager.RemoveFromRoleAsync(user, role);
            return Json(new { ok = res.Succeeded, errors = res.Errors.Select(e => e.Description) });
        }

        public class OwnerUserVm
        {
            public string Id { get; set; } = default!;
            public string Email { get; set; } = default!;
            public string UserName { get; set; } = default!;
            public List<string> Roles { get; set; } = new();
        }
    }
}
