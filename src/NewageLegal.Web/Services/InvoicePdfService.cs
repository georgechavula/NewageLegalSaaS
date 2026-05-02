using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using NewageLegal.Web.ViewModels.Invoices;
using NewageLegal.Core.Models.Billing;

namespace NewageLegal.Web.Services;

public interface IInvoicePdfService
{
    byte[] GenerateInvoicePdf(InvoiceDetailViewModel vm, string firmName, string primaryColor);
}

public class InvoicePdfService : IInvoicePdfService
{
    public byte[] GenerateInvoicePdf(
        InvoiceDetailViewModel vm, string firmName, string primaryColor)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

                // ── Header ──────────────────────────────────────────────────
                page.Header().Element(ComposeHeader);

                // ── Content ──────────────────────────────────────────────────
                page.Content().PaddingTop(16).Column(col =>
                {
                    // Bill to + Matter
                    col.Item().Row(row =>
                    {
                        // Bill To
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2)
                            .Padding(12).Column(c =>
                            {
                                c.Item().Text("BILL TO")
                                    .FontSize(8).FontColor(Colors.Grey.Medium)
                                    .Bold().LetterSpacing(1);
                                c.Item().PaddingTop(4).Text(vm.ClientName).Bold().FontSize(11);
                                if (vm.ClientAddress != null)
                                    c.Item().Text(vm.ClientAddress).FontColor(Colors.Grey.Darken1);
                                if (vm.ClientEmail != null)
                                    c.Item().Text(vm.ClientEmail).FontColor(Colors.Grey.Darken1);
                            });

                        row.ConstantItem(20);

                        // Matter
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2)
                            .Padding(12).Column(c =>
                            {
                                c.Item().Text("RE: MATTER")
                                    .FontSize(8).FontColor(Colors.Grey.Medium)
                                    .Bold().LetterSpacing(1);
                                c.Item().PaddingTop(4).Text(vm.CaseNumber).Bold().FontSize(11);
                                c.Item().Text(vm.CaseTitle).FontColor(Colors.Grey.Darken1);
                                c.Item().PaddingTop(8).Row(r =>
                                {
                                    r.AutoItem().Text("Date: ").FontColor(Colors.Grey.Medium);
                                    r.AutoItem().Text(vm.InvoiceDate.ToString("dd MMMM yyyy")).Bold();
                                });
                                if (vm.DueDate.HasValue)
                                {
                                    c.Item().Row(r =>
                                    {
                                        r.AutoItem().Text("Due: ").FontColor(Colors.Grey.Medium);
                                        r.AutoItem().Text(vm.DueDate?.ToString("dd MMMM yyyy"))
                                            .Bold()
                                            .FontColor(vm.IsOverdue ? Colors.Red.Medium : Colors.Black);
                                    });
                                }
                                if (vm.IsOverdue)
                                    c.Item().PaddingTop(4)
                                        .Background(Colors.Red.Medium)
                                        .Padding(4)
                                        .Text("OVERDUE")
                                        .FontColor(Colors.White).Bold().FontSize(9);
                            });
                    });

                    col.Item().PaddingTop(20);

                    // Professional Fees
                    var timeLines = vm.Lines
                        .Where(l => l.LineType == InvoiceLineType.TimesheetBatch ||
                                    l.LineType == InvoiceLineType.FixedFee).ToList();

                    if (timeLines.Any())
                    {
                        col.Item().Element(x => ComposeSectionHeader(x, "PROFESSIONAL FEES"));
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(5);
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            // Header
                            table.Header(h =>
                            {
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .Text("Description").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Hrs").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Rate (MK)").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Amount (MK)").Bold().FontSize(9);
                            });

                            foreach (var l in timeLines)
                            {
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).Text(l.Description).FontSize(9);

                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight().Text(
                                        l.LineType == InvoiceLineType.TimesheetBatch
                                            ? l.Quantity.ToString("F2")
                                            : "—").FontSize(9);

                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight().Text(
                                        l.LineType == InvoiceLineType.TimesheetBatch
                                            ? l.UnitPrice.ToString("N2")
                                            : "—").FontSize(9);

                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight()
                                    .Text(l.LineTotal.ToString("N2")).Bold().FontSize(9);
                            }
                        });
                        col.Item().PaddingTop(12);
                    }

                    // Services
                    var serviceLines = vm.Lines
                        .Where(l => l.LineType == InvoiceLineType.Service).ToList();

                    if (serviceLines.Any())
                    {
                        col.Item().Element(x => ComposeSectionHeader(x, "SERVICES"));
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(5);
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .Text("Description").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Qty").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Unit Price (MK)").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Amount (MK)").Bold().FontSize(9);
                            });

                            foreach (var l in serviceLines)
                            {
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).Text(l.Description).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight().Text(l.Quantity.ToString()).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight()
                                    .Text(l.UnitPrice.ToString("N2")).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight()
                                    .Text(l.LineTotal.ToString("N2")).Bold().FontSize(9);
                            }
                        });
                        col.Item().PaddingTop(12);
                    }

                    // Disbursements
                    var disbLines = vm.Lines
                        .Where(l => l.LineType == InvoiceLineType.Disbursement).ToList();

                    if (disbLines.Any())
                    {
                        col.Item().Element(x => ComposeSectionHeader(x, "DISBURSEMENTS"));
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(8);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .Text("Description").Bold().FontSize(9);
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(6)
                                    .AlignRight().Text("Amount (MK)").Bold().FontSize(9);
                            });

                            foreach (var l in disbLines)
                            {
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).Text(l.Description).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                    .Padding(6).AlignRight()
                                    .Text(l.LineTotal.ToString("N2")).Bold().FontSize(9);
                            }
                        });
                        col.Item().PaddingTop(12);
                    }

                    // Totals box
                    col.Item().AlignRight().Width(220).Column(totals =>
                    {
                        totals.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                            .Padding(6).Row(r =>
                            {
                                r.RelativeItem().Text("Sub Total").FontColor(Colors.Grey.Darken1);
                                r.AutoItem().Text($"MK {vm.SubTotal:N2}").Bold();
                            });

                        if (vm.LevyEnabled && vm.LevyAmount > 0)
                        {
                            totals.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                                .Padding(6).Row(r =>
                                {
                                    r.RelativeItem().Text(vm.LevyLabel)
                                        .FontColor(Colors.Grey.Darken1);
                                    r.AutoItem().Text($"MK {vm.LevyAmount:N2}");
                                });
                        }

                        if (vm.TaxRate > 0)
                        {
                            totals.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                                .Padding(6).Row(r =>
                                {
                                    r.RelativeItem().Text($"{vm.TaxLabel} ({vm.TaxRate:G29}%)")
                                        .FontColor(Colors.Grey.Darken1);
                                    r.AutoItem().Text($"MK {vm.TaxAmount:N2}");
                                });
                        }

                        totals.Item().Background(Colors.Grey.Lighten3).Padding(8).Row(r =>
                        {
                            r.RelativeItem().Text("TOTAL DUE").Bold().FontSize(11);
                            r.AutoItem().Text($"MK {vm.TotalAmount:N2}").Bold().FontSize(11);
                        });

                        if (vm.AmountPaid > 0)
                        {
                            totals.Item().Padding(6).Row(r =>
                            {
                                r.RelativeItem().Text("Amount Paid")
                                    .FontColor(Colors.Grey.Darken1);
                                r.AutoItem().Text($"(MK {vm.AmountPaid:N2})")
                                    .FontColor(Colors.Green.Darken1);
                            });

                            totals.Item().Background(Colors.Red.Lighten3).Padding(8).Row(r =>
                            {
                                r.RelativeItem().Text("BALANCE DUE").Bold().FontSize(11);
                                r.AutoItem().Text($"MK {vm.BalanceDue:N2}")
                                    .Bold().FontSize(11).FontColor(Colors.Red.Darken1);
                            });
                        }
                    });

                    // Notes
                    if (!string.IsNullOrWhiteSpace(vm.Notes))
                    {
                        col.Item().PaddingTop(16).Border(1).BorderColor(Colors.Grey.Lighten2)
                            .Padding(12).Column(c =>
                            {
                                c.Item().Text("Notes").Bold().FontSize(9)
                                    .FontColor(Colors.Grey.Darken1);
                                c.Item().PaddingTop(4).Text(vm.Notes).FontSize(9);
                            });
                    }
                });

                // ── Footer ───────────────────────────────────────────────────
                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span($"{firmName} · {vm.InvoiceNumber} · Generated ")
                        .FontSize(8).FontColor(Colors.Grey.Medium);
                    t.Span(DateTime.Today.ToString("dd MMM yyyy"))
                        .FontSize(8).FontColor(Colors.Grey.Medium);
                    t.Span(" · Page ").FontSize(8).FontColor(Colors.Grey.Medium);
                    t.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Medium);
                    t.Span(" of ").FontSize(8).FontColor(Colors.Grey.Medium);
                    t.TotalPages().FontSize(8).FontColor(Colors.Grey.Medium);
                });

                // Local helpers
                void ComposeHeader(IContainer c)
                {
                    c.PaddingBottom(16).Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text(firmName).Bold().FontSize(16);
                        });
                        row.ConstantItem(40);
                        row.RelativeItem().AlignRight().Column(col =>
                        {
                            col.Item().Text("INVOICE").Bold().FontSize(22)
                                .FontColor(primaryColor);
                            col.Item().Text(vm.InvoiceNumber)
                                .FontSize(12).FontColor(Colors.Grey.Darken1);
                        });
                    });
                }

                void ComposeSectionHeader(IContainer c, string title)
                {
                    c.PaddingBottom(4).Text(title)
                        .FontSize(8).Bold()
                        .FontColor(Colors.Grey.Medium)
                        .LetterSpacing(1);
                }
            });
        });

        return doc.GeneratePdf();
    }
}
