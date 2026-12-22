using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

/// <summary>
/// Strictly CareAdmin / Boyfriend-only cycle intelligence engine.
/// Never injected into User-role companion DTOs.
/// </summary>
public class CycleIntelligenceService(AppDbContext db)
{
    private const string Disclaimer =
        "Lean PCOS estimate only: delayed, irregular, or skipped ovulation is very common with stalled follicles. Never rely on calendar dates for contraception or 'safe days'.";

    public async Task<BoyfriendCycleIntelligenceDto> GetIntelligenceAsync(int ownerUserId, DateOnly today)
    {
        var records = await db.PartnerCycleRecords
            .Where(r => r.OwnerUserId == ownerUserId)
            .OrderByDescending(r => r.PeriodStartDate)
            .ToListAsync();

        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == ownerUserId);
        var signals = await db.PeriodSignalAlerts
            .Where(s => s.OwnerUserId == ownerUserId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Take(10)
            .ToListAsync();

        var asc = records.OrderBy(r => r.PeriodStartDate).ToList();
        var cycleLengths = new List<int>();
        for (int i = 0; i < asc.Count - 1; i++)
        {
            var diff = asc[i + 1].PeriodStartDate.DayNumber - asc[i].PeriodStartDate.DayNumber;
            if (diff is >= 18 and <= 90) cycleLengths.Add(diff);
        }

        // Default to 32 days for Lean PCOS when fewer than 2 cycles are logged yet.
        int avgCycleLen = cycleLengths.Count > 0 ? (int)Math.Round(cycleLengths.Average()) : 32;
        bool irregular = cycleLengths.Count >= 2 && (cycleLengths.Max() - cycleLengths.Min() > 7) || records.Any(r => r.WasDelayed);

        var historyDtos = new List<CycleRecordDto>();
        for (int i = 0; i < records.Count; i++)
        {
            int? lengthToNext = null;
            if (i > 0)
            {
                lengthToNext = records[i - 1].PeriodStartDate.DayNumber - records[i].PeriodStartDate.DayNumber;
            }
            historyDtos.Add(new CycleRecordDto(
                records[i].Id,
                records[i].PeriodStartDate.ToString("yyyy-MM-dd"),
                records[i].PeriodEndDate?.ToString("yyyy-MM-dd"),
                records[i].EstimatedFlowDays,
                records[i].IsApproximateDate,
                records[i].WasDelayed,
                lengthToNext,
                records[i].Notes
            ));
        }

        var latest = records.FirstOrDefault();
        if (latest == null)
        {
            return new BoyfriendCycleIntelligenceDto(
                today.ToString("yyyy-MM-dd"), null, "No cycle logged yet",
                "Log Day 1 of her last period to unlock phase estimates & care tips.",
                "Watch her daily check-in for mood and energy.", "Be warm, encourage hydration, and keep meals steady.",
                null, null, avgCycleLen, false, Disclaimer, profile?.PeriodModeActive ?? false,
                signals.Select(s => new PeriodSignalAlertDto(s.Id, s.SignalDate.ToString("yyyy-MM-dd"), s.Message, s.Acknowledged, s.CreatedAtUtc)).ToList(),
                historyDtos, new List<DayPhaseForecastDto>()
            );
        }

        var currentDay = today.DayNumber - latest.PeriodStartDate.DayNumber + 1;
        var flowDays = latest.EstimatedFlowDays > 0 ? latest.EstimatedFlowDays : 7;

        // Wide PCOS ovulation estimate window centered around (avgCycleLen - 14), ±4 days buffer
        int ovCenter = Math.Max(flowDays + 6, avgCycleLen - 14);
        int ovStart = Math.Max(flowDays + 4, ovCenter - 4);
        int ovEnd = ovCenter + 4;
        var ovStartDate = latest.PeriodStartDate.AddDays(ovStart - 1);
        var ovEndDate = latest.PeriodStartDate.AddDays(ovEnd - 1);
        var nextPeriodMin = latest.PeriodStartDate.AddDays(Math.Max(26, avgCycleLen - 3));
        var nextPeriodMax = latest.PeriodStartDate.AddDays(avgCycleLen + 6);

        var (phaseName, phaseSummary, moodGuide, careTip, _, _, _) =
            DescribeCycleDay(currentDay, flowDays, ovStart, ovEnd, avgCycleLen);

        // Build 14-day forecast starting today
        var upcoming = new List<DayPhaseForecastDto>();
        for (int offset = 0; offset < 14; offset++)
        {
            var d = today.AddDays(offset);
            var cd = d.DayNumber - latest.PeriodStartDate.DayNumber + 1;
            var info = DescribeCycleDay(cd, flowDays, ovStart, ovEnd, avgCycleLen);
            upcoming.Add(new DayPhaseForecastDto(
                d.ToString("yyyy-MM-dd"), cd, info.PhaseName, info.MoodGuide, info.CareTip,
                info.IsOvulation, info.IsPeriod, info.IsPrePeriod
            ));
        }

        // Cross-check if today's actual logged mood adds context
        var todayCheckIn = await db.DailyCheckIns.FirstOrDefaultAsync(c => c.OwnerUserId == ownerUserId && c.LogDate == today);
        if (todayCheckIn != null)
        {
            moodGuide = $"Today she logged \"{todayCheckIn.Mood}\" (energy {todayCheckIn.EnergyLevel}/5). Typical pattern: {moodGuide}";
        }

        return new BoyfriendCycleIntelligenceDto(
            today.ToString("yyyy-MM-dd"),
            currentDay,
            phaseName,
            phaseSummary,
            moodGuide,
            careTip,
            $"Days {ovStart}–{ovEnd} ({ovStartDate:MMM d} – {ovEndDate:MMM d}) — wide PCOS estimate",
            $"{nextPeriodMin:MMM d} – {nextPeriodMax:MMM d} (estimate; may arrive later with Lean PCOS)",
            avgCycleLen,
            irregular || currentDay > avgCycleLen + 4,
            Disclaimer,
            profile?.PeriodModeActive ?? false,
            signals.Select(s => new PeriodSignalAlertDto(s.Id, s.SignalDate.ToString("yyyy-MM-dd"), s.Message, s.Acknowledged, s.CreatedAtUtc)).ToList(),
            historyDtos,
            upcoming
        );
    }

    private static (string PhaseName, string Summary, string MoodGuide, string CareTip, bool IsPeriod, bool IsOvulation, bool IsPrePeriod)
        DescribeCycleDay(int day, int flowDays, int ovStart, int ovEnd, int avgLen)
    {
        if (day <= 0)
            return ("Pre-Log", "Before logged period start.", "Unclear", "Log accurate start date.", false, false, false);

        if (day <= flowDays)
        {
            return (
                "Menstrual (Cozy Flow)",
                $"Bleeding window (typically ~{flowDays} days for her).",
                "Her personal pattern: feels happy, light, relieved, and usually pain-free during her period!",
                "Keep cozy warmth, iron-rich foods (dates/sambar/eggs), hydration, and zero workout pressure.",
                true, false, false
            );
        }

        if (day < ovStart)
        {
            return (
                "Follicular (Rising Energy)",
                "Post-period phase while follicles develop (may run longer in Lean PCOS).",
                "Usually calmer, clearer focus, and steadier mood.",
                "Great window for gentle strength (Mon/Wed/Fri) & steady protein breakfasts.",
                false, false, false
            );
        }

        if (day <= ovEnd)
        {
            return (
                "Estimated Ovulation Window",
                "Wide PCOS estimate for potential egg release — follicles can stall or release later.",
                "Often light/bright energy, though mild one-sided ovary twinge or bloating can happen.",
                "Encourage steady water, seed-cycling snack, and listen if she mentions left/right twinges.",
                false, true, false
            );
        }

        if (day <= avgLen - 6)
        {
            return (
                "Early–Mid Luteal",
                "Post-ovulation window (if ovulation occurred; otherwise extended follicular/delayed phase).",
                "Steady to slightly tired after busy office days; watch for skipped 5 PM snacks.",
                "Gentle reminder for anti-stress 5 PM snack + evening yoga/rest.",
                false, false, false
            );
        }

        if (day <= avgLen + 4)
        {
            return (
                "Late Luteal / Pre-Period",
                "Pre-period arrival window — her toughest mood days tend to cluster right before bleeding starts.",
                "Higher chance of mood heaviness, irritability, fatigue, or mild tummy pinch/gas.",
                "Send extra-warm Comfort Notes, avoid heavy arguments/pressure, remind her gently about water & fiber.",
                false, false, true
            );
        }

        return (
            "Extended / Delayed Cycle Window",
            $"Day {day} — past a typical ~{avgLen}-day mark. Very common with Lean PCOS delayed ovulation.",
            "Pre-period heaviness, irritability, or impatience may linger until bleeding begins.",
            "Reassure her gently, keep zero stress about diet/weight, prioritize soothing warmth, water & sleep.",
            false, false, true
        );
    }
}
