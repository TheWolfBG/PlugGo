using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;

[Authorize]
[ApiController]
[Route("api/stations")]
public class StationsApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    public StationsApiController(ApplicationDbContext db) => _db = db;

    // /api/stations?north=..&south=..&east=..&west=..&source=app|google|both
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] double north, [FromQuery] double south,
                                         [FromQuery] double east, [FromQuery] double west,
                                         [FromQuery] string source = "both")
    {
        var q = _db.ChargingStations.AsQueryable();

        // по източник
        source = (source ?? "both").ToLowerInvariant();
        if (source == "app") q = q.Where(x => x.Source == StationSource.App);
        if (source == "google") q = q.Where(x => x.Source == StationSource.Google);

        // в рамките на текущия изглед
        q = q.Where(x => x.Lat <= north && x.Lat >= south && x.Lng <= east && x.Lng >= west);

        var data = await q.Select(x => new {
            id = x.Id,
            name = x.Name,
            addr = x.Address,
            lat = x.Lat,
            lng = x.Lng,
            opening = x.OpeningHours,
            connectors = x.ConnectorTypesCsv,
            source = x.Source
        }).ToListAsync();

        return Ok(data);
    }
}
