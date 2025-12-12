using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Infrastructure.Auth;
using PlugGo.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PlugGo.Controllers
{
    [Authorize]
    public class UserProfilesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public UserProfilesController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> MyProfile()
        {
            var userId = User.GetUserId();

            var profile = await _context.UserProfiles
                .FirstOrDefaultAsync(x => x.ApplicationUserId == userId);

            if (profile == null)
            {
                profile = new UserProfile
                {
                    ApplicationUserId = userId,
                    Language = "bg"
                };

                _context.UserProfiles.Add(profile);
                await _context.SaveChangesAsync();
            }

            // за active state в UI (ако решиш)
            ViewBag.IsMyProfile = true;

            return View(profile);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MyProfile(
            UserProfile input,
            string[]? connectors,              // чекбоксове от View
            IFormFile? profilePhoto,           // upload
            bool removePhoto = false           // remove toggle
        )
        {
            var userId = User.GetUserId();

            var profile = await _context.UserProfiles
                .FirstOrDefaultAsync(x => x.ApplicationUserId == userId);

            if (profile == null)
            {
                profile = new UserProfile { ApplicationUserId = userId };
                _context.UserProfiles.Add(profile);
            }

            profile.FullName = input.FullName;
            profile.Phone = input.Phone;
            profile.CarModel = input.CarModel;

            // новите полета
            profile.City = input.City;
            profile.Language = string.IsNullOrWhiteSpace(input.Language) ? "bg" : input.Language.Trim().ToLowerInvariant();
            profile.Bio = input.Bio;

            profile.VehicleType = input.VehicleType;
            profile.VehicleBrand = input.VehicleBrand;
            profile.VehicleModel = input.VehicleModel;
            profile.VehicleYear = input.VehicleYear;
            profile.VehicleTrim = input.VehicleTrim;

            // конектори -> CSV
            if (connectors != null && connectors.Length > 0)
                profile.PreferredConnectorsCsv = string.Join(',', connectors.Distinct());
            else
                profile.PreferredConnectorsCsv = null;

            if (removePhoto)
            {
                profile.ProfilePhotoData = null;
                profile.ProfilePhotoContentType = null;
                profile.ProfilePhotoFileName = null;
                profile.ProfilePhotoUploadedUtc = null;
            }

            if (profilePhoto != null && profilePhoto.Length > 0)
            {
                // basic checks
                if (profilePhoto.ContentType == null || !profilePhoto.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["Info"] = "Невалиден файл. Качи снимка (PNG/JPG/WebP).";
                    return RedirectToAction(nameof(MyProfile));
                }

                // лимит: 2MB
                const long maxBytes = 2 * 1024 * 1024;
                if (profilePhoto.Length > maxBytes)
                {
                    TempData["Info"] = "Снимката е твърде голяма. Максимум 2MB.";
                    return RedirectToAction(nameof(MyProfile));
                }

                using var ms = new System.IO.MemoryStream();
                await profilePhoto.CopyToAsync(ms);

                profile.ProfilePhotoData = ms.ToArray();
                profile.ProfilePhotoContentType = profilePhoto.ContentType;
                profile.ProfilePhotoFileName = System.IO.Path.GetFileName(profilePhoto.FileName);
                profile.ProfilePhotoUploadedUtc = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            TempData["Info"] = "Профилът беше запазен успешно ✅";
            return RedirectToAction(nameof(MyProfile));
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> ProfilePhoto(string? userId = null)
        {
            // ако не е подаден userId -> текущия
            if (string.IsNullOrWhiteSpace(userId))
            {
                if (User?.Identity?.IsAuthenticated != true)
                    return NotFound(); // ✅ важно: да падне на onerror във фронта

                userId = User.GetUserId();
            }

            var profile = await _context.UserProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ApplicationUserId == userId);

            // ✅ важно: ако няма снимка -> 404, за да излезе човечето във форума
            if (profile?.ProfilePhotoData == null || profile.ProfilePhotoData.Length == 0)
                return NotFound();

            var ct = string.IsNullOrWhiteSpace(profile.ProfilePhotoContentType) ? "image/jpeg" : profile.ProfilePhotoContentType!;
            return File(profile.ProfilePhotoData, ct);
        }

        // (малък PNG placeholder, за да няма нужда от отделен файл)
        private static byte[] DefaultProfilePhotoBytes()
        {
            // 1x1 transparent PNG
            return Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/5+hHgAHggJ/P6qV4QAAAABJRU5ErkJggg=="
            );
        }

        // GET: UserProfiles
        public async Task<IActionResult> Index()
        {
            return View(await _context.UserProfiles.ToListAsync());
        }

        // GET: UserProfiles/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userProfile = await _context.UserProfiles
                .FirstOrDefaultAsync(m => m.Id == id);
            if (userProfile == null)
            {
                return NotFound();
            }

            return View(userProfile);
        }

        // GET: UserProfiles/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: UserProfiles/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,ApplicationUserId,FullName,Phone,CarModel")] UserProfile userProfile)
        {
            if (ModelState.IsValid)
            {
                _context.Add(userProfile);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(userProfile);
        }

        // GET: UserProfiles/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userProfile = await _context.UserProfiles.FindAsync(id);
            if (userProfile == null)
            {
                return NotFound();
            }
            return View(userProfile);
        }

        // POST: UserProfiles/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,ApplicationUserId,FullName,Phone,CarModel")] UserProfile userProfile)
        {
            if (id != userProfile.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(userProfile);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!UserProfileExists(userProfile.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(userProfile);
        }

        // GET: UserProfiles/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userProfile = await _context.UserProfiles
                .FirstOrDefaultAsync(m => m.Id == id);
            if (userProfile == null)
            {
                return NotFound();
            }

            return View(userProfile);
        }

        // POST: UserProfiles/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var userProfile = await _context.UserProfiles.FindAsync(id);
            if (userProfile != null)
            {
                _context.UserProfiles.Remove(userProfile);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool UserProfileExists(int id)
        {
            return _context.UserProfiles.Any(e => e.Id == id);
        }
    }
}
