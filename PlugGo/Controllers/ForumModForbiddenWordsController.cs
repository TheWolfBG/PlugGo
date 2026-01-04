using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models.Forum;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PlugGo.Controllers
{
    [Authorize(Roles = "Owner,Admin,ForumModerator")]
    public class ForumModForbiddenWordsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ForumModForbiddenWordsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet("/ForumMod/ForbiddenWords")]
        public async Task<IActionResult> Index(string? q, string tab = "active")
        {
            var query = _db.ForbiddenWords.AsNoTracking();

            tab = (tab ?? "active").ToLowerInvariant();
            query = tab switch
            {
                "disabled" => query.Where(x => !x.IsActive),
                "all" => query,
                _ => query.Where(x => x.IsActive)
            };

            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                query = query.Where(x => x.Word.Contains(q));
            }

            var items = await query
                .OrderByDescending(x => x.CreatedUtc)
                .Take(250)
                .ToListAsync();

            ViewBag.Q = q ?? "";
            ViewBag.Tab = tab;

            return View("~/Views/ForumMod/ForbiddenWords.cshtml", items);
        }

        [HttpPost("/ForumMod/ForbiddenWords/Add")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(string word, bool matchWholeWord = true, bool ignoreCase = true)
        {
            word = (word ?? "").Trim();
            if (string.IsNullOrWhiteSpace(word))
                return RedirectToAction(nameof(Index));

            // Нормализация: махаме двойни интервали
            while (word.Contains("  "))
                word = word.Replace("  ", " ");

            // Ако вече я има (case-insensitive), не добавяме дубликат
            var exists = await _db.ForbiddenWords.AnyAsync(x => x.Word.ToLower() == word.ToLower());
            if (!exists)
            {
                _db.ForbiddenWords.Add(new ForbiddenWord
                {
                    Word = word,
                    MatchWholeWord = matchWholeWord,
                    IgnoreCase = ignoreCase,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index), new { tab = "active" });
        }

        [HttpPost("/ForumMod/ForbiddenWords/Toggle/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id)
        {
            var item = await _db.ForbiddenWords.FirstOrDefaultAsync(x => x.Id == id);
            if (item == null) return RedirectToAction(nameof(Index));

            item.IsActive = !item.IsActive;
            await _db.SaveChangesAsync();

            return RedirectToAction(nameof(Index), new { tab = item.IsActive ? "active" : "disabled" });
        }

        [HttpPost("/ForumMod/ForbiddenWords/Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _db.ForbiddenWords.FirstOrDefaultAsync(x => x.Id == id);
            if (item == null) return RedirectToAction(nameof(Index));

            _db.ForbiddenWords.Remove(item);
            await _db.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}
