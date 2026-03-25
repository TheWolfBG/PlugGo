using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using System.Globalization;

namespace PlugGo.Controllers
{
    [Authorize]
    public class StationRequestsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _um;

        public StationRequestsController(ApplicationDbContext db, UserManager<IdentityUser> um)
        {
            _db = db;
            _um = um;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var uid = _um.GetUserId(User)!;

            var list = await _db.StationRequests
                .Where(x => x.UserId == uid)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            // Не маркираме тук като видени – това ще стане с AJAX при зареждане на страницата.
            return View(list);
        }

        // === API: брой нови (финализирани и невидени) отговори ===
        [HttpGet]
        public async Task<IActionResult> CountNew()
        {
            var uid = _um.GetUserId(User)!;

            var count = await _db.StationRequests
                .Where(r => r.UserId == uid
                            && r.Status != StationRequestStatus.Pending
                            && !r.SeenByUser)
                .CountAsync();

            return Json(new { count });
        }

        // === API: маркирай всички финализирани като видени ===
        // За да не ти усложнявам layout-а с анти-форджъри токени през JS,
        // игнорираме проверката тук. (Това е ОК, понеже действието е безвредно.)
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> MarkSeen()
        {
            var uid = _um.GetUserId(User)!;

            var toMark = await _db.StationRequests
                .Where(r => r.UserId == uid
                            && r.Status != StationRequestStatus.Pending
                            && !r.SeenByUser)
                .ToListAsync();

            if (toMark.Count > 0)
            {
                foreach (var r in toMark)
                {
                    r.SeenByUser = true;
                    r.UserSeenAt = DateTime.UtcNow;
                }
                await _db.SaveChangesAsync();
            }

            return Ok(new { ok = true, marked = toMark.Count });
        }

        [HttpGet]
        public IActionResult Create() => View(new StationRequestCreateViewModel());

        [HttpPost, ValidateAntiForgeryToken]
        [RequestFormLimits(MultipartBodyLengthLimit = 50_000_000)]
        public async Task<IActionResult> Create(StationRequestCreateViewModel vm, List<IFormFile>? photos)
        {
            // махаме валидацията за Lat/Lng от модела
            ModelState.Remove(nameof(vm.Lat));
            ModelState.Remove(nameof(vm.Lng));

            if (!ModelState.IsValid)
                return View(vm);

            // ---- безопасно преобразуване на координати ----
            double lat = vm.Lat;
            double lng = vm.Lng;

            if ((lat == 0 || lng == 0) && Request.Form.ContainsKey("Lat"))
            {
                double.TryParse(Request.Form["Lat"].ToString().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out lat);
                double.TryParse(Request.Form["Lng"].ToString().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out lng);
            }

            var req = new StationRequest
            {
                UserId = _um.GetUserId(User)!,
                Name = vm.Name?.Trim() ?? "(без име)",
                Address = vm.Address ?? string.Empty,
                Lat = lat,
                Lng = lng,
                OpeningHours = vm.OpeningHours ?? "{}",
                ConnectorTypesCsv = vm.ConnectorTypesCsv ?? "",
                Description = vm.Description,
                PriceEurPerKwh = vm.PriceEurPerKwh
            };

            try
            {
                _db.StationRequests.Add(req);
                await _db.SaveChangesAsync();

                if (photos is { Count: > 0 })
                {
                    const long maxSize = 10 * 1024 * 1024; // 10MB/снимка
                    foreach (var f in photos.Where(p => p?.Length > 0))
                    {
                        if (!f.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) continue;
                        if (f.Length > maxSize) continue;

                        using var ms = new MemoryStream();
                        await f.CopyToAsync(ms);

                        req.Photos.Add(new StationRequestPhoto
                        {
                            FileName = Path.GetFileName(f.FileName),
                            ContentType = f.ContentType,
                            ImageData = ms.ToArray(),
                            UploadedAt = DateTime.UtcNow
                        });
                    }
                    await _db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                TempData["err"] = "⚠️ Грешка при запис: " + ex.Message;
                return View(vm);
            }

            TempData["ok"] = $"✅ Заявката е изпратена успешно! Координати: ({lat:F6}, {lng:F6})";
            return RedirectToAction(nameof(Index));
        }
    }
}