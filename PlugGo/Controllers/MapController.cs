using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;                // за JsonProperty -> camelCase към фронта
using PlugGo.Data;
using PlugGo.Models;

namespace PlugGo.Controllers
{
    // DTO за картата – точно както го очаква твоят JS: id, name, lat, lng, address, imageUrl, openingHours, description, connectors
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

    public class MapController : Controller
    {
        private readonly ApplicationDbContext _db;
        public MapController(ApplicationDbContext db) => _db = db;

        // GET /Map
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var list = await LoadAppStationsAsync();
            ViewBag.AppStationsApproved = list;   // Index.cshtml го сериализира с Newtonsoft.Json
            return View();
        }

        // Диагностика: /map/app-stations -> JSON (трябва да видиш camelCase ключове)
        [HttpGet("map/app-stations")]
        public async Task<IActionResult> GetAppStations()
        {
            var list = await LoadAppStationsAsync();
            return Ok(list);
        }

        // Снимка от StationRequestPhotos (byte[] -> image/*) за инфо прозореца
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

        /// <summary>
        /// “App” слой = публикувани App станции + одобрени заявки.
        /// - ChargingStations: Source == StationSource.App и валидни Lat/Lng
        /// - StationRequests: Status == Approved (1) и валидни Lat/Lng
        /// Връща camelCase DTO за фронтенда.
        /// </summary>
        private async Task<List<AppStationDto>> LoadAppStationsAsync()
        {
            var result = new List<AppStationDto>(64);

            // 1) Публикувани App станции от основната таблица
            var fromMain = await _db.ChargingStations
                .AsNoTracking()
                .Where(s => s.Source == StationSource.App && s.Lat != 0 && s.Lng != 0)
                .Select(s => new AppStationDto
                {
                    Id = $"cs_{s.Id}",
                    Name = s.Name,
                    Lat = s.Lat,
                    Lng = s.Lng,
                    Address = s.Address ?? "",
                    ImageUrl = null,                  // ако решиш, може отделен endpoint и за PhotoImageData
                    OpeningHours = NormalizeOpeningHours(s.OpeningHours),
                    Description = s.Description,
                    Connectors = s.ConnectorTypesCsv
                })
                .ToListAsync();

            result.AddRange(fromMain);

            // 2) Одобрени заявки (Approved == 1)
            var approved = await _db.StationRequests
                .AsNoTracking()
                .Where(r => r.Status == StationRequestStatus.Approved
                            && r.Lat != 0 && r.Lng != 0)
                .Select(r => new
                {
                    r.Id,
                    r.Name,
                    r.Lat,
                    r.Lng,
                    r.Address,
                    r.OpeningHours,
                    r.Description,
                    r.ConnectorTypesCsv,
                    PhotoId = r.Photos.OrderBy(p => p.Id).Select(p => (int?)p.Id).FirstOrDefault()
                })
                .ToListAsync();

            foreach (var r in approved)
            {
                result.Add(new AppStationDto
                {
                    Id = $"rq_{r.Id}",
                    Name = r.Name,
                    Lat = r.Lat,
                    Lng = r.Lng,
                    Address = r.Address ?? "",
                    ImageUrl = r.PhotoId.HasValue
                                    ? Url.Action(nameof(StationRequestPhoto), "Map", new { photoId = r.PhotoId.Value })
                                    : null,
                    OpeningHours = NormalizeOpeningHours(r.OpeningHours),
                    Description = r.Description,
                    Connectors = r.ConnectorTypesCsv
                });
            }

            return result;
        }

        /// <summary>
        /// Нормализира “OpeningHours” до стойност, която фронтът разбира:
        /// - null/празно -> null (ще покаже „—“)
        /// - “24/7”, “24h”, “нонстоп” -> {"is247":true}
        /// - JSON със single quotes -> прехвърля към double quotes
        /// - валиден JSON -> връща го както е
        /// - останал текст -> връща текста (фронтът ще го покаже буквално)
        /// </summary>
        private static string? NormalizeOpeningHours(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var t = raw.Trim();

            // текстови кратки форми на 24/7
            var tLower = t.ToLowerInvariant();
            if (tLower is "24/7" or "24h" or "24ч" or "нонстоп" or "nonstop")
                return "{\"is247\":true}";

            // ако прилича на JSON – осигури двойни кавички и провери парсване
            bool looksJson = (t.Contains("{") && t.Contains("}") && t.Contains(":")) || t.StartsWith('[');
            if (looksJson)
            {
                var fixedJson = t.Replace('‘', '\'').Replace('’', '\'').Replace("'", "\"");
                try
                {
                    // Валидирай – ако не гърми, върни нормализирания JSON
                    using var _ = System.Text.Json.JsonDocument.Parse(fixedJson);
                    return fixedJson;
                }
                catch
                {
                    // ако не стане – върни оригинала (JS ще го покаже като текст)
                    return t;
                }
            }

            // друг произволен текст (напр. "Пон–Пет 9–18")
            return t;
        }
    }
}
