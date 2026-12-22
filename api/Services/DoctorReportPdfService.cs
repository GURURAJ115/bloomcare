using LeanPcos.Api.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LeanPcos.Api.Services;

/// <summary>
/// Generates a clean, doctor-ready 1–2 page Gynecologist Visit Summary PDF
/// covering cycles, gaps, twinges, mood dips, medication adherence & nourishment averages.
/// </summary>
public class DoctorReportPdfService(AppDbContext db)
{
    public async Task<byte[]> GenerateDoctorSummaryPdfAsync(int ownerUserId, int months = 6)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var clampMonths = Math.Clamp(months, 1, 12);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var since = today.AddMonths(-clampMonths);

        var user = await db.Users.FindAsync(ownerUserId);
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerUserId);

        var cycles = await db.PartnerCycleRecords
            .Where(r => r.OwnerUserId == ownerUserId && r.PeriodStartDate >= since)
            .OrderByDescending(r => r.PeriodStartDate)
            .ToListAsync();

        var checkIns = await db.DailyCheckIns
            .Where(c => c.OwnerUserId == ownerUserId && c.LogDate >= since)
            .OrderByDescending(c => c.LogDate)
            .ToListAsync();

        var meals = await db.MealLogs
            .Where(m => m.OwnerUserId == ownerUserId && m.LogDate >= since)
            .ToListAsync();

        var waters = await db.HydrationLogs
            .Where(h => h.OwnerUserId == ownerUserId && h.LogDate >= since)
            .ToListAsync();

        var walks = await db.WalkLogs
            .Where(w => w.OwnerUserId == ownerUserId && w.LogDate >= since)
            .ToListAsync();

        var meds = await db.Medications
            .Where(m => m.OwnerUserId == ownerUserId)
            .ToListAsync();

        var medLogs = await db.MedicationLogs
            .Where(l => l.OwnerUserId == ownerUserId && l.LogDate >= since && l.Status == "completed")
            .ToListAsync();

        // Compute cycle gaps
        var asc = cycles.OrderBy(c => c.PeriodStartDate).ToList();
        var gaps = new List<int>();
        for (int i = 0; i < asc.Count - 1; i++)
        {
            var g = asc[i + 1].PeriodStartDate.DayNumber - asc[i].PeriodStartDate.DayNumber;
            if (g is > 0 and <= 150) gaps.Add(g);
        }
        var avgGapLabel = gaps.Count > 0 ? $"{Math.Round(gaps.Average())} days" : "Need 2+ cycles";

        var mealDays = meals.GroupBy(m => m.LogDate).ToList();
        double avgProtein = mealDays.Count > 0 ? Math.Round(mealDays.Average(g => g.Sum(x => x.EstimatedProteinG)), 1) : 0;
        double avgFiber = mealDays.Count > 0 ? Math.Round(mealDays.Average(g => g.Sum(x => x.EstimatedFiberG)), 1) : 0;

        var waterDays = waters.GroupBy(w => w.LogDate).ToList();
        double avgWaterL = waterDays.Count > 0 ? Math.Round(waterDays.Average(g => g.Sum(x => x.AmountMl)) / 1000.0, 2) : 0;

        var walkDays = walks.GroupBy(w => w.LogDate).ToList();
        int avgSteps = walkDays.Count > 0 ? (int)Math.Round(walkDays.Average(g => g.Sum(x => x.Steps))) : 0;

        double avgFissure = checkIns.Count > 0 ? Math.Round(checkIns.Average(c => c.FissureComfort), 1) : 0;
        var moodCounts = checkIns.GroupBy(c => c.Mood).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} ({g.Count()})").ToList();
        var physicalCounts = checkIns
            .SelectMany(c => c.PhysicalTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .GroupBy(t => t)
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key} ({g.Count()})")
            .ToList();

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor("#2F3A34"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BloomCare — Lean PCOS Clinical Visit Summary").FontSize(17).Bold().FontColor("#35604B");
                            c.Item().Text($"Patient Profile: {user?.DisplayName ?? "Patient"}  |  Age: {profile.Age}  |  Height: {profile.HeightCm} cm  |  Maintenance Goal: {profile.MaintenanceMinKg}–{profile.MaintenanceMaxKg} kg")
                                .FontSize(9).FontColor("#6E7C74");
                        });
                        row.ConstantItem(130).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Window: Last {clampMonths} months").FontSize(9).Bold();
                            c.Item().Text($"Generated: {today:MMM d, yyyy}").FontSize(8.5f).FontColor("#6E7C74");
                        });
                    });
                    col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#BDDAC9");
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(14);

                    // Context Note
                    col.Item().Background("#F1F7F4").Padding(10).Text(
                        $"Health Context: {profile.GoalSummary} Secondary factor: anal fissure management (prioritizing hydration & soft soluble fiber).").FontSize(9);

                    // KPI Grid
                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        void Tile(string label, string val, string color) => row.RelativeItem().Border(1).BorderColor("#E4DACB").Background("#FFFBF5").Padding(8).Column(c =>
                        {
                            c.Item().Text(label).FontSize(7.5f).FontColor("#6E7C74").Bold();
                            c.Item().Text(val).FontSize(12.5f).Bold().FontColor(color);
                        });

                        Tile("AVG CYCLE GAP", avgGapLabel, "#BA543C");
                        Tile("AVG PROTEIN / DAY", $"{avgProtein} g", "#BA543C");
                        Tile("AVG FIBER / DAY", $"{avgFiber} g", "#35604B");
                        Tile("AVG WATER / DAY", $"{avgWaterL} L", "#2B7CB3");
                        Tile("AVG STEPS / DAY", avgSteps.ToString("N0"), "#C97D19");
                    });

                    // Cycle History Table
                    col.Item().Column(section =>
                    {
                        section.Spacing(5);
                        section.Item().Text("1. Logged Menstrual Cycle Dates & Irregularity Gaps").FontSize(12).Bold().FontColor("#35604B");
                        if (cycles.Count == 0)
                        {
                            section.Item().Text("No cycle records logged in this window.").FontSize(9).Italic().FontColor("#6E7C74");
                        }
                        else
                        {
                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.ConstantColumn(80);
                                    cols.ConstantColumn(80);
                                    cols.ConstantColumn(55);
                                    cols.ConstantColumn(60);
                                    cols.ConstantColumn(55);
                                    cols.RelativeColumn();
                                });

                                static IContainer HeaderCell(IContainer c) => c.Background("#5D9B7C").Padding(5);
                                table.Header(h =>
                                {
                                    h.Cell().Element(HeaderCell).Text("Start Date").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HeaderCell).Text("End Date").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HeaderCell).Text("Flow").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HeaderCell).Text("Gap (d)").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HeaderCell).Text("Delayed").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HeaderCell).Text("Notes").FontColor(Colors.White).Bold().FontSize(8.5f);
                                });

                                for (int i = 0; i < cycles.Count; i++)
                                {
                                    var rec = cycles[i];
                                    string gapStr = i > 0 ? $"{cycles[i - 1].PeriodStartDate.DayNumber - rec.PeriodStartDate.DayNumber}d" : "—";
                                    var bg = i % 2 == 0 ? "#FFFFFF" : "#FFFBF5";
                                    IContainer CellStyle(IContainer c) => c.Background(bg).BorderBottom(0.5f).BorderColor("#E4DACB").Padding(5);

                                    table.Cell().Element(CellStyle).Text(rec.PeriodStartDate.ToString("yyyy-MM-dd") + (rec.IsApproximateDate ? "*" : "")).FontSize(8.5f);
                                    table.Cell().Element(CellStyle).Text(rec.PeriodEndDate?.ToString("yyyy-MM-dd") ?? "—").FontSize(8.5f);
                                    table.Cell().Element(CellStyle).Text($"{rec.EstimatedFlowDays} d").FontSize(8.5f);
                                    table.Cell().Element(CellStyle).Text(gapStr).FontSize(8.5f);
                                    table.Cell().Element(CellStyle).Text(rec.WasDelayed ? "Yes" : "No").FontSize(8.5f);
                                    table.Cell().Element(CellStyle).Text(rec.Notes ?? "—").FontSize(8f);
                                }
                            });
                            section.Item().Text("* Indicates approximate start date.").FontSize(7.5f).Italic().FontColor("#6E7C74");
                        }
                    });

                    // Symptoms & Moods
                    col.Item().Column(section =>
                    {
                        section.Spacing(4);
                        section.Item().Text($"2. Mood Patterns & Physical Comfort ({checkIns.Count} check-ins)").FontSize(12).Bold().FontColor("#35604B");
                        section.Item().Text($"Moods reported: {(moodCounts.Count > 0 ? string.Join(", ", moodCounts) : "None logged yet.")}").FontSize(9);
                        section.Item().Text($"Physical symptoms / twinges: {(physicalCounts.Count > 0 ? string.Join(", ", physicalCounts) : "None logged yet.")}").FontSize(9);
                        section.Item().Text($"Average fissure & tummy comfort score: {(checkIns.Count > 0 ? $"{avgFissure} / 5" : "—")}").FontSize(9);
                    });

                    // Medication & Care Adherence
                    col.Item().Column(section =>
                    {
                        section.Spacing(5);
                        section.Item().Text("3. Medications, Supplements & Topical Care Adherence").FontSize(12).Bold().FontColor("#35604B");
                        if (meds.Count == 0)
                        {
                            section.Item().Text("No medications or topical items configured.").FontSize(9).Italic().FontColor("#6E7C74");
                        }
                        else
                        {
                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.RelativeColumn(2);
                                    cols.ConstantColumn(60);
                                    cols.ConstantColumn(65);
                                    cols.ConstantColumn(75);
                                    cols.RelativeColumn(2);
                                });
                                static IContainer HC(IContainer c) => c.Background("#DF755A").Padding(5);
                                table.Header(h =>
                                {
                                    h.Cell().Element(HC).Text("Item").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HC).Text("Type").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HC).Text("Time").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HC).Text("Doses Logged").FontColor(Colors.White).Bold().FontSize(8.5f);
                                    h.Cell().Element(HC).Text("Instructions").FontColor(Colors.White).Bold().FontSize(8.5f);
                                });
                                foreach (var m in meds)
                                {
                                    var loggedCount = medLogs.Count(l => l.MedicationItemId == m.Id);
                                    IContainer CS(IContainer c) => c.BorderBottom(0.5f).BorderColor("#E4DACB").Padding(5);
                                    table.Cell().Element(CS).Text(m.Name).FontSize(8.5f).Bold();
                                    table.Cell().Element(CS).Text(m.ItemType).FontSize(8.5f);
                                    table.Cell().Element(CS).Text(m.ScheduledTime).FontSize(8.5f);
                                    table.Cell().Element(CS).Text($"{loggedCount}").FontSize(8.5f);
                                    table.Cell().Element(CS).Text(m.Instructions).FontSize(8f);
                                }
                            });
                        }
                    });

                    // Medical Disclaimer Box
                    col.Item().Background("#FFF8E8").Border(1).BorderColor("#F0A435").Padding(9).Text(
                        "Disclaimer: Data in this report is self-tracked (with optional partner support). In Lean PCOS, ovulation is frequently delayed, irregular, or anovulatory; calendar intervals are estimates only and should never be relied upon as contraception or 'safe days'. Nutrition estimates combine a curated food catalog with optional multimodal AI analysis.")
                        .FontSize(8).FontColor("#5C4823");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("BloomCare Companion Report  ·  Page ").FontSize(8).FontColor("#6E7C74");
                    x.CurrentPageNumber().FontSize(8).FontColor("#6E7C74");
                    x.Span(" of ").FontSize(8).FontColor("#6E7C74");
                    x.TotalPages().FontSize(8).FontColor("#6E7C74");
                });
            });
        });

        return doc.GeneratePdf();
    }
}
