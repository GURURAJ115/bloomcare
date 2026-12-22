using LeanPcos.Api.Data;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

/// <summary>
/// External cron webhook endpoints (for free cron-job.org / GitHub Actions triggers in Phase 3).
/// Protected via X-Job-Secret header so free hosts like Render can safely sleep & wake cleanly.
/// </summary>
[ApiController]
[Route("api/jobs")]
public class JobsController(
    AppDbContext db,
    ReminderService reminders,
    GeminiAnalysisService geminiAnalysis,
    IConfiguration config) : ControllerBase
{
    private bool IsAuthorized()
    {
        var expected = config["Jobs:Secret"] ?? "bloomcare-local-job-secret";
        var actual = Request.Headers["X-Job-Secret"].FirstOrDefault();
        return !string.IsNullOrWhiteSpace(actual) && actual == expected;
    }

    [HttpPost("run-checks")]
    public async Task<IActionResult> RunReminderChecks()
    {
        if (!IsAuthorized()) return Unauthorized(new { message = "Invalid X-Job-Secret header." });

        var today = DateOnly.FromDateTime(DateTime.Now);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);
        var owners = await db.Users.Where(u => u.Role == AppRoles.User).ToListAsync();
        int created = 0;

        foreach (var owner in owners)
        {
            var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == owner.Id);
            if (profile == null) continue;

            var waterMl = await db.HydrationLogs.Where(h => h.OwnerUserId == owner.Id && h.LogDate == today).SumAsync(h => h.AmountMl);
            var mealsCount = await db.MealLogs.CountAsync(m => m.OwnerUserId == owner.Id && m.LogDate == today);
            var meds = await reminders.GetTodayMedicationsAsync(owner.Id, today, nowTime);
            var alerts = await reminders.BuildPartnerAlertsAsync(owner.Id, today, nowTime, waterMl, profile.WaterTargetMl, mealsCount, meds);

            foreach (var a in alerts)
            {
                var dedupeKey = $"{today:yyyyMMdd}_{a.Id}";
                if (await db.NotificationEvents.AnyAsync(n => n.OwnerUserId == owner.Id && n.DedupeKey == dedupeKey))
                    continue;

                db.NotificationEvents.Add(new NotificationEvent
                {
                    OwnerUserId = owner.Id,
                    RecipientRole = "CareAdmin",
                    Category = a.Category,
                    DedupeKey = dedupeKey,
                    Title = a.Title,
                    Body = a.Detail
                });
                created++;
            }
        }

        await db.SaveChangesAsync();
        return Ok(new { checkedUsers = owners.Count, newNotificationsLogged = created, checkedAtUtc = DateTime.UtcNow });
    }

    [HttpPost("eod-digest")]
    public async Task<IActionResult> RunEndOfDayDigest()
    {
        if (!IsAuthorized()) return Unauthorized(new { message = "Invalid X-Job-Secret header." });

        var today = DateOnly.FromDateTime(DateTime.Now);
        var owners = await db.Users.Where(u => u.Role == AppRoles.User).ToListAsync();
        int generated = 0;

        foreach (var owner in owners)
        {
            await geminiAnalysis.GenerateDailyDigestAsync(owner.Id, today);
            generated++;
        }

        return Ok(new { generatedDigests = generated, date = today.ToString("yyyy-MM-dd") });
    }
}
