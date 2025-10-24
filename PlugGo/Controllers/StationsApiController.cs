using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;

namespace PlugGo.Controllers
{
    [ApiController]
    [Route("api/[controller]")] // /api/stations
    public class StationsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public StationsApiController(ApplicationDbContext db) => _db = db;

        [HttpGet]
        public async Task<ActionResult<IEnumerable<StationMapDto>>> Get(
            [FromQuery] string? connector,
            [FromQuery] string? current,
            [FromQuery] decimal? minKw,
            [FromQuery] decimal? maxKw,
            [FromQuery] string? operatorName,
            [FromQuery] bool? available,
            [FromQuery] double? nelat, [FromQuery] double? nelng,
            [FromQuery] double? swlat, [FromQuery] double? swlng)
        {
            ConnectorType? connectorEnum = null;
            if (!string.IsNullOrWhiteSpace(connector) && Enum.TryParse<ConnectorType>(connector, true, out var ct))
                connectorEnum = ct;

            CurrentType? currentEnum = null;
            if (!string.IsNullOrWhiteSpace(current) && Enum.TryParse<CurrentType>(current, true, out var cur))
                currentEnum = cur;

            var latestStatus = _db.StationStatuses
                .GroupBy(s => s.StationId)
                .Select(g => g.OrderByDescending(x => x.Timestamp).FirstOrDefault());

            var q = _db.ChargingStations
                .AsNoTracking()
                .Where(s => s.IsActive)
                .Include(s => s.Connectors)
                .Select(s => new
                {
                    Station = s,
                    Latest = latestStatus.FirstOrDefault(ls => ls.StationId == s.Id)
                })
                .AsQueryable();

            if (nelat.HasValue && nelng.HasValue && swlat.HasValue && swlng.HasValue)
            {
                q = q.Where(x =>
                    x.Station.Latitude <= nelat.Value && x.Station.Latitude >= swlat.Value &&
                    x.Station.Longitude <= nelng.Value && x.Station.Longitude >= swlng.Value);
            }

            if (!string.IsNullOrWhiteSpace(operatorName))
                q = q.Where(x => x.Station.OperatorName != null && x.Station.OperatorName.Contains(operatorName));

            if (connectorEnum.HasValue)
                q = q.Where(x => x.Station.Connectors.Any(c => c.Type == connectorEnum.Value));

            if (currentEnum.HasValue)
                q = q.Where(x => x.Station.Connectors.Any(c => c.Current == currentEnum.Value));

            if (minKw.HasValue)
                q = q.Where(x => x.Station.Connectors.Any(c => c.PowerKW >= minKw.Value));

            if (maxKw.HasValue)
                q = q.Where(x => x.Station.Connectors.Any(c => c.PowerKW <= maxKw.Value));

            if (available == true)
                q = q.Where(x => x.Latest != null && x.Latest.AvailableConnectors > 0);

            var result = await q
                .Select(x => new StationMapDto
                {
                    Id = x.Station.Id,
                    Name = x.Station.Name,
                    Address = x.Station.Address,
                    Lat = x.Station.Latitude,
                    Lng = x.Station.Longitude,
                    OperatorName = x.Station.OperatorName,
                    ConnectorTypes = x.Station.Connectors
                        .Select(c => c.Type.ToString()).Distinct().ToArray(),
                    Currents = x.Station.Connectors
                        .Select(c => c.Current.ToString()).Distinct().ToArray(),
                    MinPowerKw = x.Station.Connectors.Any() ? x.Station.Connectors.Min(c => c.PowerKW) : 0,
                    MaxPowerKw = x.Station.Connectors.Any() ? x.Station.Connectors.Max(c => c.PowerKW) : 0,
                    IsAvailable = x.Latest != null && x.Latest.AvailableConnectors > 0,
                    QueueLength = x.Latest != null ? x.Latest.QueueLength : null
                })
                .OrderBy(s => s.Name)
                .Take(1000)
                .ToListAsync();

            return Ok(result);
        }
    }
}
