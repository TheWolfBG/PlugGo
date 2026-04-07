using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;
using PlugGo.Models;
using PlugGo.ViewModels;

namespace PlugGo.Controllers
{
    [Authorize]
    public class ReservationsController : Controller
    {
        private static readonly string[] DayOrder = new[] { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };

        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ReservationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            var now = DateTime.Now;

            var reservationsToComplete = await _context.Reservations
                .Where(r =>
                    r.UserId == userId &&
                    r.Status != ReservationStatus.Cancelled &&
                    r.Status != ReservationStatus.Completed &&
                    r.EndTime <= now)
                .ToListAsync();

            if (reservationsToComplete.Any())
            {
                foreach (var reservation in reservationsToComplete)
                {
                    reservation.Status = ReservationStatus.Completed;
                }

                await _context.SaveChangesAsync();
            }

            var reservations = await _context.Reservations
                .AsNoTracking()
                .Include(r => r.Station)
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.StartTime)
                .ToListAsync();

            return View(reservations);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var reservation = await _context.Reservations
                .Include(r => r.Station)
                .FirstOrDefaultAsync(m => m.Id == id.Value);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Owner");

            if (!isAdmin && reservation.UserId != userId)
            {
                return Forbid();
            }

            return View(reservation);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? stationId, DateTime? selectedDate)
        {
            if (stationId == null)
            {
                return RedirectToAction("Index", "Map");
            }

            var station = await _context.ChargingStations
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == stationId.Value && s.IsApproved && s.Source == StationSource.App);

            if (station == null)
            {
                return NotFound();
            }

            var date = (selectedDate?.Date ?? DateTime.Today);
            if (date < DateTime.Today)
            {
                date = DateTime.Today;
            }

            var viewModel = await BuildCreateViewModelAsync(station, date);

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ReservationCreateViewModel model)
        {
            var station = await _context.ChargingStations
                .FirstOrDefaultAsync(s => s.Id == model.StationId && s.IsApproved && s.Source == StationSource.App);

            if (station == null)
            {
                return NotFound();
            }

            if (model.SelectedDate < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.SelectedDate), "Не може да се прави резервация за минала дата.");
            }

            if (!TimeSpan.TryParseExact(model.StartHour ?? string.Empty, @"hh\:mm", CultureInfo.InvariantCulture, out var startTimeOfDay))
            {
                ModelState.AddModelError(nameof(model.StartHour), "Невалиден начален час.");
            }

            if (!TimeSpan.TryParseExact(model.EndHour ?? string.Empty, @"hh\:mm", CultureInfo.InvariantCulture, out var endTimeOfDay))
            {
                ModelState.AddModelError(nameof(model.EndHour), "Невалиден краен час.");
            }

            var startDateTime = model.SelectedDate.Date.Add(startTimeOfDay);
            var endDateTime = model.SelectedDate.Date.Add(endTimeOfDay);

            if (ModelState.IsValid && endDateTime <= startDateTime)
            {
                ModelState.AddModelError(string.Empty, "Крайният час трябва да е след началния.");
            }

            if (ModelState.IsValid && startDateTime < DateTime.Now)
            {
                ModelState.AddModelError(string.Empty, "Не може да правиш резервация в минал момент.");
            }

            var openingResult = TryGetWorkingWindowForDate(station.OpeningHours, model.SelectedDate);
            if (ModelState.IsValid && !openingResult.IsOpen)
            {
                ModelState.AddModelError(string.Empty, "Станцията не работи на избраната дата.");
            }

            if (ModelState.IsValid && openingResult.IsOpen)
            {
                if (startTimeOfDay < openingResult.OpenFrom || endTimeOfDay > openingResult.OpenTo)
                {
                    ModelState.AddModelError(string.Empty, "Избраният интервал е извън работното време на станцията.");
                }
            }

            if (ModelState.IsValid)
            {
                var hasConflict = await _context.Reservations.AnyAsync(r =>
                    r.StationId == model.StationId &&
                    r.Status != ReservationStatus.Cancelled &&
                    startDateTime < r.EndTime &&
                    endDateTime > r.StartTime);

                if (hasConflict)
                {
                    ModelState.AddModelError(string.Empty, "Избраният часови интервал вече е зает.");
                }
            }

            if (!ModelState.IsValid)
            {
                var retryModel = await BuildCreateViewModelAsync(station, model.SelectedDate);
                retryModel.StartHour = model.StartHour;
                retryModel.EndHour = model.EndHour;
                return View(retryModel);
            }

            var userId = _userManager.GetUserId(User);
            var reservation = new Reservation
            {
                UserId = userId!,
                StationId = station.Id,
                StartTime = startDateTime,
                EndTime = endDateTime,
                Status = ReservationStatus.Confirmed
            };

            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Резервацията е създадена успешно.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var reservation = await _context.Reservations
                .Include(r => r.Station)
                .FirstOrDefaultAsync(r => r.Id == id.Value);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Owner");

            if (!isAdmin && reservation.UserId != userId)
            {
                return Forbid();
            }

            if (reservation.StartTime <= DateTime.Now || reservation.Status == ReservationStatus.Cancelled)
            {
                TempData["Info"] = "Тази резервация не може да се редактира.";
                return RedirectToAction(nameof(Index));
            }

            var viewModel = await BuildCreateViewModelAsync(reservation.Station, reservation.StartTime.Date);
            viewModel.ReservationId = reservation.Id;
            viewModel.StartHour = reservation.StartTime.ToString("HH:mm");
            viewModel.EndHour = reservation.EndTime.ToString("HH:mm");
            viewModel.IsEditMode = true;

            return View("Create", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ReservationCreateViewModel model)
        {
            if (id != model.ReservationId)
            {
                return NotFound();
            }

            var reservation = await _context.Reservations
                .Include(r => r.Station)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Owner");

            if (!isAdmin && reservation.UserId != userId)
            {
                return Forbid();
            }

            if (reservation.StartTime <= DateTime.Now || reservation.Status == ReservationStatus.Cancelled)
            {
                TempData["Info"] = "Тази резервация не може да се редактира.";
                return RedirectToAction(nameof(Index));
            }

            if (reservation.StationId != model.StationId)
            {
                return NotFound();
            }

            if (model.SelectedDate < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.SelectedDate), "Не може да се прави резервация за минала дата.");
            }

            if (!TimeSpan.TryParseExact(model.StartHour ?? string.Empty, @"hh\:mm", CultureInfo.InvariantCulture, out var startTimeOfDay))
            {
                ModelState.AddModelError(nameof(model.StartHour), "Невалиден начален час.");
            }

            if (!TimeSpan.TryParseExact(model.EndHour ?? string.Empty, @"hh\:mm", CultureInfo.InvariantCulture, out var endTimeOfDay))
            {
                ModelState.AddModelError(nameof(model.EndHour), "Невалиден краен час.");
            }

            var startDateTime = model.SelectedDate.Date.Add(startTimeOfDay);
            var endDateTime = model.SelectedDate.Date.Add(endTimeOfDay);

            if (ModelState.IsValid && endDateTime <= startDateTime)
            {
                ModelState.AddModelError(string.Empty, "Крайният час трябва да е след началния.");
            }

            if (ModelState.IsValid && startDateTime < DateTime.Now)
            {
                ModelState.AddModelError(string.Empty, "Не може да правиш резервация в минал момент.");
            }

            var openingResult = TryGetWorkingWindowForDate(reservation.Station.OpeningHours, model.SelectedDate);
            if (ModelState.IsValid && !openingResult.IsOpen)
            {
                ModelState.AddModelError(string.Empty, "Станцията не работи на избраната дата.");
            }

            if (ModelState.IsValid && openingResult.IsOpen)
            {
                if (startTimeOfDay < openingResult.OpenFrom || endTimeOfDay > openingResult.OpenTo)
                {
                    ModelState.AddModelError(string.Empty, "Избраният интервал е извън работното време на станцията.");
                }
            }

            if (ModelState.IsValid)
            {
                var hasConflict = await _context.Reservations.AnyAsync(r =>
                    r.Id != reservation.Id &&
                    r.StationId == reservation.StationId &&
                    r.Status != ReservationStatus.Cancelled &&
                    startDateTime < r.EndTime &&
                    endDateTime > r.StartTime);

                if (hasConflict)
                {
                    ModelState.AddModelError(string.Empty, "Избраният часови интервал вече е зает.");
                }
            }

            if (!ModelState.IsValid)
            {
                var retryModel = await BuildCreateViewModelAsync(reservation.Station, model.SelectedDate);
                retryModel.ReservationId = reservation.Id;
                retryModel.StartHour = model.StartHour;
                retryModel.EndHour = model.EndHour;
                retryModel.IsEditMode = true;
                return View("Create", retryModel);
            }

            reservation.StartTime = startDateTime;
            reservation.EndTime = endDateTime;
            reservation.Status = ReservationStatus.Confirmed;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Резервацията е редактирана успешно.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var reservation = await _context.Reservations
                .Include(r => r.Station)
                .FirstOrDefaultAsync(m => m.Id == id.Value);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Owner");

            if (!isAdmin && reservation.UserId != userId)
            {
                return Forbid();
            }

            return View(reservation);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var reservation = await _context.Reservations.FirstOrDefaultAsync(r => r.Id == id);
            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Owner");

            if (!isAdmin && reservation.UserId != userId)
            {
                return Forbid();
            }

            _context.Reservations.Remove(reservation);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Резервацията е изтрита успешно.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var reservation = await _context.Reservations
                .Include(r => r.Station)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (reservation.UserId != userId)
            {
                return Forbid();
            }

            if (reservation.Status == ReservationStatus.Cancelled)
            {
                TempData["Info"] = "Резервацията вече е отказана.";
                return RedirectToAction(nameof(Index));
            }

            var latestCancelTime = reservation.StartTime.AddHours(-2);

            if (DateTime.Now > latestCancelTime)
            {
                TempData["Info"] = "Резервацията може да бъде отменена най-късно до 2 часа преди началото.";
                return RedirectToAction(nameof(Index));
            }

            reservation.Status = ReservationStatus.Cancelled;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Резервацията е отменена успешно.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> GetAvailability(int stationId, DateTime date)
        {
            var station = await _context.ChargingStations
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == stationId && s.IsApproved && s.Source == StationSource.App);

            if (station == null)
            {
                return NotFound();
            }

            var result = await BuildAvailabilityAsync(station, date.Date);

            return Json(new
            {
                stationId = stationId,
                date = date.ToString("yyyy-MM-dd"),
                isOpen = result.IsOpen,
                message = result.Message,
                workingStart = result.WorkingStart,
                workingEnd = result.WorkingEnd,
                occupiedSlots = result.OccupiedSlots,
                availableSlots = result.AvailableSlots
            });
        }

        private async Task<ReservationCreateViewModel> BuildCreateViewModelAsync(ChargingStation station, DateTime selectedDate)
        {
            var availability = await BuildAvailabilityAsync(station, selectedDate.Date);

            return new ReservationCreateViewModel
            {
                StationId = station.Id,
                StationName = station.Name,
                StationAddress = station.Address,
                StationDescription = station.Description,
                OpeningHours = station.OpeningHours,
                ConnectorTypesCsv = station.ConnectorTypesCsv,
                PriceEurPerKwh = station.PriceEurPerKwh,
                SelectedDate = selectedDate.Date,
                WorkingStart = availability.WorkingStart,
                WorkingEnd = availability.WorkingEnd,
                IsOpenOnSelectedDate = availability.IsOpen,
                AvailabilityMessage = availability.Message,
                OccupiedSlots = availability.OccupiedSlots,
                AvailableSlots = availability.AvailableSlots
            };
        }

        private async Task<AvailabilityResult> BuildAvailabilityAsync(ChargingStation station, DateTime date)
        {
            var workingWindow = TryGetWorkingWindowForDate(station.OpeningHours, date);
            if (!workingWindow.IsOpen)
            {
                return new AvailabilityResult
                {
                    IsOpen = false,
                    Message = "Станцията не работи на избраната дата.",
                    WorkingStart = null,
                    WorkingEnd = null,
                    OccupiedSlots = new List<string>(),
                    AvailableSlots = new List<string>()
                };
            }

            var reservations = await _context.Reservations
                .AsNoTracking()
                .Where(r =>
                    r.StationId == station.Id &&
                    r.Status != ReservationStatus.Cancelled &&
                    r.StartTime.Date == date.Date)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            var occupiedSlots = reservations
                .Select(r => $"{r.StartTime:HH:mm} - {r.EndTime:HH:mm}")
                .ToList();

            var availableSlots = BuildAvailableSlots(date, workingWindow.OpenFrom, workingWindow.OpenTo, reservations);

            return new AvailabilityResult
            {
                IsOpen = true,
                Message = availableSlots.Count > 0
                    ? "Избери свободен часови интервал."
                    : "Няма свободни слотове за избраната дата.",
                WorkingStart = workingWindow.OpenFrom.ToString(@"hh\:mm"),
                WorkingEnd = workingWindow.OpenTo.ToString(@"hh\:mm"),
                OccupiedSlots = occupiedSlots,
                AvailableSlots = availableSlots
            };
        }

        private static List<string> BuildAvailableSlots(DateTime date, TimeSpan openFrom, TimeSpan openTo, List<Reservation> reservations)
        {
            var slots = new List<string>();
            var now = DateTime.Now;
            var current = openFrom;
            var slotSize = TimeSpan.FromHours(1);

            while (current + slotSize <= openTo)
            {
                var slotStart = date.Date.Add(current);
                var slotEnd = slotStart.Add(slotSize);

                var overlaps = reservations.Any(r => slotStart < r.EndTime && slotEnd > r.StartTime);
                var isPast = slotStart < now;

                if (!overlaps && !isPast)
                {
                    slots.Add($"{slotStart:HH:mm} - {slotEnd:HH:mm}");
                }

                current = current.Add(slotSize);
            }

            return slots;
        }

        private static WorkingWindowResult TryGetWorkingWindowForDate(string? openingHours, DateTime date)
        {
            if (string.IsNullOrWhiteSpace(openingHours))
            {
                return WorkingWindowResult.Closed();
            }

            var raw = openingHours.Trim();
            if (Is247Text(raw))
            {
                return WorkingWindowResult.OpenAllDay();
            }

            try
            {
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;

                if (root.TryGetProperty("is247", out var is247Property) &&
                    is247Property.ValueKind == JsonValueKind.True)
                {
                    return WorkingWindowResult.OpenAllDay();
                }

                if (root.TryGetProperty("days", out var daysProperty) &&
                    daysProperty.ValueKind == JsonValueKind.Object)
                {
                    var key = GetDayKey(date.DayOfWeek);
                    if (!daysProperty.TryGetProperty(key, out var dayNode))
                    {
                        return WorkingWindowResult.Closed();
                    }

                    if (dayNode.ValueKind != JsonValueKind.Object)
                    {
                        return WorkingWindowResult.Closed();
                    }

                    var isOpen = dayNode.TryGetProperty("open", out var openProperty) &&
                                 openProperty.ValueKind == JsonValueKind.True;

                    if (!isOpen)
                    {
                        return WorkingWindowResult.Closed();
                    }

                    var from = dayNode.TryGetProperty("from", out var fromProperty) && fromProperty.ValueKind == JsonValueKind.String
                        ? fromProperty.GetString()
                        : null;

                    var to = dayNode.TryGetProperty("to", out var toProperty) && toProperty.ValueKind == JsonValueKind.String
                        ? toProperty.GetString()
                        : null;

                    if (!TryParseHour(from, out var fromTime) || !TryParseHour(to, out var toTime))
                    {
                        return WorkingWindowResult.Closed();
                    }

                    if (fromTime >= toTime)
                    {
                        return WorkingWindowResult.Closed();
                    }

                    return WorkingWindowResult.Open(fromTime, toTime);
                }
            }
            catch
            {
            }

            var normalized = TryNormalizePlainTextOpeningHours(raw);
            if (normalized != null)
            {
                return TryGetWorkingWindowForDate(normalized, date);
            }

            return WorkingWindowResult.Closed();
        }

        private static string? TryNormalizePlainTextOpeningHours(string raw)
        {
            try
            {
                var lower = raw.Trim().ToLowerInvariant();
                if (Is247Text(lower))
                {
                    return "{\"is247\":true}";
                }

                var dayMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["mon"] = "mon",
                    ["monday"] = "mon",
                    ["пон"] = "mon",
                    ["понеделник"] = "mon",

                    ["tue"] = "tue",
                    ["tuesday"] = "tue",
                    ["вто"] = "tue",
                    ["вторник"] = "tue",

                    ["wed"] = "wed",
                    ["wednesday"] = "wed",
                    ["сря"] = "wed",
                    ["сряда"] = "wed",

                    ["thu"] = "thu",
                    ["thursday"] = "thu",
                    ["чет"] = "thu",
                    ["четвъртък"] = "thu",

                    ["fri"] = "fri",
                    ["friday"] = "fri",
                    ["пет"] = "fri",
                    ["петък"] = "fri",

                    ["sat"] = "sat",
                    ["saturday"] = "sat",
                    ["съб"] = "sat",
                    ["събота"] = "sat",

                    ["sun"] = "sun",
                    ["sunday"] = "sun",
                    ["нед"] = "sun",
                    ["неделя"] = "sun"
                };

                var days = DayOrder.ToDictionary(
                    d => d,
                    d => new DayInfo { open = false, from = null, to = null });

                var parts = raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                foreach (var part in parts)
                {
                    var pieces = part.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (pieces.Length < 2)
                    {
                        continue;
                    }

                    var timePart = pieces[^1];
                    var dayPart = string.Join(" ", pieces.Take(pieces.Length - 1));

                    var hours = timePart.Replace('–', '-').Replace('—', '-').Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (hours.Length != 2)
                    {
                        continue;
                    }

                    if (!NormalizeHour(hours[0], out var from) || !NormalizeHour(hours[1], out var to))
                    {
                        continue;
                    }

                    foreach (var dayKey in ExpandDays(dayPart, dayMap))
                    {
                        if (days.ContainsKey(dayKey))
                        {
                            days[dayKey] = new DayInfo
                            {
                                open = true,
                                from = from,
                                to = to
                            };
                        }
                    }
                }

                if (!days.Values.Any(x => x.open))
                {
                    return null;
                }

                return JsonSerializer.Serialize(new
                {
                    days
                });
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<string> ExpandDays(string input, Dictionary<string, string> dayMap)
        {
            var normalized = input.Replace("—", "-").Replace("–", "-").Trim();

            if (normalized.Contains('-'))
            {
                var range = normalized.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (range.Length == 2)
                {
                    var start = MapDay(range[0], dayMap);
                    var end = MapDay(range[1], dayMap);

                    var startIndex = Array.IndexOf(DayOrder, start);
                    var endIndex = Array.IndexOf(DayOrder, end);

                    if (startIndex >= 0 && endIndex >= 0)
                    {
                        if (startIndex <= endIndex)
                        {
                            for (var i = startIndex; i <= endIndex; i++)
                            {
                                yield return DayOrder[i];
                            }
                        }
                        else
                        {
                            for (var i = startIndex; i < DayOrder.Length; i++)
                            {
                                yield return DayOrder[i];
                            }

                            for (var i = 0; i <= endIndex; i++)
                            {
                                yield return DayOrder[i];
                            }
                        }
                    }
                }

                yield break;
            }

            var mapped = MapDay(normalized, dayMap);
            if (!string.IsNullOrWhiteSpace(mapped))
            {
                yield return mapped;
            }
        }

        private static string MapDay(string input, Dictionary<string, string> dayMap)
        {
            var key = input.Trim().TrimEnd('.');

            return dayMap.TryGetValue(key, out var value) ? value : string.Empty;
        }

        private static bool NormalizeHour(string input, out string result)
        {
            result = string.Empty;
            var text = input.Trim();

            if (!text.Contains(':'))
            {
                text += ":00";
            }

            if (!TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var time))
            {
                return false;
            }

            result = $"{(int)time.TotalHours:00}:{time.Minutes:00}";
            return true;
        }

        private static bool TryParseHour(string? value, out TimeSpan time)
        {
            time = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            return TimeSpan.TryParseExact(value, @"hh\:mm", CultureInfo.InvariantCulture, out time)
                   || TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out time);
        }

        private static bool Is247Text(string raw)
        {
            var text = raw.Trim().ToLowerInvariant();
            return text == "24/7" ||
                   text == "24h" ||
                   text == "24ч" ||
                   text == "нонстоп" ||
                   text == "nonstop";
        }

        private static string GetDayKey(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Monday => "mon",
                DayOfWeek.Tuesday => "tue",
                DayOfWeek.Wednesday => "wed",
                DayOfWeek.Thursday => "thu",
                DayOfWeek.Friday => "fri",
                DayOfWeek.Saturday => "sat",
                DayOfWeek.Sunday => "sun",
                _ => "mon"
            };
        }

        private sealed class DayInfo
        {
            public bool open { get; set; }
            public string? from { get; set; }
            public string? to { get; set; }
        }

        private sealed class WorkingWindowResult
        {
            public bool IsOpen { get; private set; }
            public TimeSpan OpenFrom { get; private set; }
            public TimeSpan OpenTo { get; private set; }

            public static WorkingWindowResult Closed()
            {
                return new WorkingWindowResult
                {
                    IsOpen = false,
                    OpenFrom = TimeSpan.Zero,
                    OpenTo = TimeSpan.Zero
                };
            }

            public static WorkingWindowResult OpenAllDay()
            {
                return new WorkingWindowResult
                {
                    IsOpen = true,
                    OpenFrom = TimeSpan.Zero,
                    OpenTo = new TimeSpan(23, 59, 0)
                };
            }

            public static WorkingWindowResult Open(TimeSpan from, TimeSpan to)
            {
                return new WorkingWindowResult
                {
                    IsOpen = true,
                    OpenFrom = from,
                    OpenTo = to
                };
            }
        }

        private sealed class AvailabilityResult
        {
            public bool IsOpen { get; set; }
            public string Message { get; set; } = string.Empty;
            public string? WorkingStart { get; set; }
            public string? WorkingEnd { get; set; }
            public List<string> OccupiedSlots { get; set; } = new List<string>();
            public List<string> AvailableSlots { get; set; } = new List<string>();
        }
    }
}