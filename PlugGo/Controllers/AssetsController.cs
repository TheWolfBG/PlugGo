using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;

// ImageSharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Png;

namespace PlugGo.Web.Controllers
{
    public class AssetsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AssetsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet("/assets/logo")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Client, NoStore = false)]
        public async Task<IActionResult> Logo()
        {
            var asset = await _db.AppAssets
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(a => a.Key == "logo");

            if (asset == null || asset.Data == null || asset.Data.Length == 0)
            {
                // 1x1 PNG като безопасен fallback
                var emptyPng = Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAoMBgW7kQyUAAAAASUVORK5CYII=");
                return File(emptyPng, "image/png");
            }

            return File(asset.Data, asset.ContentType ?? "image/png");
        }

        [HttpGet]
        public Task<IActionResult> LogoConventional() => Logo();

        // GET: /Assets/ManageLogo
        // Admin И Owner имат достъп
        [Authorize(Roles = "Admin,Owner")]
        [HttpGet]
        public async Task<IActionResult> ManageLogo()
        {
            var hasLogo = await _db.AppAssets
                                   .AsNoTracking()
                                   .AnyAsync(a => a.Key == "logo");

            ViewBag.HasLogo = hasLogo;
            return View(); // Views/Assets/ManageLogo.cshtml
        }

        // POST: /Assets/ManageLogo
        // Admin И Owner имат достъп
        [Authorize(Roles = "Admin,Owner")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ManageLogo(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Моля, избери изображение.";
                return RedirectToAction(nameof(ManageLogo));
            }

            // Разрешени формати
            var allowed = new[] { "image/png", "image/jpeg", "image/jpg", "image/webp", "image/svg+xml" };
            var contentType = (file.ContentType ?? "").ToLowerInvariant();
            if (!allowed.Contains(contentType))
            {
                TempData["Error"] = "Невалиден формат. Разрешени: PNG, JPG, WEBP, SVG.";
                return RedirectToAction(nameof(ManageLogo));
            }

            // Максимален входен размер
            const long MAX_UPLOAD = 8L * 1024 * 1024; // 8MB
            if (file.Length > MAX_UPLOAD)
            {
                TempData["Error"] = "Файлът е твърде голям (макс. 8MB).";
                return RedirectToAction(nameof(ManageLogo));
            }

            // Целеви размери за унификация в навигацията
            const int TARGET_HEIGHT = 80;  // съобрази с .pg-logo-home-img { height: 80px; }
            const int MAX_WIDTH = 320;     // ограничение на прекалено широки лога

            byte[] bytesToStore;
            string storedContentType;

            if (contentType == "image/svg+xml")
            {
                using var msSvg = new MemoryStream();
                await file.CopyToAsync(msSvg);
                bytesToStore = msSvg.ToArray();
                storedContentType = "image/svg+xml";
            }
            else
            {
                using var input = file.OpenReadStream();
                using var image = await Image.LoadAsync<Rgba32>(input);

                var bounds = GetOpaqueBounds(image, alphaThreshold: 8);
                if (!bounds.IsEmpty && (bounds.Width < image.Width || bounds.Height < image.Height))
                {
                    image.Mutate(x => x.Crop(bounds));
                }

                var ratio = (double)TARGET_HEIGHT / image.Height;
                var newWidth = (int)Math.Round(image.Width * ratio);

                if (newWidth > MAX_WIDTH)
                {
                    var ratioW = (double)MAX_WIDTH / image.Width;
                    var newHeight = (int)Math.Round(image.Height * ratioW);
                    image.Mutate(x => x.Resize(MAX_WIDTH, newHeight));
                }
                else
                {
                    image.Mutate(x => x.Resize(newWidth, TARGET_HEIGHT));
                }

                using var outStream = new MemoryStream();
                await image.SaveAsPngAsync(outStream, new PngEncoder
                {
                    ColorType = PngColorType.RgbWithAlpha
                });

                bytesToStore = outStream.ToArray();
                storedContentType = "image/png";
            }

            // Еднократен запис с Key="logo"
            var existing = await _db.AppAssets.FirstOrDefaultAsync(a => a.Key == "logo");
            if (existing == null)
            {
                _db.AppAssets.Add(new AppAsset
                {
                    Key = "logo",
                    FileName = file.FileName,
                    ContentType = storedContentType,
                    Data = bytesToStore,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.FileName = file.FileName;
                existing.ContentType = storedContentType;
                existing.Data = bytesToStore;
                existing.UpdatedAt = DateTime.UtcNow;
                _db.AppAssets.Update(existing);
            }

            await _db.SaveChangesAsync();

            TempData["Message"] = "Логото е нормализирано и запазено.";
            return RedirectToAction(nameof(ManageLogo));
        }

        private static Rectangle GetOpaqueBounds(Image<Rgba32> img, byte alphaThreshold = 8)
        {
            int minX = img.Width, minY = img.Height, maxX = -1, maxY = -1;

            img.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < accessor.Height; y++)
                {
                    var row = accessor.GetRowSpan(y);
                    for (int x = 0; x < row.Length; x++)
                    {
                        if (row[x].A > alphaThreshold)
                        {
                            if (x < minX) minX = x;
                            if (y < minY) minY = y;
                            if (x > maxX) maxX = x;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
            });

            if (maxX < 0 || maxY < 0)
                return Rectangle.Empty;

            return new Rectangle(minX, minY, (maxX - minX + 1), (maxY - minY + 1));
        }
    }
}
