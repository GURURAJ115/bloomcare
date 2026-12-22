using System.Text.Json;
using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

/// <summary>
/// User-facing companion endpoints.
/// Strictly excludes Boyfriend-only cycle predictions, ovulation windows, and phase forecasts.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class CompanionController(
    AppDbContext db,
    GamificationService gamification,
    ReminderService reminders) : ControllerBase
{
    [HttpGet("today")]
    public async Task<ActionResult<TodayDashboardDto>> GetToday()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);

        var user = await db.Users.FindAsync(ownerId);
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerId);

        var slots = await db.RoutineSlots
            .Where(s => s.OwnerUserId == ownerId)
            .OrderBy(s => s.SortOrder)
            .ToListAsync();

        var checkIns = await db.RoutineCheckIns
            .Where(c => c.OwnerUserId == ownerId && c.LogDate == today)
            .ToListAsync();

        var routineDtos = slots.Select(s =>
        {
            var done = checkIns.FirstOrDefault(c => c.RoutineSlotTemplateId == s.Id);
            return new RoutineSlotDto(
                s.Id, s.SortOrder, s.TimeLabel, s.DisplayTime, s.Title, s.Description,
                s.Category, s.IntervalTag, s.XpReward, s.TipText, s.IconName,
                done != null, done?.Source
            );
        }).ToList();

        var todayMeals = await db.MealLogs.Where(m => m.OwnerUserId == ownerId && m.LogDate == today).ToListAsync();
        var nutrition = new NutritionProgressDto(
            Math.Round(todayMeals.Sum(m => m.EstimatedProteinG), 1),
            profile.ProteinTargetG,
            Math.Round(todayMeals.Sum(m => m.EstimatedFiberG), 1),
            profile.FiberTargetG,
            todayMeals.Any(m => m.HasHealthyFat),
            todayMeals.Count,
            todayMeals.Any(m => m.AnalysisSource == "gemini") ? "Gemini + Catalog" : "Built-in Nutrition Catalog"
        );

        var waterMl = await db.HydrationLogs
            .Where(h => h.OwnerUserId == ownerId && h.LogDate == today)
            .SumAsync(h => h.AmountMl);

        var fiber = await db.FiberChecks.FirstOrDefaultAsync(f => f.OwnerUserId == ownerId && f.LogDate == today)
            ?? new FiberCheckLog { OwnerUserId = ownerId, LogDate = today };
        int fiberChecks = (fiber.HadPapaya ? 1 : 0) + (fiber.HadGuava ? 1 : 0) + (fiber.HadSalad ? 1 : 0) + (fiber.HadFlaxseed ? 1 : 0) + (fiber.HadSeeds ? 1 : 0);

        var waterFiber = new WaterFiberDto(
            waterMl, profile.WaterTargetMl, fiber.HadPapaya, fiber.HadGuava,
            fiber.HadSalad, fiber.HadFlaxseed, fiber.HadSeeds, fiber.AvoidedDryTriggers, fiberChecks
        );

        var walks = await db.WalkLogs
            .Where(w => w.OwnerUserId == ownerId && w.LogDate == today)
            .OrderByDescending(w => w.LoggedAtUtc)
            .ToListAsync();
        var walkSummary = new WalkSummaryDto(
            walks.Sum(w => w.Steps), profile.StepTarget,
            walks.Select(w => new WalkEntryDto(w.Id, w.Steps, w.Label, w.Source, w.LoggedAtUtc)).ToList()
        );

        // Today's workout (auto-swaps to Period Mode gentle flow if active!)
        int dow = (int)DateTime.Now.DayOfWeek;
        int templateDay = dow == 0 ? 7 : dow;
        var workoutTemplate = profile.PeriodModeActive
            ? await db.WorkoutTemplates.FirstAsync(w => w.IsPeriodMode)
            : await db.WorkoutTemplates.FirstAsync(w => w.DayOfWeekNumber == templateDay);
        var workoutDone = await db.WorkoutLogs.AnyAsync(w => w.OwnerUserId == ownerId && w.LogDate == today);

        var exercises = JsonSerializer.Deserialize<List<WorkoutExerciseDto>>(
            workoutTemplate.ExercisesJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        ) ?? new();

        var workoutSummary = new WorkoutSummaryDto(
            workoutTemplate.Id, workoutTemplate.DayOfWeekNumber, workoutTemplate.Title,
            workoutTemplate.Subtitle, workoutTemplate.DurationMinutes, workoutTemplate.IsRestDay,
            workoutTemplate.IsPeriodMode, workoutDone, exercises
        );

        var pendingMeds = await reminders.GetTodayMedicationsAsync(ownerId, today, nowTime);

        var dailyCheckIn = await db.DailyCheckIns.FirstOrDefaultAsync(c => c.OwnerUserId == ownerId && c.LogDate == today);
        var checkInDto = dailyCheckIn == null ? null : new DailyCheckInDto(
            dailyCheckIn.Mood,
            dailyCheckIn.PhysicalTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            dailyCheckIn.FissureComfort, dailyCheckIn.EnergyLevel, dailyCheckIn.CervicalMucusNote, dailyCheckIn.FreeNote
        );

        // Pick active Comfort Note (pinned for today > latest partner note > rotating seed)
        var comfortNote = await db.ComfortNotes
            .Where(n => n.OwnerUserId == ownerId && n.PinnedDate == today)
            .OrderByDescending(n => n.CreatedAtUtc)
            .FirstOrDefaultAsync();
        if (comfortNote == null && profile.PeriodModeActive)
        {
            comfortNote = await db.ComfortNotes
                .Where(n => n.OwnerUserId == ownerId && n.MoodContext == "period")
                .OrderByDescending(n => n.CreatedAtUtc)
                .FirstOrDefaultAsync();
        }
        if (comfortNote == null)
        {
            comfortNote = await db.ComfortNotes
                .Where(n => n.OwnerUserId == ownerId && !n.IsSystemSeed)
                .OrderByDescending(n => n.CreatedAtUtc)
                .FirstOrDefaultAsync();
        }
        if (comfortNote == null)
        {
            var seeds = await db.ComfortNotes.Where(n => n.OwnerUserId == ownerId && n.IsSystemSeed).ToListAsync();
            if (seeds.Count > 0) comfortNote = seeds[today.DayNumber % seeds.Count];
        }

        var partnerUser = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == ownerId);
        var senderLabel = comfortNote == null
            ? null
            : (comfortNote.IsSystemSeed ? "Daily Note" : $"From {partnerUser?.DisplayName ?? "Your Partner"}");

        var noteDto = comfortNote == null ? null : new ComfortNoteDto(
            comfortNote.Id, comfortNote.Message, comfortNote.MoodContext,
            senderLabel,
            comfortNote.CreatedAtUtc
        );

        var gami = await gamification.BuildDtoAsync(ownerId, today);

        var (mascotMood, mascotMessage) = PickMascotState(profile.PeriodModeActive, waterMl, profile.WaterTargetMl, routineDtos.Count(r => r.Completed), pendingMeds.Any(m => m.NeedsGentleAttention));

        var latestDigestEntity = await db.DailyDigests
            .Where(d => d.OwnerUserId == ownerId)
            .OrderByDescending(d => d.DigestDate)
            .FirstOrDefaultAsync();
        DailyDigestDto? latestDigestDto = latestDigestEntity == null
            ? null
            : new DailyDigestDto(
                latestDigestEntity.DigestDate.ToString("yyyy-MM-dd"),
                latestDigestEntity.SummaryForHer,
                "", // Never leak partner summary text into User-role response
                latestDigestEntity.GeneratedBy,
                latestDigestEntity.ProteinG,
                latestDigestEntity.FiberG,
                latestDigestEntity.WaterMl,
                latestDigestEntity.Steps,
                latestDigestEntity.MedsCompleted,
                latestDigestEntity.MedsTotal,
                latestDigestEntity.GeneratedAtUtc
            );

        return Ok(new TodayDashboardDto(
            today.ToString("yyyy-MM-dd"),
            user?.DisplayName ?? "Bloom",
            profile.PeriodModeActive,
            new ProfileSummaryDto(
                profile.Age, profile.HeightCm, profile.MaintenanceMinKg, profile.MaintenanceMaxKg,
                profile.WaterTargetMl, profile.StepTarget, profile.ProteinTargetG, profile.FiberTargetG,
                profile.LivingContext, profile.GoalSummary,
                profile.FoodStaples, profile.DislikesOrAllergies, profile.HealthFactors
            ),
            gami,
            noteDto,
            routineDtos,
            nutrition,
            waterFiber,
            walkSummary,
            workoutSummary,
            pendingMeds,
            checkInDto,
            mascotMood,
            mascotMessage,
            latestDigestDto,
            partnerUser?.DisplayName,
            partnerUser?.AvatarUrl
        ));
    }

    [HttpPost("routine/{slotId:int}/toggle")]
    public async Task<IActionResult> ToggleRoutineSlot(int slotId)
    {
        var (userId, ownerId, role) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var slot = await db.RoutineSlots.FirstOrDefaultAsync(s => s.Id == slotId && s.OwnerUserId == ownerId);
        if (slot == null) return NotFound();

        var existing = await db.RoutineCheckIns.FirstOrDefaultAsync(r =>
            r.OwnerUserId == ownerId && r.RoutineSlotTemplateId == slotId && r.LogDate == today);

        int xpAwarded = 0;
        bool completed;
        if (existing != null)
        {
            db.RoutineCheckIns.Remove(existing);
            completed = false;
            await db.SaveChangesAsync();
        }
        else
        {
            db.RoutineCheckIns.Add(new RoutineCheckIn
            {
                OwnerUserId = ownerId,
                RoutineSlotTemplateId = slotId,
                LogDate = today,
                CreatedByUserId = userId,
                Source = role == AppRoles.CareAdmin ? "partner_proxy" : "self"
            });
            await db.SaveChangesAsync();
            xpAwarded = await gamification.AwardXpAsync(ownerId, today, $"routine_{slotId}", slot.Title, slot.XpReward);
            completed = true;
        }

        return Ok(new { completed, xpAwarded, message = completed ? $"Yay! +{xpAwarded} Bloom XP ✨" : "Unchecked." });
    }

    [HttpPost("medications/{medId:int}/action")]
    public async Task<IActionResult> ActOnMedication(int medId, [FromBody] MedicationActionRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var med = await db.Medications.FirstOrDefaultAsync(m => m.Id == medId && m.OwnerUserId == ownerId);
        if (med == null) return NotFound();

        var log = await db.MedicationLogs.FirstOrDefaultAsync(l => l.MedicationItemId == medId && l.LogDate == today);
        if (log == null)
        {
            log = new MedicationLog { MedicationItemId = medId, OwnerUserId = ownerId, LogDate = today };
            db.MedicationLogs.Add(log);
        }

        int xp = 0;
        if (req.Action.Equals("snooze", StringComparison.OrdinalIgnoreCase))
        {
            log.Status = "snoozed";
            log.SnoozedUntilUtc = DateTime.UtcNow.AddMinutes(30);
            await db.SaveChangesAsync();
            return Ok(new { status = "snoozed", xpAwarded = 0, message = "Okay! I'll gently remind you in 30 minutes." });
        }

        if (log.Status != "completed" && med.RemainingDays.HasValue && med.RemainingDays > 0)
            med.RemainingDays -= 1;

        log.Status = "completed";
        log.CompletedAtUtc = DateTime.UtcNow;
        log.CompletedByUserId = userId;
        log.SnoozedUntilUtc = null;
        await db.SaveChangesAsync();

        xp = await gamification.AwardXpAsync(ownerId, today, $"med_{medId}", $"Care: {med.Name}", 20);
        return Ok(new { status = "completed", xpAwarded = xp, message = $"All done with {med.Name}! +{xp} XP" });
    }

    [HttpPost("checkin")]
    public async Task<IActionResult> SaveCheckIn([FromBody] SaveCheckInRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);

        var entry = await db.DailyCheckIns.FirstOrDefaultAsync(c => c.OwnerUserId == ownerId && c.LogDate == today);
        if (entry == null)
        {
            entry = new DailyCheckIn { OwnerUserId = ownerId, LogDate = today };
            db.DailyCheckIns.Add(entry);
        }

        entry.Mood = req.Mood;
        entry.PhysicalTags = string.Join(", ", req.PhysicalTags.Where(t => !string.IsNullOrWhiteSpace(t)));
        entry.FissureComfort = Math.Clamp(req.FissureComfort, 1, 5);
        entry.EnergyLevel = Math.Clamp(req.EnergyLevel, 1, 5);
        entry.CervicalMucusNote = req.CervicalMucusNote;
        entry.FreeNote = req.FreeNote;
        entry.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
        var xp = await gamification.AwardXpAsync(ownerId, today, "daily_checkin", "Daily mood & comfort check-in", 15);
        return Ok(new { saved = true, xpAwarded = xp, message = "Thank you for checking in with your body!" });
    }

    private static (string Mood, string Message) PickMascotState(bool periodMode, int waterMl, int waterTarget, int routineDone, bool medPending)
    {
        if (periodMode)
            return ("cozy", "Cozy Period Mode is ON — warm tea, gentle stretch, zero pressure, and your streak shield is protecting you!");
        if (medPending)
            return ("remind", "Tiny gentle nudge: you have a care/medicine item waiting for you today!");
        if (routineDone >= 6)
            return ("celebrate", "Look at you go! Your Bloom Garden is glowing today!");
        if (waterMl < 750 && DateTime.Now.Hour >= 12)
            return ("water", "Let's take a couple cozy sips of water together!");
        return ("happy", "Small, steady steps — no rush, no guilt. I'm cheering for you!");
    }
}
