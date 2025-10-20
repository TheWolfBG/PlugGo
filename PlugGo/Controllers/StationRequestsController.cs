using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;

namespace PlugGo.Controllers
{
    public class StationRequestsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StationRequestsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: StationRequests
        public async Task<IActionResult> Index()
        {
            return View(await _context.StationRequests.ToListAsync());
        }

        // GET: StationRequests/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var stationRequest = await _context.StationRequests
                .FirstOrDefaultAsync(m => m.Id == id);
            if (stationRequest == null)
            {
                return NotFound();
            }

            return View(stationRequest);
        }

        // GET: StationRequests/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: StationRequests/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,RequestedByUserId,Name,Address,Lat,Lng,Notes,Status,CreatedAt")] StationRequest stationRequest)
        {
            if (ModelState.IsValid)
            {
                _context.Add(stationRequest);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(stationRequest);
        }

        // GET: StationRequests/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var stationRequest = await _context.StationRequests.FindAsync(id);
            if (stationRequest == null)
            {
                return NotFound();
            }
            return View(stationRequest);
        }

        // POST: StationRequests/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,RequestedByUserId,Name,Address,Lat,Lng,Notes,Status,CreatedAt")] StationRequest stationRequest)
        {
            if (id != stationRequest.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(stationRequest);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!StationRequestExists(stationRequest.Id))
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
            return View(stationRequest);
        }

        // GET: StationRequests/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var stationRequest = await _context.StationRequests
                .FirstOrDefaultAsync(m => m.Id == id);
            if (stationRequest == null)
            {
                return NotFound();
            }

            return View(stationRequest);
        }

        // POST: StationRequests/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var stationRequest = await _context.StationRequests.FindAsync(id);
            if (stationRequest != null)
            {
                _context.StationRequests.Remove(stationRequest);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool StationRequestExists(int id)
        {
            return _context.StationRequests.Any(e => e.Id == id);
        }
    }
}
