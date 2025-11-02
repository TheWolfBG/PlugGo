using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PlugGo.Controllers
{
    [Authorize]
    public class ConnectorsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ConnectorsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Connectors
        public async Task<IActionResult> Index()
        {
            var applicationDbContext = _context.Connectors.Include(c => c.Station);
            return View(await applicationDbContext.ToListAsync());
        }

        // GET: Connectors/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var connector = await _context.Connectors
                .Include(c => c.Station)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (connector == null)
            {
                return NotFound();
            }

            return View(connector);
        }

        // GET: Connectors/Create
        public IActionResult Create()
        {
            ViewData["StationId"] = new SelectList(_context.ChargingStations, "Id", "Name");
            return View();
        }

        // POST: Connectors/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,StationId,Type,Current,PowerKW,Quantity,PricePerKWh")] Connector connector)
        {
            if (ModelState.IsValid)
            {
                _context.Add(connector);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["StationId"] = new SelectList(_context.ChargingStations, "Id", "Name", connector.StationId);
            return View(connector);
        }

        // GET: Connectors/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var connector = await _context.Connectors.FindAsync(id);
            if (connector == null)
            {
                return NotFound();
            }
            ViewData["StationId"] = new SelectList(_context.ChargingStations, "Id", "Name", connector.StationId);
            return View(connector);
        }

        // POST: Connectors/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,StationId,Type,Current,PowerKW,Quantity,PricePerKWh")] Connector connector)
        {
            if (id != connector.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(connector);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ConnectorExists(connector.Id))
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
            ViewData["StationId"] = new SelectList(_context.ChargingStations, "Id", "Name", connector.StationId);
            return View(connector);
        }

        // GET: Connectors/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var connector = await _context.Connectors
                .Include(c => c.Station)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (connector == null)
            {
                return NotFound();
            }

            return View(connector);
        }

        // POST: Connectors/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var connector = await _context.Connectors.FindAsync(id);
            if (connector != null)
            {
                _context.Connectors.Remove(connector);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ConnectorExists(int id)
        {
            return _context.Connectors.Any(e => e.Id == id);
        }
    }
}
