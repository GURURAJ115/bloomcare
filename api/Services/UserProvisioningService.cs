using LeanPcos.Api.Data;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

/// <summary>
/// Provisions a warm starter profile whenever a new user signs up via Google or Email.
/// Ready for Phase 4 public multi-user PCOS launch.
/// </summary>
public class UserProvisioningService(AppDbContext db)
{
    public async Task<AppUser> ProvisionNewUserAsync(
        string displayName,
        string email,
        string authProvider,
        string? passwordHash = null,
        string? googleSubjectId = null,
        string? avatarUrl = null,
        bool onboardingCompleted = false,
        bool emailVerified = true)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = new AppUser
        {
            Email = normalizedEmail,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? normalizedEmail.Split('@')[0] : displayName.Trim(),
            Role = AppRoles.User,
            AuthProvider = authProvider,
            GoogleSubjectId = googleSubjectId,
            AvatarUrl = avatarUrl,
            PartnerInviteCode = SchemaUpgradeService.GenerateInviteCode(),
            EmailVerified = emailVerified,
            PasswordHash = passwordHash ?? BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"))
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.UserProfiles.Add(new UserProfile
        {
            UserId = user.Id,
            Age = 24,
            HeightCm = 162,
            MaintenanceMinKg = 50,
            MaintenanceMaxKg = 52,
            WaterTargetMl = 2500,
            StepTarget = 4500,
            ProteinTargetG = 55,
            FiberTargetG = 25,
            LivingContext = "Everyday Work / PG Routine",
            GoalSummary = "Steady nourishment, calm cortisol, gentle strength & hydration.",
            OnboardingCompleted = onboardingCompleted
        });

        db.GamificationStates.Add(new GamificationState
        {
            OwnerUserId = user.Id,
            TotalXp = 0,
            CurrentStreak = 0,
            LongestStreak = 0,
            ShieldsRemaining = 3
        });

        db.UserAiConfigs.Add(new UserAiConfig
        {
            OwnerUserId = user.Id,
            Provider = "gemini",
            ModelName = "gemini-3.5-flash-lite",
            IsEnabled = false,
            DailyCallLimit = 25
        });

        // Clone the starter 8-slot timetable from seed templates if available, otherwise create clean defaults!
        var seedUser = await db.Users.FirstOrDefaultAsync(u => u.Email == "her@bloomcare.local");
        if (seedUser != null)
        {
            var templateSlots = await db.RoutineSlots
                .Where(s => s.OwnerUserId == seedUser.Id)
                .OrderBy(s => s.SortOrder)
                .ToListAsync();

            foreach (var s in templateSlots)
            {
                db.RoutineSlots.Add(new RoutineSlotTemplate
                {
                    OwnerUserId = user.Id,
                    SortOrder = s.SortOrder,
                    TimeLabel = s.TimeLabel,
                    DisplayTime = s.DisplayTime,
                    Title = s.Title,
                    Description = s.Description,
                    Category = s.Category,
                    IntervalTag = s.IntervalTag,
                    XpReward = s.XpReward,
                    TipText = s.TipText,
                    IconName = s.IconName
                });
            }

            var seedNotes = await db.ComfortNotes
                .Where(n => n.OwnerUserId == seedUser.Id && n.IsSystemSeed)
                .ToListAsync();
            foreach (var n in seedNotes)
            {
                db.ComfortNotes.Add(new ComfortNote
                {
                    OwnerUserId = user.Id,
                    SenderUserId = user.Id,
                    Message = n.Message,
                    MoodContext = n.MoodContext,
                    IsSystemSeed = true
                });
            }
        }
        else
        {
            // Clean production defaults (when dummy demo users are NOT seeded)
            db.RoutineSlots.AddRange(
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 1, TimeLabel = "08:00", DisplayTime = "8:00 AM", Title = "Wake, Water & Soaked Badam", Description = "1–2 glasses of water + 4–5 soaked badam.", Category = "hydration", IntervalTag = "morning", XpReward = 15, IconName = "droplets", TipText = "Warm or room-temp water keeps digestion gentle." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 2, TimeLabel = "08:15", DisplayTime = "8:15 AM", Title = "Protein Prep", Description = "Prep boiled eggs or protein staple for breakfast.", Category = "prep", IntervalTag = "morning", XpReward = 10, IconName = "egg", TipText = "Steady protein keeps morning energy calm." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 3, TimeLabel = "09:00", DisplayTime = "9:00 AM", Title = "Steady Breakfast", Description = "Idli / dosa / upma + eggs or 1 tsp flaxseed.", Category = "meal", IntervalTag = "morning", XpReward = 20, IconName = "utensils", TipText = "Pair carbs with protein or healthy fats." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 4, TimeLabel = "11:30", DisplayTime = "11:30 AM", Title = "Mid-Morning Snack", Description = "1 seed laddoo OR 1 bowl of soft fruit.", Category = "snack", IntervalTag = "morning", XpReward = 15, IconName = "apple", TipText = "Prevents stress dips and skipped-meal headaches." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 5, TimeLabel = "13:30", DisplayTime = "1:30 PM", Title = "Lunch — Protein First", Description = "Salad → protein (eggs/chicken/sambar) → chapati/rice.", Category = "meal", IntervalTag = "afternoon", XpReward = 25, IconName = "salad", TipText = "Eating salad & protein first steadies afternoon energy." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 6, TimeLabel = "17:00", DisplayTime = "5:00 PM", Title = "Anti-Stress Desk Snack", Description = "Roasted pumpkin & sunflower seeds + fruit + water.", Category = "snack", IntervalTag = "evening", XpReward = 20, IconName = "sparkles", TipText = "Take a 2-minute breather away from your screen." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 7, TimeLabel = "20:30", DisplayTime = "8:30 PM", Title = "Light, Warm Dinner", Description = "1–2 whole wheat chapatis + palya + thick sambar.", Category = "meal", IntervalTag = "night", XpReward = 20, IconName = "moon", TipText = "Warm soft fiber keeps digestion comfortable overnight." },
                new RoutineSlotTemplate { OwnerUserId = user.Id, SortOrder = 8, TimeLabel = "21:45", DisplayTime = "9:45 PM", Title = "Last Sip & Tomorrow's Badam", Description = "Finish your last glass of water + soak 5 badam.", Category = "evening", IntervalTag = "night", XpReward = 15, IconName = "heart", TipText = "Tiny night ritual done!" }
            );
            db.ComfortNotes.AddRange(
                new ComfortNote { OwnerUserId = user.Id, SenderUserId = user.Id, MoodContext = "any", IsSystemSeed = true, Message = "You're already doing enough today. Your body loves steadiness, not perfection — sip some water and breathe." },
                new ComfortNote { OwnerUserId = user.Id, SenderUserId = user.Id, MoodContext = "stressed", IsSystemSeed = true, Message = "Work can wait two minutes while you grab a snack or fruit. Don't skip meals, okay?" },
                new ComfortNote { OwnerUserId = user.Id, SenderUserId = user.Id, MoodContext = "period", IsSystemSeed = true, Message = "Cozy mode is on. Warm food, zero pressure, streak shield protected." }
            );
        }

        await db.SaveChangesAsync();
        return user;
    }
}
