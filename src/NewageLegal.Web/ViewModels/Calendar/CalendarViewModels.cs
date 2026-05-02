using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Models.Calendar;
using System.ComponentModel.DataAnnotations;

namespace NewageLegal.Web.ViewModels.Calendar;

// ── FullCalendar JSON event ───────────────────────────────────────────────────
public class CalendarEventJsonViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Start { get; set; } = string.Empty;
    public string? End { get; set; }
    public bool AllDay { get; set; }
    public string Color { get; set; } = "#696cff";
    public string TextColor { get; set; } = "#ffffff";
    public string EventType { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Location { get; set; }
    public string? CaseNumber { get; set; }
    public string? ClientName { get; set; }
    public bool IsReadOnly { get; set; } = false;
    public string Source { get; set; } = "manual"; // manual, task, case
}

// ── Create / Edit form ────────────────────────────────────────────────────────
public class CalendarEventFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Title is required")]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Required(ErrorMessage = "Start date is required")]
    [Display(Name = "Start")]
    public DateTime Start { get; set; } = DateTime.Now;

    [Display(Name = "End")]
    public DateTime? End { get; set; }

    [Display(Name = "All Day")]
    public bool IsAllDay { get; set; } = false;

    [Display(Name = "Event Type")]
    public CalendarEventType EventType { get; set; } = CalendarEventType.Other;

    [Display(Name = "Case (optional)")]
    public Guid? CaseId { get; set; }

    [Display(Name = "Client (optional)")]
    public Guid? ClientId { get; set; }

    [MaxLength(300)]
    public string? Location { get; set; }

    // Dropdowns
    public List<SelectListItem> Cases { get; set; } = new();
    public List<SelectListItem> Clients { get; set; } = new();
}
