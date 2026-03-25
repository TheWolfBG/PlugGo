using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

[Authorize(Roles = "Admin,Owner")]
public class AdminStationRequestsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    // true за твърдо изтриване
    private const bool HardDeleteStations = false;

    public AdminStationRequestsController(ApplicationDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _db.StationRequests
            .Where(x => x.Status == StationRequestStatus.Pending)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Details(int id)
    {
        var item = await _db.StationRequests
            .Include(x => x.Photos)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (item == null) return NotFound();

        // Добавяме текущата станция за сравнение при Update/Delete
        if (item.ChargingStationId.HasValue &&
            (item.Action == StationRequestAction.Update || item.Action == StationRequestAction.Delete))
        {
            var current = await _db.ChargingStations
                .FirstOrDefaultAsync(s => s.Id == item.ChargingStationId.Value);

            ViewBag.CurrentStation = current; // <- изгледът го очаква с това име
        }
        else
        {
            ViewBag.CurrentStation = null;
        }

        return View(item);
    }


    [AllowAnonymous]
    public async Task<IActionResult> Photo(int photoId)
    {
        var p = await _db.StationRequestPhotos.FirstOrDefaultAsync(x => x.Id == photoId);
        if (p == null || p.ImageData == null || p.ImageData.Length == 0)
            return NotFound();

        var ct = string.IsNullOrWhiteSpace(p.ContentType) ? "image/jpeg" : p.ContentType;
        return File(p.ImageData, ct);
    }

    // ==== НОВО: брояч за висящи заявки (използва се от баджа в менюто) ====
    [HttpGet]
    public async Task<IActionResult> PendingCount()
    {
        // Контролерът така или иначе е [Authorize(Roles="Admin")],
        // така че endpoint-ът изисква администратор.
        var count = await _db.StationRequests
            .Where(x => x.Status == StationRequestStatus.Pending)
            .CountAsync();

        // Забраняваме кеш за по-сигурно live обновяване
        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        return Json(new { count });
    }
    // ======================================================================

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var r = await _db.StationRequests
            .Include(x => x.Photos)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (r == null || r.Status != StationRequestStatus.Pending) return NotFound();

        switch (r.Action)
        {
            case StationRequestAction.Create:
                {
                    var station = new ChargingStation
                    {
                        Name = r.Name,
                        Address = r.Address,
                        Lat = r.Lat,
                        Lng = r.Lng,
                        OpeningHours = r.OpeningHours,
                        ConnectorTypesCsv = r.ConnectorTypesCsv,
                        Description = r.Description,
                        PriceEurPerKwh = r.PriceEurPerKwh,
                        Source = StationSource.App,

                        // собственост и одобрение
                        OwnerId = r.UserId,
                        IsApproved = true,
                        ApprovedAt = DateTime.UtcNow,
                        ApprovedBy = _userManager.GetUserId(User) // текущият админ
                    };

                    // cover снимка (ако има)
                    var cover = r.Photos.OrderBy(p => p.Id).FirstOrDefault();
                    if (cover != null)
                    {
                        station.PhotoContentType = cover.ContentType;
                        station.PhotoImageData = cover.ImageData;
                    }

                    _db.ChargingStations.Add(station);
                    break;
                }

            case StationRequestAction.Update:
                {
                    if (r.ChargingStationId == null)
                        return BadRequest("Missing ChargingStationId for update.");

                    var s = await _db.ChargingStations.FindAsync(r.ChargingStationId.Value);
                    if (s == null)
                        return NotFound("Station to update not found.");

                    // актуализиране на полетата
                    s.Name = r.Name;
                    s.Address = r.Address;
                    s.Lat = r.Lat;
                    s.Lng = r.Lng;
                    s.OpeningHours = r.OpeningHours;
                    s.ConnectorTypesCsv = r.ConnectorTypesCsv;
                    s.Description = r.Description;
                    s.PriceEurPerKwh = r.PriceEurPerKwh;

                    var cover = r.Photos.OrderBy(p => p.Id).FirstOrDefault();
                    if (cover != null)
                    {
                        s.PhotoContentType = cover.ContentType;
                        s.PhotoImageData = cover.ImageData;
                    }

                    // маркер за „жива и одобрена“ версия
                    s.IsApproved = true;
                    s.ApprovedAt = DateTime.UtcNow;
                    s.ApprovedBy = _userManager.GetUserId(User);

                    break;
                }

            case StationRequestAction.Delete:
                {
                    if (r.ChargingStationId == null)
                        return BadRequest("Missing ChargingStationId for delete.");

                    var s = await _db.ChargingStations.FindAsync(r.ChargingStationId.Value);
                    if (s == null)
                        return NotFound("Station to delete not found.");

                    if (HardDeleteStations)
                    {
                        _db.ChargingStations.Remove(s);
                    }
                    else
                    {
                        // „меко“ изтриване — спира да се показва
                        s.IsApproved = false;
                        s.ApprovedAt = DateTime.UtcNow;
                        s.ApprovedBy = _userManager.GetUserId(User);
                    }

                    break;
                }

            default:
                goto case StationRequestAction.Create;
        }

        // финализиране на заявката
        r.Status = StationRequestStatus.Approved;
        r.ReviewedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? note)
    {
        var r = await _db.StationRequests.FindAsync(id);
        if (r == null || r.Status != StationRequestStatus.Pending) return NotFound();

        r.Status = StationRequestStatus.Rejected;
        r.AdminNote = note;
        r.ReviewedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}