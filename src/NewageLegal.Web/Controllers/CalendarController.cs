using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Calendar;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Core.Models.SystemLogs;
using NewageLegal.Data.TenantDb;
using NewageLegal.Web.ViewModels.Calendar;

namespace NewageLegal.Web.Controllers;

[Authorize]
public class CalendarController : Controller
{
    private readonly TenantDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public CalendarController(TenantDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ── INDEX (calendar view) ─────────────────────────────────────────────────
    public IActionResult Index()
    {
        return View();
    }

    // ── EVENTS FEED (JSON for FullCalendar) ───────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Events(string start, string end)
    {
        var startDate = DateTime.Parse(
            start.Replace(" ", "+"), null,
            System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();
        var endDate = DateTime.Parse(
            end.Replace(" ", "+"), null,
            System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();

        var events = new List<CalendarEventJsonViewModel>();

        // 1. Manual calendar events
        var calEvents = await _db.CalendarEvents
            .Include(e => e.Case)
            .Include(e => e.Client)
            .Include(e => e.CreatedBy)
            .Where(e => !e.IsDeleted &&
                e.Start >= startDate && e.Start <= endDate)
            .ToListAsync();

        foreach (var e in calEvents)
        {
            events.Add(new CalendarEventJsonViewModel
            {
                Id = e.Id.ToString(),
                Title = e.Title,
                Start = e.Start.ToString("yyyy-MM-ddTHH:mm:ss"),
                End = e.End?.ToString("yyyy-MM-ddTHH:mm:ss"),
                AllDay = e.IsAllDay,
                Color = EventTypeColor(e.EventType),
                TextColor = "#ffffff",
                EventType = e.EventType.ToString(),
                Description = e.Description,
                Location = e.Location,
                CaseNumber = e.Case?.CaseNumber,
                ClientName = e.Client?.DisplayName,
                IsReadOnly = false,
                Source = "manual"
            });
        }

        // 2. Task due dates (read-only overlay)
        var tasks = await _db.Tasks
            .Where(t => !t.IsDeleted &&
                t.DueDate.HasValue &&
                t.DueDate >= startDate && t.DueDate <= endDate &&
                !t.TaskStatus.IsCompletedState)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.DueDate,
                t.CaseId,
                CaseNumber = t.Case != null ? t.Case.CaseNumber : null
            })
            .ToListAsync();

        foreach (var t in tasks)
        {
            events.Add(new CalendarEventJsonViewModel
            {
                Id = "task-" + t.Id,
                Title = "⏰ " + t.Title,
                Start = t.DueDate!.Value.ToString("yyyy-MM-ddTHH:mm:ss"),
                AllDay = false,
                Color = "#fd7e14",
                TextColor = "#ffffff",
                EventType = "TaskDue",
                CaseNumber = t.CaseNumber,
                IsReadOnly = true,
                Source = "task"
            });
        }

        // 3. Case court dates (read-only overlay)
        var cases = await _db.Cases
            .Where(c => !c.IsDeleted &&
                c.CourtReference != null &&
                c.OpenedDate >= DateOnly.FromDateTime(startDate) &&
                c.OpenedDate <= DateOnly.FromDateTime(endDate))
            .Select(c => new
            {
                c.Id,
                c.CaseNumber,
                c.Title,
                c.CourtReference,
                c.OpenedDate
            })
            .ToListAsync();

        foreach (var c in cases)
        {
            events.Add(new CalendarEventJsonViewModel
            {
                Id = "case-" + c.Id,
                Title = "⚖️ " + c.CaseNumber,
                Start = c.OpenedDate.ToDateTime(TimeOnly.MinValue)
                    .ToString("yyyy-MM-ddTHH:mm:ss"),
                AllDay = true,
                Color = "#6f42c1",
                TextColor = "#ffffff",
                EventType = "CourtDate",
                Description = c.Title,
                CaseNumber = c.CaseNumber,
                IsReadOnly = true,
                Source = "case"
            });
        }

        return Json(events);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Create(string? start)
    {
        var vm = await BuildFormViewModelAsync();
        if (DateTime.TryParse(start, out var parsedStart))
            vm.Start = parsedStart;

        return PartialView("_EventModal", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CalendarEventFormViewModel vm)
    {
        if (!ModelState.IsValid)
            return Json(new { success = false, errors = ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        var calEvent = new CalendarEvent
        {
            Title = vm.Title,
            Description = vm.Description,
            Start = vm.Start,
            End = vm.End,
            IsAllDay = vm.IsAllDay,
            EventType = vm.EventType,
            ColorHex = EventTypeColor(vm.EventType),
            CaseId = vm.CaseId,
            ClientId = vm.ClientId,
            Location = vm.Location,
            CreatedByUserId = userId,
            UpdatedByUserId = userId
        };

        _db.CalendarEvents.Add(calEvent);
        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.System, EventType.Success,
            $"Calendar event created: {calEvent.Title}", calEvent.Id, "CalendarEvent");

        return Json(new { success = true, id = calEvent.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var calEvent = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted);

        if (calEvent == null) return NotFound();

        var vm = await BuildFormViewModelAsync();
        vm.Id = calEvent.Id;
        vm.Title = calEvent.Title;
        vm.Description = calEvent.Description;
        vm.Start = calEvent.Start;
        vm.End = calEvent.End;
        vm.IsAllDay = calEvent.IsAllDay;
        vm.EventType = calEvent.EventType;
        vm.CaseId = calEvent.CaseId;
        vm.ClientId = calEvent.ClientId;
        vm.Location = calEvent.Location;

        return PartialView("_EventModal", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, CalendarEventFormViewModel vm)
    {
        if (!ModelState.IsValid)
            return Json(new { success = false, errors = ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });

        var calEvent = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted);

        if (calEvent == null)
            return Json(new { success = false, errors = new[] { "Event not found." } });

        var userId = Guid.Parse(_userManager.GetUserId(User)!);

        calEvent.Title = vm.Title;
        calEvent.Description = vm.Description;
        calEvent.Start = vm.Start;
        calEvent.End = vm.End;
        calEvent.IsAllDay = vm.IsAllDay;
        calEvent.EventType = vm.EventType;
        calEvent.ColorHex = EventTypeColor(vm.EventType);
        calEvent.CaseId = vm.CaseId;
        calEvent.ClientId = vm.ClientId;
        calEvent.Location = vm.Location;
        calEvent.UpdatedAt = DateTime.UtcNow;
        calEvent.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();

        return Json(new { success = true });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var calEvent = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted);

        if (calEvent == null)
            return Json(new { success = false });

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        calEvent.IsDeleted = true;
        calEvent.DeletedAt = DateTime.UtcNow;
        calEvent.DeletedByUserId = userId;

        await _db.SaveChangesAsync();

        await LogAsync(SystemModule.System, EventType.Success,
            $"Calendar event deleted: {calEvent.Title}", id, "CalendarEvent");

        return Json(new { success = true });
    }

    // ── DRAG / RESIZE (FullCalendar eventDrop / eventResize) ─────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDates(Guid id, DateTime start, DateTime? end, bool allDay)
    {
        var calEvent = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted);

        if (calEvent == null) return Json(new { success = false });

        var userId = Guid.Parse(_userManager.GetUserId(User)!);
        calEvent.Start = start;
        calEvent.End = end;
        calEvent.IsAllDay = allDay;
        calEvent.UpdatedAt = DateTime.UtcNow;
        calEvent.UpdatedByUserId = userId;

        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ── HELPERS ───────────────────────────────────────────────────────────────
    private async Task<CalendarEventFormViewModel> BuildFormViewModelAsync()
    {
        var vm = new CalendarEventFormViewModel
        {
            Cases = await _db.Cases
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.CaseNumber + " — " + c.Title
                }).ToListAsync(),

            Clients = await _db.Clients
                .Where(c => !c.IsDeleted && c.IsActive)
                .OrderBy(c => c.DisplayName)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.DisplayName
                }).ToListAsync()
        };

        return vm;
    }

    private static string EventTypeColor(CalendarEventType type) => type switch
    {
        CalendarEventType.Hearing    => "#dc3545",
        CalendarEventType.Meeting    => "#0d6efd",
        CalendarEventType.Deadline   => "#fd7e14",
        CalendarEventType.Reminder   => "#20c997",
        CalendarEventType.CourtDate  => "#6f42c1",
        _                            => "#696cff"
    };

    private async Task LogAsync(SystemModule module, EventType type,
        string message, Guid? entityId = null, string? entityType = null)
    {
        var user = await _userManager.GetUserAsync(User);
        _db.EventLogs.Add(new EventLog
        {
            Event = message,
            EventType = type,
            Module = module,
            UserId = user?.Id,
            UserName = user?.Email,
            EntityId = entityId,
            EntityType = entityType
        });
        await _db.SaveChangesAsync();
    }
}
