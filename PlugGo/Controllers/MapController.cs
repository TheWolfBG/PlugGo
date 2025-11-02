using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;                
using PlugGo.Data;
using PlugGo.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PlugGo.Controllers
{
    [Authorize]
    public class AppStationDto
    {
        [JsonProperty("id")] public string Id { get; set; } = default!;
        [JsonProperty("name")] public string Name { get; set; } = "";
        [JsonProperty("lat")] public double Lat { get; set; }
        [JsonProperty("lng")] public double Lng { get; set; }
        [JsonProperty("address")] public string Address { get; set; } = "";

        [JsonProperty("imageUrl")] public string? ImageUrl { get; set; }

        [JsonProperty("openingHours")] public string? OpeningHours { get; set; }

        [JsonProperty("description")] public string? Description { get; set; }
        [JsonProperty("connectors")] public string? Connectors { get; set; }
    }

    public class ApiStationDto
    {
        [JsonProperty("id")] public string Id { get; set; } = default!;
        [JsonProperty("name")] public string Name { get; set; } = "";
        [JsonProperty("lat")] public double Lat { get; set; }
        [JsonProperty("lng")] public double Lng { get; set; }
        [JsonProperty("addr")] public string Addr { get; set; } = "";

        [JsonProperty("opening")] public string? Opening { get; set; }

        [JsonProperty("openingJson")] public string? OpeningJson { get; set; }

        [JsonProperty("connectors")] public string? Connectors { get; set; }

        [JsonProperty("imageUrl")] public string? ImageUrl { get; set; }
    }

    public class MapController : Controller
    {
        private readonly ApplicationDbContext _db;
        public MapController(ApplicationDbContext db) => _db = db;

        // GET /Map
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var list = await LoadAppStationsAsync(); 
            ViewBag.AppStationsApproved = list;
            return View();
        }

        [HttpGet("map/app-stations")]
        public async Task<IActionResult> GetAppStations()
        {
            var list = await LoadAppStationsAsync();
            return Ok(list);
        }

        [HttpGet("api/stations")]
        public async Task<IActionResult> ApiStations(double north, double south, double east, double west, string source = "both")
        {
            if (string.Equals(source, "google", StringComparison.OrdinalIgnoreCase))
                return Ok(Array.Empty<ApiStationDto>());

            var q = _db.ChargingStations
                .AsNoTracking()
                .Where(s => s.IsApproved && s.Source == StationSource.App
                            && s.Lat >= south && s.Lat <= north
                            && s.Lng >= west && s.Lng <= east);

            var list = await q
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Lat,
                    s.Lng,
                    s.Address,
                    s.OpeningHours,
                    s.ConnectorTypesCsv,
                    HasPhoto = (s.PhotoImageData != null)
                })
                .ToListAsync();

            var result = new List<ApiStationDto>(list.Count);
            foreach (var s in list)
            {
                var openingJson = NormalizeOpeningHours(s.OpeningHours);
                result.Add(new ApiStationDto
                {
                    Id = $"cs_{s.Id}",
                    Name = s.Name,
                    Lat = s.Lat,
                    Lng = s.Lng,
                    Addr = s.Address ?? "",
                    Opening = FormatOpeningHoursCompact(openingJson),
                    OpeningJson = openingJson,
                    Connectors = s.ConnectorTypesCsv,
                    ImageUrl = s.HasPhoto ? Url.Action(nameof(PhotoCs), "Map", new { stationId = s.Id }) : null
                });
            }

            return Ok(result);
        }


        [HttpGet("map/photo/{photoId:int}")]
        public async Task<IActionResult> StationRequestPhoto(int photoId)
        {
            var photo = await _db.StationRequestPhotos
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == photoId);

            if (photo == null || photo.ImageData == null || photo.ImageData.Length == 0)
                return NotFound();

            var contentType = string.IsNullOrWhiteSpace(photo.ContentType) ? "image/jpeg" : photo.ContentType;
            return File(photo.ImageData, contentType);
        }

        [HttpGet("map/photo-cs/{stationId:int}")]
        public async Task<IActionResult> PhotoCs(int stationId)
        {
            var s = await _db.ChargingStations
                .AsNoTracking()
                .Where(x => x.Id == stationId)
                .Select(x => new { x.PhotoContentType, x.PhotoImageData })
                .FirstOrDefaultAsync();

            if (s == null || s.PhotoImageData == null || s.PhotoImageData.Length == 0)
                return NotFound();

            var ct = string.IsNullOrWhiteSpace(s.PhotoContentType) ? "image/jpeg" : s.PhotoContentType;
            return File(s.PhotoImageData, ct);
        }


        private async Task<List<AppStationDto>> LoadAppStationsAsync()
        {
            var fromMain = await _db.ChargingStations
                .AsNoTracking()
                .Where(s => s.Source == StationSource.App
                            && s.IsApproved
                            && s.Lat != 0 && s.Lng != 0)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Lat,
                    s.Lng,
                    s.Address,
                    s.OpeningHours,
                    s.Description,
                    s.ConnectorTypesCsv,
                    HasPhoto = (s.PhotoImageData != null)
                })
                .ToListAsync();

            var result = new List<AppStationDto>(fromMain.Count);
            foreach (var s in fromMain)
            {
                result.Add(new AppStationDto
                {
                    Id = $"cs_{s.Id}",
                    Name = s.Name,
                    Lat = s.Lat,
                    Lng = s.Lng,
                    Address = s.Address ?? "",
                    ImageUrl = s.HasPhoto ? Url.Action(nameof(PhotoCs), "Map", new { stationId = s.Id }) : null,
                    OpeningHours = NormalizeOpeningHours(s.OpeningHours),
                    Description = s.Description,
                    Connectors = s.ConnectorTypesCsv
                });
            }

            return result;
        }

        private static readonly Dictionary<string, string> DayMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // EN
            ["mon"] = "mon",
            ["monday"] = "mon",
            ["tue"] = "tue",
            ["tuesday"] = "tue",
            ["wed"] = "wed",
            ["wednesday"] = "wed",
            ["thu"] = "thu",
            ["thursday"] = "thu",
            ["fri"] = "fri",
            ["friday"] = "fri",
            ["sat"] = "sat",
            ["saturday"] = "sat",
            ["sun"] = "sun",
            ["sunday"] = "sun",

            // BG кратки
            ["пон"] = "mon",
            ["вто"] = "tue",
            ["сря"] = "wed",
            ["чет"] = "thu",
            ["пет"] = "fri",
            ["съб"] = "sat",
            ["нед"] = "sun",
            // BG пълни
            ["понеделник"] = "mon",
            ["вторник"] = "tue",
            ["сряда"] = "wed",
            ["четвъртък"] = "thu",
            ["петък"] = "fri",
            ["събота"] = "sat",
            ["неделя"] = "sun",
        };

        private static readonly string[] Order = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };

        private static string? NormalizeOpeningHours(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var t = raw.Trim();

            var tl = t.ToLowerInvariant();
            if (tl is "24/7" or "24h" or "24ч" or "нонстоп" or "nonstop")
                return "{\"is247\":true}";

            bool looksJson = (t.Contains("{") && t.Contains("}") && t.Contains(":")) || t.StartsWith('[');
            if (looksJson)
            {
                var fixedJson = t.Replace('‘', '\'').Replace('’', '\'').Replace("'", "\"");
                try
                {
                    using var _ = System.Text.Json.JsonDocument.Parse(fixedJson);
                    return fixedJson;
                }
                catch { /* падa към парсване на текст */ }
            }

            try
            {
                var days = Order.ToDictionary(k => k, _ => new DayEntry(), StringComparer.OrdinalIgnoreCase);

                // Разделяме по ';'
                var parts = t.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var part in parts)
                {
                    // Примерно: "Пон–Пет 9-18" или "Нед 10:00-16:30"
                    var m = Regex.Match(part, @"^(?<days>[^0-9]+?)\s+(?<from>\d{1,2}(:\d{2})?)\s*[-–]\s*(?<to>\d{1,2}(:\d{2})?)$",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

                    if (!m.Success) continue;

                    var daySpec = m.Groups["days"].Value.Trim();
                    var from = ToHm(m.Groups["from"].Value);
                    var to = ToHm(m.Groups["to"].Value);

                    foreach (var dk in ExpandDays(daySpec))
                    {
                        if (!days.ContainsKey(dk)) continue;
                        days[dk] = new DayEntry { open = true, from = from, to = to };
                    }
                }

                var anyOpen = days.Values.Any(d => d.open);
                if (anyOpen)
                {
                    var obj = new
                    {
                        days = days.ToDictionary(k => k.Key, v => v.Value)
                    };
                    return JsonConvert.SerializeObject(obj);
                }
            }
            catch { /* ако не стане — връщаме оригинала по-долу */ }

            return t;

            static string ToHm(string s)
            {
                if (string.IsNullOrWhiteSpace(s)) return "--:--";
                s = s.Trim();
                if (!s.Contains(':')) s += ":00";
                if (TimeSpan.TryParse(s, CultureInfo.InvariantCulture, out var ts))
                    return $"{(int)ts.TotalHours:00}:{ts.Minutes:00}";
                return s;
            }

            static IEnumerable<string> ExpandDays(string spec)
            {
                // "Пон–Пет", "Mon-Fri", "Съб", "Нед"
                spec = spec.Replace("—", "-").Replace("–", "-").Trim();
                var tokens = spec.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                string Map(string d)
                {
                    var key = d.ToLowerInvariant();
                    if (DayMap.TryGetValue(key, out var v)) return v;
                    // премахни точка: "Пон." -> "Пон"
                    key = key.TrimEnd('.');
                    return DayMap.TryGetValue(key, out v) ? v : key;
                }

                if (tokens.Length == 1)
                {
                    var k = Map(tokens[0]);
                    return DayMap.Values.Contains(k) ? new[] { k } : Array.Empty<string>();
                }

                if (tokens.Length == 2)
                {
                    var a = Map(tokens[0]);
                    var b = Map(tokens[1]);
                    var ia = Array.IndexOf(Order, a);
                    var ib = Array.IndexOf(Order, b);
                    if (ia < 0 || ib < 0) return Array.Empty<string>();
                    if (ia <= ib) return Order[ia..(ib + 1)];
                    // wrap (напр. Fri-Mon)
                    return Order[ia..].Concat(Order[..(ib + 1)]);
                }

                return Array.Empty<string>();
            }
        }

        // Компактен текст от нормализирания JSON за legacy показването
        private static string? FormatOpeningHoursCompact(string? normalizedJson)
        {
            if (string.IsNullOrWhiteSpace(normalizedJson)) return null;

            try
            {
                var root = JsonConvert.DeserializeObject<dynamic>(normalizedJson);
                if (root == null) return normalizedJson;

                if (root.is247 == true) return "24/7";

                var days = root.days;
                if (days == null) return normalizedJson;

                var labels = new Dictionary<string, string>
                {
                    ["mon"] = "Пон",
                    ["tue"] = "Вто",
                    ["wed"] = "Сря",
                    ["thu"] = "Чет",
                    ["fri"] = "Пет",
                    ["sat"] = "Съб",
                    ["sun"] = "Нед"
                };

                string DayRange(dynamic d)
                {
                    if (d == null || d.open != true) return "затворено";
                    string from = d.from ?? "--:--";
                    string to = d.to ?? "--:--";
                    return $"{from}-{to}";
                }

                var chunks = new List<string>();
                foreach (var k in Order)
                {
                    var d = days[k];
                    var label = labels[k];
                    chunks.Add($"{label} {DayRange(d)}");
                }

                return string.Join("; ", chunks);
            }
            catch
            {
                return normalizedJson;
            }
        }

        private class DayEntry
        {
            public bool open { get; set; } = false;
            public string? from { get; set; }
            public string? to { get; set; }
        }
    }
}
