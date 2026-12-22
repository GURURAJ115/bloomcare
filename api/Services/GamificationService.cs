using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

public class GamificationService(AppDbContext db)
{
    public async Task<GamificationState> GetOrCreateAsync(int ownerUserId)
    {
        var state = await db.GamificationStates.FirstOrDefaultAsync(g => g.OwnerUserId == ownerUserId);
        if (state == null)
        {
            state = new GamificationState { OwnerUserId = ownerUserId, ShieldsRemaining = 3 };
            db.GamificationStates.Add(state);
            await db.SaveChangesAsync();
        }
        return state;
    }

    public async Task<int> AwardXpAsync(int ownerUserId, DateOnly date, string actionKey, string label, int xpAmount, bool uniquePerDay = true)
    {
        if (uniquePerDay)
        {
            var exists = await db.XpEvents.AnyAsync(e =>
                e.OwnerUserId == ownerUserId && e.LogDate == date && e.ActionKey == actionKey);
            if (exists) return 0;
        }

        db.XpEvents.Add(new XpEvent
        {
            OwnerUserId = ownerUserId,
            LogDate = date,
            ActionKey = actionKey,
            Label = label,
            XpAmount = xpAmount
        });

        var state = await GetOrCreateAsync(ownerUserId);
        state.TotalXp += xpAmount;
        await db.SaveChangesAsync();

        await EvaluateStreakAsync(ownerUserId, date);
        return xpAmount;
    }

    /// <summary>
    /// Gentle PCOS-kind streak: extends when Period Mode Shield is active OR
    /// she hits at least 2 basic actions today (meal/routine/water/checkin/med).
    /// </summary>
    public async Task EvaluateStreakAsync(int ownerUserId, DateOnly today)
    {
        var state = await GetOrCreateAsync(ownerUserId);
        if (state.LastStreakDate == today) return;

        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == ownerUserId);
        var periodActive = profile?.PeriodModeActive == true;

        var routineDone = await db.RoutineCheckIns.CountAsync(r => r.OwnerUserId == ownerUserId && r.LogDate == today);
        var mealsDone = await db.MealLogs.CountAsync(m => m.OwnerUserId == ownerUserId && m.LogDate == today);
        var waterMl = await db.HydrationLogs.Where(h => h.OwnerUserId == ownerUserId && h.LogDate == today).SumAsync(h => h.AmountMl);
        var medDone = await db.MedicationLogs.AnyAsync(m => m.OwnerUserId == ownerUserId && m.LogDate == today && m.Status == "completed");
        var checkInDone = await db.DailyCheckIns.AnyAsync(c => c.OwnerUserId == ownerUserId && c.LogDate == today);

        var score = (routineDone >= 1 ? 1 : 0) + (mealsDone >= 1 ? 1 : 0) + (waterMl >= 750 ? 1 : 0) + (medDone ? 1 : 0) + (checkInDone ? 1 : 0);

        if (periodActive)
        {
            state.PeriodShieldActiveToday = true;
            if (state.LastStreakDate == today.AddDays(-1) || state.LastStreakDate == null)
                state.CurrentStreak = Math.Max(1, state.CurrentStreak + 1);
            state.LastStreakDate = today;
        }
        else if (score >= 2)
        {
            if (state.LastStreakDate == today.AddDays(-1) || state.LastStreakDate == null)
                state.CurrentStreak += 1;
            else if (state.LastStreakDate < today.AddDays(-1))
            {
                if (state.ShieldsRemaining > 0 && state.LastStreakDate == today.AddDays(-2))
                {
                    state.ShieldsRemaining -= 1;
                    state.CurrentStreak += 1;
                }
                else
                {
                    state.CurrentStreak = 1;
                }
            }
            state.LastStreakDate = today;
        }

        if (state.CurrentStreak > state.LongestStreak)
            state.LongestStreak = state.CurrentStreak;

        await db.SaveChangesAsync();
    }

    public async Task<GamificationDto> BuildDtoAsync(int ownerUserId, DateOnly today)
    {
        var state = await GetOrCreateAsync(ownerUserId);
        const int xpPerLevel = 150;
        var level = (state.TotalXp / xpPerLevel) + 1;
        var xpInto = state.TotalXp % xpPerLevel;

        var waterTotal = await db.HydrationLogs.Where(h => h.OwnerUserId == ownerUserId && h.LogDate == today).SumAsync(h => h.AmountMl);
        var proteinFirstCount = await db.MealLogs.CountAsync(m => m.OwnerUserId == ownerUserId && m.SaladProteinFirst);
        var mealPhotoCount = await db.MealLogs.CountAsync(m => m.OwnerUserId == ownerUserId && m.PhotoUrl != null);
        var workoutCount = await db.WorkoutLogs.CountAsync(w => w.OwnerUserId == ownerUserId);
        var fiberDays = await db.FiberChecks.CountAsync(f => f.OwnerUserId == ownerUserId && (f.HadPapaya || f.HadGuava || f.HadFlaxseed || f.HadSalad));

        var badges = new List<BadgeDto>
        {
            new("first_bloom", "First Bloom", "Started your gentle PCOS streak", "🌱", state.TotalXp > 0),
            new("hydration_hero", "Water Hero", "Reached 2L+ water in a day", "💧", waterTotal >= 2000),
            new("protein_first", "Protein First", "Checked Salad & Protein First", "🥗", proteinFirstCount >= 1),
            new("snap_star", "Meal Snapper", "Uploaded your first meal photo", "📸", mealPhotoCount >= 1),
            new("gentle_mover", "Gentle Mover", "Logged a PG workout or Period flow", "🧘‍♀️", workoutCount >= 1),
            new("fiber_friend", "Tummy Comfort", "Logged fissure-friendly fiber", "🍈", fiberDays >= 1),
            new("week_streak", "7-Day Glow", "Reached a 7-day longest streak", "✨", state.LongestStreak >= 7)
        };

        return new GamificationDto(
            state.TotalXp,
            level,
            xpInto,
            xpPerLevel,
            state.CurrentStreak,
            state.LongestStreak,
            state.ShieldsRemaining,
            state.PeriodShieldActiveToday,
            state.LastStreakDate == today,
            badges
        );
    }
}
