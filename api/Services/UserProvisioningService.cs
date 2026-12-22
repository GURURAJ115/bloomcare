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

        // Clone the starter 8-slot timetable from seed templates if available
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

        await db.SaveChangesAsync();
        return user;
    }
}
