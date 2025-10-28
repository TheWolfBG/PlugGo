using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Data;
using PlugGo.Models;
using Microsoft.EntityFrameworkCore;

[Authorize(Roles = "Admin")]
public class AdminStationRequestsController : Controller
{
    private readonly ApplicationDbContext _db;
    public AdminStationRequestsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var items = await _db.StationRequests
            .Where(x => x.Status == StationRequestStatus.Pending)
            .OrderBy(x => x.CreatedAt).ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Details(int id)
    {
        var item = await _db.StationRequests.FindAsync(id);
        if (item == null) return NotFound();
        return View(item);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var r = await _db.StationRequests.FindAsync(id);
        if (r == null || r.Status != StationRequestStatus.Pending) return NotFound();

        _db.ChargingStations.Add(new ChargingStation
        {
            Name = r.Name,
            Address = r.Address,
            Lat = r.Lat,
            Lng = r.Lng,
            OpeningHours = r.OpeningHours,
            ConnectorTypesCsv = r.ConnectorTypesCsv,
            Source = StationSource.App
        });
        r.Status = StationRequestStatus.Approved; r.ReviewedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? note)
    {
        var r = await _db.StationRequests.FindAsync(id);
        if (r == null || r.Status != StationRequestStatus.Pending) return NotFound();
        r.Status = StationRequestStatus.Rejected; r.AdminNote = note; r.ReviewedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
