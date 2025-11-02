using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;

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

            return View(station);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Address,Lat,Lng,OpeningHours,ConnectorTypesCsv,Description")] ChargingStation form)
        {
            if (id != form.Id) return NotFound();

            var live = await _context.ChargingStations.FindAsync(id);
            if (live == null) return NotFound();

            if (!User.IsInRole("Admin") && live.OwnerId != _userManager.GetUserId(User))
                return Forbid();

            if (!ModelState.IsValid) return View(form);

            var req = new StationRequest
            {
                Action = StationRequestAction.Update,
                ChargingStationId = live.Id,
                UserId = _userManager.GetUserId(User)!,
                Name = form.Name,
                Address = form.Address,
                Lat = form.Lat,
                Lng = form.Lng,
                OpeningHours = form.OpeningHours,
                ConnectorTypesCsv = form.ConnectorTypesCsv,
                Description = form.Description,
                Status = StationRequestStatus.Pending
            };

            _context.StationRequests.Add(req);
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

            var req = new StationRequest
            {
                Action = StationRequestAction.Delete,
                ChargingStationId = station.Id,
                UserId = _userManager.GetUserId(User)!,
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
    }
}
