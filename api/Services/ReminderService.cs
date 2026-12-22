using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

public class ReminderService(AppDbContext db)
{
    public async Task<List<PendingMedDto>> GetTodayMedicationsAsync(int ownerUserId, DateOnly today, TimeOnly nowTime)
    {
        var meds = await db.Medications
            .Where(m => m.OwnerUserId == ownerUserId && m.IsActive)
            .OrderBy(m => m.ScheduledTime)
            .ToListAsync();

        var logs = await db.MedicationLogs
            .Where(l => l.OwnerUserId == ownerUserId && l.LogDate == today)
            .ToListAsync();

        var result = new List<PendingMedDto>();
        foreach (var m in meds)
        {
            var log = logs.FirstOrDefault(l => l.MedicationItemId == m.Id);
            var completed = log?.Status == "completed";
            var isSnoozed = log?.SnoozedUntilUtc != null && log.SnoozedUntilUtc > DateTime.UtcNow && !completed;

            var parsedTime = TimeOnly.TryParse(m.ScheduledTime, out var t) ? t : new TimeOnly(21, 45);
            var diffMinutes = (nowTime.ToTimeSpan() - parsedTime.ToTimeSpan()).TotalMinutes;

            bool needsGentleAttention = !completed && !isSnoozed && diffMinutes >= -30;
            bool partnerAlertDue = !completed && diffMinutes >= m.GraceMinutesBeforePartnerAlert;

            result.Add(new PendingMedDto(
                m.Id,
                m.Name,
                m.ItemType,
                m.TimeWindow,
                m.ScheduledTime,
                m.Instructions,
                m.GraceMinutesBeforePartnerAlert,
                m.RemainingDays,
                completed,
                isSnoozed,
                needsGentleAttention,
                partnerAlertDue
            ));
        }

        return result;
    }

    public async Task<List<CareAdminAlertDto>> BuildPartnerAlertsAsync(
        int ownerUserId,
        DateOnly today,
        TimeOnly nowTime,
        int totalWaterMl,
        int waterTargetMl,
        int mealsCount,
        List<PendingMedDto> meds)
    {
        var alerts = new List<CareAdminAlertDto>();

        // Medicine & Topical Care dual alerts
        foreach (var m in meds.Where(x => x.PartnerAlertDue))
        {
            var verb = m.ItemType == "topical" ? "applied" : "taken";
            alerts.Add(new CareAdminAlertDto(
                $"med_{m.Id}",
                "high",
                "medicine",
                $"{m.Name} not marked {verb} yet",
                $"Scheduled for {m.ScheduledTime}. Give her a soft, warm reminder!"
            ));
        }

        // Refill reminders
        foreach (var m in meds.Where(x => x.RemainingDays.HasValue && x.RemainingDays.Value <= 5))
        {
            alerts.Add(new CareAdminAlertDto(
                $"refill_{m.Id}",
                "low",
                "refill",
                $"{m.Name} running low ({m.RemainingDays}d left)",
                "Good time to restock so she doesn't run out."
            ));
        }

        // Water pacing alerts
        var hour = nowTime.Hour;
        if (hour >= 14 && totalWaterMl < 1000)
        {
            alerts.Add(new CareAdminAlertDto(
                "water_afternoon", "medium", "hydration",
                $"Hydration behind ({totalWaterMl} ml / {waterTargetMl} ml)",
                "Steady water helps both energy and fissure comfort — send a quick sip nudge!"
            ));
        }
        else if (hour >= 18 && totalWaterMl < 1750)
        {
            alerts.Add(new CareAdminAlertDto(
                "water_evening", "medium", "hydration",
                $"Evening water check ({totalWaterMl} ml / {waterTargetMl} ml)",
                "She still has ~" + Math.Max(0, waterTargetMl - totalWaterMl) + " ml to go before bedtime."
            ));
        }

        // Meal skip protection
        if (hour >= 15 && mealsCount == 0)
        {
            alerts.Add(new CareAdminAlertDto(
                "meal_skipped", "high", "meal",
                "No meals logged yet today",
                "She sometimes skips meals when office work gets busy — check in gently!"
            ));
        }

        // Latest meal flagged partner alert note
        var mealFlag = await db.MealLogs
            .Where(m => m.OwnerUserId == ownerUserId && m.LogDate == today && m.PartnerAlertNote != null)
            .OrderByDescending(m => m.LoggedAtUtc)
            .FirstOrDefaultAsync();
        if (mealFlag != null && !string.IsNullOrWhiteSpace(mealFlag.PartnerAlertNote))
        {
            alerts.Add(new CareAdminAlertDto(
                $"meal_note_{mealFlag.Id}", "low", "nutrition",
                $"Meal insight ({mealFlag.IntervalTag})",
                mealFlag.PartnerAlertNote!
            ));
        }

        return alerts;
    }
}
