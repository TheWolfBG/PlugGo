using Microsoft.AspNetCore.Authorization;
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

            return View(list);
        }

        [HttpGet]
        public IActionResult Create() => View(new StationRequestCreateViewModel());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StationRequestCreateViewModel vm)
        {
            // махаме валидацията за Lat/Lng от модела
            ModelState.Remove("Lat");
            ModelState.Remove("Lng");

            if (!ModelState.IsValid)
                return View(vm);

            // ---- Опит за коректно преобразуване на координати ----
            double lat = vm.Lat;
            double lng = vm.Lng;

            if ((lat == 0 || lng == 0) && Request.Form.ContainsKey("Lat"))
            {
                double.TryParse(Request.Form["Lat"].ToString().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out lat);
                double.TryParse(Request.Form["Lng"].ToString().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out lng);
            }

            // ---- Създаване на заявката ----
            var req = new StationRequest
            {
                UserId = _um.GetUserId(User)!,
                Name = vm.Name?.Trim() ?? "(без име)",
                Address = vm.Address ?? string.Empty,
                Lat = lat,
                Lng = lng,
                OpeningHours = vm.OpeningHours ?? "{}",
                ConnectorTypesCsv = vm.ConnectorTypesCsv ?? "",
                Description = vm.Description
            };

            try
            {
                _db.StationRequests.Add(req);
                await _db.SaveChangesAsync();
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
