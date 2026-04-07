using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PlugGo.Models;
using PlugGo.Data;
using Microsoft.EntityFrameworkCore;

namespace PlugGo.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var model = new HomeStatsViewModel
            {
                StationsCreated = await _context.ChargingStations
                    .CountAsync(s => s.Source == StationSource.App),

                SuccessfulReservations = await _context.Reservations
                    .CountAsync(r => r.Status == ReservationStatus.Completed),

                RegisteredUsers = await _context.Users.CountAsync(),

                ForumTopics = await _context.ForumTopics
                    .CountAsync(t => !t.IsDeleted && t.IsApproved)
            };

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}