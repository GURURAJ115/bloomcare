using System.Text.Json;
using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ActivityController(AppDbContext db, GamificationService gamification) : ControllerBase
{
    [HttpPost("water")]
    public async Task<IActionResult> AddWater([FromBody] AddWaterRequest req)
    {
        var (userId, ownerId, role) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var amount = Math.Clamp(req.AmountMl, 50, 1500);

        db.HydrationLogs.Add(new HydrationLog
        {
            OwnerUserId = ownerId,
            LogDate = today,
            AmountMl = amount,
            Source = role == AppRoles.CareAdmin ? "partner_proxy" : "self",
            CreatedByUserId = userId
        });
        await db.SaveChangesAsync();

        var total = await db.HydrationLogs.Where(h => h.OwnerUserId == ownerId && h.LogDate == today).SumAsync(h => h.AmountMl);
        var xp = 0;
        if (total >= 1000) xp += await gamification.AwardXpAsync(ownerId, today, "water_1000", "Reached 1L water", 10);
        if (total >= 2000) xp += await gamification.AwardXpAsync(ownerId, today, "water_2000", "Water Hero 2L!", 20);
        if (total >= 2500) xp += await gamification.AwardXpAsync(ownerId, today, "water_2500", "Full 2.5L goal!", 20);

        return Ok(new { totalWaterMl = total, xpAwarded = xp, message = $"+{amount} ml! Total: {total} ml" });
    }

    [HttpPut("fiber")]
    public async Task<IActionResult> UpdateFiber([FromBody] UpdateFiberRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);

        var entry = await db.FiberChecks.FirstOrDefaultAsync(f => f.OwnerUserId == ownerId && f.LogDate == today);
        if (entry == null)
        {
            entry = new FiberCheckLog { OwnerUserId = ownerId, LogDate = today };
            db.FiberChecks.Add(entry);
        }

        entry.HadPapaya = req.HadPapaya;
        entry.HadGuava = req.HadGuava;
        entry.HadSalad = req.HadSalad;
        entry.HadFlaxseed = req.HadFlaxseed;
        entry.HadSeeds = req.HadSeeds;
        entry.AvoidedDryTriggers = req.AvoidedDryTriggers;
        await db.SaveChangesAsync();

        var count = (req.HadPapaya ? 1 : 0) + (req.HadGuava ? 1 : 0) + (req.HadSalad ? 1 : 0) + (req.HadFlaxseed ? 1 : 0) + (req.HadSeeds ? 1 : 0);
        var xp = count >= 1 ? await gamification.AwardXpAsync(ownerId, today, "fiber_friend", "Gentle fissure-friendly fiber!", 15) : 0;

        return Ok(new { fiberChecksDone = count, xpAwarded = xp });
    }

    [HttpPost("walks")]
    public async Task<IActionResult> AddWalk([FromBody] AddWalkRequest req)
    {
        var (userId, ownerId, role) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var steps = Math.Clamp(req.Steps, 100, 30000);

        db.WalkLogs.Add(new WalkLog
        {
            OwnerUserId = ownerId,
            LogDate = today,
            Steps = steps,
            Label = string.IsNullOrWhiteSpace(req.Label) ? "Walk" : req.Label.Trim(),
            Source = role == AppRoles.CareAdmin ? "partner_proxy" : "manual",
            CreatedByUserId = userId
        });
        await db.SaveChangesAsync();

        var total = await db.WalkLogs.Where(w => w.OwnerUserId == ownerId && w.LogDate == today).SumAsync(w => w.Steps);
        var xp = await gamification.AwardXpAsync(ownerId, today, "walk_goal", "Logged daily walk", 15);
        if (total >= 4000) xp += await gamification.AwardXpAsync(ownerId, today, "walk_4k", "4,000+ campus steps!", 20);

        return Ok(new { totalSteps = total, xpAwarded = xp });
    }

    [HttpGet("workouts/plan")]
    public async Task<IActionResult> GetWeeklyWorkoutPlan()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var templates = await db.WorkoutTemplates.OrderBy(w => w.DayOfWeekNumber).ToListAsync();
        var doneToday = await db.WorkoutLogs.AnyAsync(w => w.OwnerUserId == ownerId && w.LogDate == today);

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var dtos = templates.Select(t => new WorkoutSummaryDto(
            t.Id, t.DayOfWeekNumber, t.Title, t.Subtitle, t.DurationMinutes,
            t.IsRestDay, t.IsPeriodMode, doneToday,
            JsonSerializer.Deserialize<List<WorkoutExerciseDto>>(t.ExercisesJson, opts) ?? new()
        )).ToList();

        return Ok(dtos);
    }

    [HttpPost("workouts/complete")]
    public async Task<IActionResult> CompleteWorkout([FromBody] CompleteWorkoutRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var template = await db.WorkoutTemplates.FindAsync(req.WorkoutTemplateId);
        if (template == null) return NotFound();

        db.WorkoutLogs.Add(new WorkoutLog
        {
            OwnerUserId = ownerId,
            LogDate = today,
            WorkoutTemplateId = template.Id,
            Title = template.Title,
            DurationMinutes = req.DurationMinutes > 0 ? req.DurationMinutes : template.DurationMinutes,
            PeriodModeUsed = req.PeriodModeUsed || template.IsPeriodMode,
            EnergyAfter = req.EnergyAfter,
            Notes = req.Notes
        });
        await db.SaveChangesAsync();

        var xp = await gamification.AwardXpAsync(ownerId, today, "workout_done", template.Title, 30);
        return Ok(new { completed = true, xpAwarded = xp, message = $"So proud of you! +{xp} Bloom XP" });
    }

    [HttpPost("period-mode")]
    public async Task<IActionResult> TogglePeriodMode([FromBody] TogglePeriodModeRequest req)
    {
        var (_, ownerId, role) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerId);

        var wasActive = profile.PeriodModeActive;
        profile.PeriodModeActive = req.Active;
        if (req.Active && !wasActive)
        {
            profile.PeriodModeStartedOn = today;

            // Send sweet "Period Day 1 — Extra Care" signal to Boyfriend/CareAdmin!
            if (role == AppRoles.User)
            {
                db.PeriodSignalAlerts.Add(new PeriodSignalAlert
                {
                    OwnerUserId = ownerId,
                    SignalDate = today,
                    Message = "Period Day 1 — cozy energy today, extra warmth & zero pressure."
                });
            }
        }
        else if (!req.Active)
        {
            profile.PeriodModeStartedOn = null;
        }

        var gami = await gamification.GetOrCreateAsync(ownerId);
        gami.PeriodShieldActiveToday = req.Active;
        await db.SaveChangesAsync();

        if (req.Active) await gamification.EvaluateStreakAsync(ownerId, today);

        return Ok(new
        {
            periodModeActive = profile.PeriodModeActive,
            message = req.Active
                ? "Cozy Period Mode is ON — gentle stretching & your streak shield is protecting you."
                : "Period Mode turned off. Welcome back to regular steady mode!"
        });
    }
}
