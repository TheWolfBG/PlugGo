using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PlugGo.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class StationsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public StationsController(ApplicationDbContext db) => _db = db;

        // GET /api/stations?north=..&south=..&east=..&west=..&source=google|app|both
        [HttpGet]
        public async Task<IActionResult> GetInBounds(
            [FromQuery] double north,
            [FromQuery] double south,
            [FromQuery] double east,
            [FromQuery] double west,
            [FromQuery] string? source = "both")
        {
            // нормализираме входа
            var src = (source ?? "both").ToLowerInvariant();
            var q = _db.ChargingStations.AsNoTracking().Where(s =>
                s.Lat <= north && s.Lat >= south &&
                s.Lng <= east && s.Lng >= west
            );

            if (src == "google") q = q.Where(s => s.Source == StationSource.Google);
            else if (src == "app") q = q.Where(s => s.Source == StationSource.App);
            // иначе both -> без филтър

            var list = await q
                .OrderBy(s => s.Name)
                .Select(s => new
                {
                    id = s.Id,
                    name = s.Name,
                    lat = s.Lat,
                    lng = s.Lng,
                    addr = s.Address,
                    opening = s.OpeningHours,
                    connectors = s.ConnectorTypesCsv,
                    desc = s.Description,
                    hasPhoto = s.PhotoImageData != null && s.PhotoImageData.Length > 0
                })
                .ToListAsync();

            return Ok(list);
        }

        // GET /api/stations/photo/123
        [HttpGet("photo/{id:int}")]
        public async Task<IActionResult> Photo(int id)
        {
            var s = await _db.ChargingStations
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.PhotoContentType, x.PhotoImageData })
                .FirstOrDefaultAsync();

            if (s == null || s.PhotoImageData == null || s.PhotoImageData.Length == 0)
            {
                // 1x1 PNG placeholder (сиво)
                var png1x1 = Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR4nGNgYAAAAAMAASsJTYQAAAAASUVORK5CYII=");
                return File(png1x1, "image/png");
            }

            var contentType = string.IsNullOrWhiteSpace(s.PhotoContentType) ? "image/jpeg" : s.PhotoContentType;
            return File(s.PhotoImageData, contentType);
        }
    }
}
