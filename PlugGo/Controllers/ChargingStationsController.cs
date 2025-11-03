using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using Microsoft.AspNetCore.Http;
using System.Text.Json; // <-- за валидиране на OpeningHours
using System.Globalization;

namespace PlugGo.Controllers
{
    [Authorize]
    public class ChargingStationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ChargingStationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin");

            var query = _context.ChargingStations.AsQueryable();

            if (!isAdmin)
                query = query.Where(s => s.OwnerId == userId);

            query = query.Where(s => s.IsApproved);

            var items = await query
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return View(items);
        }

        // Детайли (само собственик или админ)
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var station = await _context.ChargingStations.FirstOrDefaultAsync(m => m.Id == id);
            if (station == null) return NotFound();

            if (!User.IsInRole("Admin") && station.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            return View(station);
        }

        public IActionResult Create()
        {
            return RedirectToAction("Create", "StationRequests");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var station = await _context.ChargingStations.FindAsync(id);
            if (station == null) return NotFound();

            if (!User.IsInRole("Admin") && station.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            // NEW: флаг към изгледа – има ли чакаща заявка за този потребител и станция
            var uid = _userManager.GetUserId(User)!;
            ViewBag.HasPending = await _context.StationRequests
                .AnyAsync(r => r.ChargingStationId == station.Id
                               && r.UserId == uid
                               && r.Status == StationRequestStatus.Pending);

            return View(station);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Address,Lat,Lng,OpeningHours,ConnectorTypesCsv,Description")]
            PlugGo.Models.ChargingStation form,
            IFormFile? photo
        )
        {
            if (id != form.Id) return NotFound();

            var live = await _context.ChargingStations.FindAsync(id);
            if (live == null) return NotFound();

            if (!User.IsInRole("Admin") && live.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            // --- Блокирай, ако вече има чакаща заявка за тази станция от този потребител
            var uid = _userManager.GetUserId(User)!;
            var hasPending = await _context.StationRequests
                .AnyAsync(r => r.ChargingStationId == live.Id
                               && r.UserId == uid
                               && r.Status == StationRequestStatus.Pending);
            if (hasPending)
            {
                TempData["Info"] = "Вече имате чакаща заявка за тази станция. Изчакайте одобрение/отхвърляне преди нова промяна.";
                return RedirectToAction(nameof(Edit), new { id });
            }

            // --- Игнорирай небиндвани полета
            ModelState.Remove(nameof(ChargingStation.OwnerId));
            ModelState.Remove(nameof(ChargingStation.IsApproved));
            ModelState.Remove(nameof(ChargingStation.Source));
            ModelState.Remove(nameof(ChargingStation.CreatedAt));

            // --- Културно безопасно парсване на Lat/Lng (точка/запетая)
            // Ако binder-ът е върнал 0, пробваме ръчно от Request.Form с InvariantCulture.
            if ((form.Lat == 0 || form.Lng == 0) && Request.Form.ContainsKey("Lat"))
            {
                if (double.TryParse(Request.Form["Lat"].ToString().Replace(',', '.'),
                                    NumberStyles.Any, CultureInfo.InvariantCulture, out var latParsed))
                    form.Lat = latParsed;

                if (double.TryParse(Request.Form["Lng"].ToString().Replace(',', '.'),
                                    NumberStyles.Any, CultureInfo.InvariantCulture, out var lngParsed))
                    form.Lng = lngParsed;
            }

            // Ако и след това координатите са нула (липсват), ползваме текущите – няма да падне логиката
            if (form.Lat == 0 && form.Lng == 0)
            {
                form.Lat = live.Lat;
                form.Lng = live.Lng;
            }

            // --- Нормализиране на стрингове (без null)
            static string clean(string? s) => (s ?? string.Empty).Trim();

            var safeName = string.IsNullOrWhiteSpace(form.Name) ? clean(live.Name) : clean(form.Name);
            var safeAddress = string.IsNullOrWhiteSpace(form.Address) ? clean(live.Address) : clean(form.Address);
            var safeOpening = string.IsNullOrWhiteSpace(form.OpeningHours) ? (live.OpeningHours ?? "{}") : form.OpeningHours!;
            var safeConnectors = clean(form.ConnectorTypesCsv);
            var safeDescription = string.IsNullOrWhiteSpace(form.Description) ? live.Description : form.Description;

            // --- Стриктна валидация на работното време (ако не е 24/7)
            var ohCheck = ValidateOpeningHoursStrict(safeOpening);
            if (!ohCheck.ok)
            {
                TempData["Info"] = ohCheck.msg ?? "Моля, попълнете коректно работното време или изберете 24/7.";
                return RedirectToAction(nameof(Edit), new { id });
            }

            // --- Проверка „няма промени“ (с по-широк епсилон за координати)
            static bool same(string a, string b) =>
                string.Equals(a?.Trim() ?? "", b?.Trim() ?? "", StringComparison.Ordinal);

            static bool nearly(double a, double b, double eps = 1e-5) => Math.Abs(a - b) < eps;

            var noChanges =
                same(safeName, live.Name ?? "") &&
                same(safeAddress, live.Address ?? "") &&
                same(safeDescription ?? "", live.Description ?? "") &&
                same(safeConnectors.Replace(" ", ""), (live.ConnectorTypesCsv ?? "").Replace(" ", "")) &&
                same(safeOpening ?? "", live.OpeningHours ?? "") &&
                nearly(form.Lat, live.Lat) &&
                nearly(form.Lng, live.Lng) &&
                (photo == null || photo.Length == 0);

            if (noChanges)
            {
                TempData["Info"] = "Няма промени за изпращане.";
                return RedirectToAction(nameof(Edit), new { id });
            }

            // --- Създай заявка за промяна
            var req = new StationRequest
            {
                Action = StationRequestAction.Update,
                ChargingStationId = live.Id,
                UserId = uid,
                Name = safeName,
                Address = safeAddress,      // никога null
                Lat = form.Lat,
                Lng = form.Lng,
                OpeningHours = safeOpening,
                ConnectorTypesCsv = safeConnectors,
                Description = safeDescription,
                Status = StationRequestStatus.Pending
            };

            _context.StationRequests.Add(req);

            // --- Снимка (по избор)
            if (photo is { Length: > 0 } && photo.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                const long max = 10 * 1024 * 1024;
                if (photo.Length <= max)
                {
                    using var ms = new System.IO.MemoryStream();
                    await photo.CopyToAsync(ms);
                    req.Photos.Add(new StationRequestPhoto
                    {
                        FileName = System.IO.Path.GetFileName(photo.FileName),
                        ContentType = photo.ContentType,
                        ImageData = ms.ToArray(),
                        UploadedAt = DateTime.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();

            TempData["Info"] = "Заявката за промяна е изпратена за одобрение.";
            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var station = await _context.ChargingStations.FirstOrDefaultAsync(m => m.Id == id);
            if (station == null) return NotFound();

            if (!User.IsInRole("Admin") && station.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            // NEW: флаг към изгледа – има ли чакаща заявка (за да се деактивира бутонът в UI)
            var uid = _userManager.GetUserId(User)!;
            ViewBag.HasPending = await _context.StationRequests
                .AnyAsync(r => r.ChargingStationId == station.Id
                               && r.UserId == uid
                               && r.Status == StationRequestStatus.Pending);

            return View(station);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var station = await _context.ChargingStations.FindAsync(id);
            if (station == null) return NotFound();

            if (!User.IsInRole("Admin") && station.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            var uid = _userManager.GetUserId(User)!;

            // NEW: забрана за нова заявка при чакаща
            var hasPending = await _context.StationRequests
                .AnyAsync(r => r.ChargingStationId == station.Id
                               && r.UserId == uid
                               && r.Status == StationRequestStatus.Pending);
            if (hasPending)
            {
                TempData["Info"] = "Вече имате чакаща заявка за тази станция. Изчакайте одобрение/отхвърляне преди нова.";
                return RedirectToAction(nameof(Delete), new { id });
            }

            var req = new StationRequest
            {
                Action = StationRequestAction.Delete,
                ChargingStationId = station.Id,
                UserId = uid,
                Name = station.Name,
                Address = station.Address,
                Lat = station.Lat,
                Lng = station.Lng,
                OpeningHours = station.OpeningHours,
                ConnectorTypesCsv = station.ConnectorTypesCsv,
                Description = station.Description,
                Status = StationRequestStatus.Pending
            };

            _context.StationRequests.Add(req);
            await _context.SaveChangesAsync();

            TempData["Info"] = "Заявката за изтриване е изпратена за одобрение.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None, Duration = 0)]
        public async Task<IActionResult> Photo(int id)
        {
            // 0) вземи станцията – нужна е за fallback по координати
            var station = await _context.ChargingStations
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (station == null) return NotFound();

            // 1) Одобрени заявки с вързан ChargingStationId
            var approvedLinked = await _context.StationRequests
                .AsNoTracking()
                .Where(r => r.ChargingStationId == id && r.Status == StationRequestStatus.Approved)
                .OrderByDescending(r => r.CreatedAt)
                .SelectMany(r => r.Photos)
                .OrderByDescending(p => p.UploadedAt)
                .FirstOrDefaultAsync();

            if (approvedLinked != null)
                return FileNoCache(approvedLinked.ImageData, approvedLinked.ContentType ?? "image/jpeg");

            // 2) Одобрени заявки без вързан Id, но близо до координатите (~100 m)
            const double bbox = 0.002;
            var nearbyApprovedWithPhotos = await _context.StationRequests
                .AsNoTracking()
                .Where(r => r.Status == StationRequestStatus.Approved
                            && r.Photos.Any()
                            && Math.Abs(r.Lat - station.Lat) <= bbox
                            && Math.Abs(r.Lng - station.Lng) <= bbox)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new {
                    r.Id,
                    r.Lat,
                    r.Lng,
                    Photo = r.Photos.OrderByDescending(p => p.UploadedAt).FirstOrDefault()
                })
                .ToListAsync();

            if (nearbyApprovedWithPhotos.Count > 0)
            {
                var nearest = nearbyApprovedWithPhotos
                    .Select(x => new { x.Photo, Dist = HaversineMeters(station.Lat, station.Lng, x.Lat, x.Lng) })
                    .OrderBy(x => x.Dist)
                    .FirstOrDefault();

                if (nearest?.Photo != null && nearest.Dist <= 100.0)
                    return FileNoCache(nearest.Photo.ImageData, nearest.Photo.ContentType ?? "image/jpeg");
            }

            // 3) Последна снимка от каквато и да е заявка за тази станция
            var anyLinked = await _context.StationRequests
                .AsNoTracking()
                .Where(r => r.ChargingStationId == id && r.Photos.Any())
                .OrderByDescending(r => r.CreatedAt)
                .SelectMany(r => r.Photos)
                .OrderByDescending(p => p.UploadedAt)
                .FirstOrDefaultAsync();

            if (anyLinked != null)
                return FileNoCache(anyLinked.ImageData, anyLinked.ContentType ?? "image/jpeg");

            // 4) По-широк радиус (~500 m)
            var broader = await _context.StationRequests
                .AsNoTracking()
                .Where(r => r.Status == StationRequestStatus.Approved && r.Photos.Any())
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new {
                    r.Id,
                    r.Lat,
                    r.Lng,
                    Photo = r.Photos.OrderByDescending(p => p.UploadedAt).FirstOrDefault()
                })
                .ToListAsync();

            if (broader.Count > 0)
            {
                var nearest = broader
                    .Select(x => new { x.Photo, Dist = HaversineMeters(station.Lat, station.Lng, x.Lat, x.Lng) })
                    .OrderBy(x => x.Dist)
                    .FirstOrDefault();

                if (nearest?.Photo != null && nearest.Dist <= 500.0)
                    return FileNoCache(nearest.Photo.ImageData, nearest.Photo.ContentType ?? "image/jpeg");
            }

            return NotFound();
        }

        // Помощник – без кеш за снимките
        private FileContentResult FileNoCache(byte[] data, string contentType)
        {
            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";
            return File(data, contentType);
        }

        // Помощник – разстояние в метри (Хавърсайн)
        private static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371000.0; // Earth radius meters
            double dLat = (lat2 - lat1) * Math.PI / 180.0;
            double dLon = (lon2 - lon1) * Math.PI / 180.0;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                       Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return R * c;
        }

        // ==== NEW: Валидиране на работното време (JSON от фронта) ====
        // Очакван формат: { "is247": true/false, "days": { "mon":{open,bool,from?,to?}, ... } }
        private static (bool ok, string? msg) ValidateOpeningHoursStrict(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return (false, "Липсва работно време.");

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                bool is247 = root.TryGetProperty("is247", out var p247) && p247.ValueKind == JsonValueKind.True;
                if (is247) return (true, null);

                if (!root.TryGetProperty("days", out var days) || days.ValueKind != JsonValueKind.Object)
                    return (false, "Моля попълнете работното време по дни или изберете 24/7.");

                bool anyOpen = false;
                foreach (var dayProp in days.EnumerateObject())
                {
                    var d = dayProp.Value;
                    bool open = d.TryGetProperty("open", out var po) && po.ValueKind == JsonValueKind.True;
                    if (!open) continue;
                    anyOpen = true;

                    string? from = d.TryGetProperty("from", out var pf) && pf.ValueKind == JsonValueKind.String ? pf.GetString() : null;
                    string? to = d.TryGetProperty("to", out var pt) && pt.ValueKind == JsonValueKind.String ? pt.GetString() : null;

                    if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
                        return (false, "Маркиран е ден „отворено“, но липсват часове.");

                    if (!TimeSpan.TryParse(from, out var tf) || !TimeSpan.TryParse(to, out var tt))
                        return (false, "Невалиден формат на часове (използвайте HH:mm).");

                    if (tf >= tt)
                        return (false, "Час „от“ трябва да е по-малък от „до“.");
                }

                if (!anyOpen)
                    return (false, "Не е посочен нито един „отворен“ ден.");

                return (true, null);
            }
            catch
            {
                return (false, "Невалидни данни за работно време.");
            }
        }
    }
}
