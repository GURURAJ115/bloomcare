using System.ComponentModel.DataAnnotations;

namespace LeanPcos.Api.Models;

public static class AppRoles
{
    public const string User = "User";
    public const string CareAdmin = "CareAdmin";
}

public class AppUser
{
    public int Id { get; set; }
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    [MaxLength(80)]
    public string DisplayName { get; set; } = string.Empty;
    [MaxLength(30)]
    public string Role { get; set; } = AppRoles.User;
    /// <summary>For CareAdmin users, points to the primary user they care for.</summary>
    public int? LinkedOwnerUserId { get; set; }
    [MaxLength(30)]
    public string AuthProvider { get; set; } = "local"; // local | google
    [MaxLength(120)]
    public string? GoogleSubjectId { get; set; }
    [MaxLength(500)]
    public string? AvatarUrl { get; set; }
    [MaxLength(12)]
    public string? PartnerInviteCode { get; set; }
    public bool EmailVerified { get; set; } = true; // Google & seeded accounts are pre-verified
    [MaxLength(12)]
    public string? EmailVerificationCode { get; set; }
    public DateTime? EmailVerificationExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public UserProfile? Profile { get; set; }
}

public class UserProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }

    public int Age { get; set; } = 24;
    public double HeightCm { get; set; } = 162;
    public double MaintenanceMinKg { get; set; } = 50;
    public double MaintenanceMaxKg { get; set; } = 52;
    public int WaterTargetMl { get; set; } = 2500;
    public int StepTarget { get; set; } = 4500;
    public int ProteinTargetG { get; set; } = 55;
    public int FiberTargetG { get; set; } = 25;
    [MaxLength(100)]
    public string LivingContext { get; set; } = "PG Accommodation + Tech Park Office";
    [MaxLength(200)]
    public string GoalSummary { get; set; } = "Maintain 50-52 kg, steady blood sugar, calm cortisol, gentle lean strength & fissure comfort";
    public bool PeriodModeActive { get; set; }
    public DateOnly? PeriodModeStartedOn { get; set; }
    public bool ShareActivityWithPartner { get; set; } = true;
    public bool OnboardingCompleted { get; set; } = true; // default true for seeded demo user
    [MaxLength(300)]
    public string FoodStaples { get; set; } = "Eggs, chicken, sambar, palya, idli/dosa, chapati, seed laddoo, flaxseed, papaya, guava";
    [MaxLength(200)]
    public string DislikesOrAllergies { get; set; } = "";
    [MaxLength(260)]
    public string HealthFactors { get; set; } = "Lean PCOS, anal fissure (needs steady hydration & soft soluble fiber)";
}

public class RoutineSlotTemplate
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int SortOrder { get; set; }
    [MaxLength(20)]
    public string TimeLabel { get; set; } = string.Empty; // e.g. "08:00"
    [MaxLength(20)]
    public string DisplayTime { get; set; } = string.Empty; // e.g. "8:00 AM"
    [MaxLength(80)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(260)]
    public string Description { get; set; } = string.Empty;
    [MaxLength(30)]
    public string Category { get; set; } = "meal"; // hydration, prep, meal, snack, evening
    [MaxLength(30)]
    public string IntervalTag { get; set; } = "morning"; // morning, afternoon, evening, night
    public int XpReward { get; set; } = 15;
    [MaxLength(240)]
    public string? TipText { get; set; }
    [MaxLength(20)]
    public string IconName { get; set; } = "sun";
}

public class RoutineCheckIn
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int RoutineSlotTemplateId { get; set; }
    public RoutineSlotTemplate? RoutineSlotTemplate { get; set; }
    public DateOnly LogDate { get; set; }
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }
    [MaxLength(30)]
    public string Source { get; set; } = "self"; // self | partner_proxy
}

public class FoodCatalogItem
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(200)]
    public string Keywords { get; set; } = string.Empty; // comma-separated match terms
    [MaxLength(40)]
    public string Category { get; set; } = "meal"; // protein, breakfast, meal, fruit, seed, snack, craving
    [MaxLength(40)]
    public string ServingLabel { get; set; } = "1 serving";
    public double ProteinG { get; set; }
    public double FiberG { get; set; }
    public bool HealthyFat { get; set; }
    public bool FissureFriendly { get; set; }
    [MaxLength(120)]
    public string MicroTags { get; set; } = string.Empty;
}

public class MealLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    [MaxLength(30)]
    public string IntervalTag { get; set; } = "afternoon"; // morning, afternoon, evening, night
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;
    [MaxLength(400)]
    public string SelectedFoodNames { get; set; } = string.Empty; // comma-separated catalog items
    [MaxLength(300)]
    public string? PhotoUrl { get; set; }
    public bool SaladProteinFirst { get; set; }
    public bool FissureFriendlyFiber { get; set; }
    public double EstimatedProteinG { get; set; }
    public double EstimatedFiberG { get; set; }
    public bool HasHealthyFat { get; set; }
    [MaxLength(160)]
    public string HighlightNote { get; set; } = string.Empty;
    [MaxLength(240)]
    public string GentleSuggestion { get; set; } = string.Empty;
    [MaxLength(240)]
    public string? PartnerAlertNote { get; set; }
    [MaxLength(30)]
    public string AnalysisSource { get; set; } = "catalog_rule"; // catalog_rule | gemini
    [MaxLength(30)]
    public string Source { get; set; } = "self"; // self | partner_proxy
    public int CreatedByUserId { get; set; }
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;
}

public class HydrationLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    public int AmountMl { get; set; }
    [MaxLength(30)]
    public string Source { get; set; } = "self";
    public int CreatedByUserId { get; set; }
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;
}

public class FiberCheckLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    public bool HadPapaya { get; set; }
    public bool HadGuava { get; set; }
    public bool HadSalad { get; set; }
    public bool HadFlaxseed { get; set; }
    public bool HadSeeds { get; set; }
    public bool AvoidedDryTriggers { get; set; } = true;
}

public class WalkLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    public int Steps { get; set; }
    [MaxLength(60)]
    public string Label { get; set; } = "Tech Park Walk";
    [MaxLength(30)]
    public string Source { get; set; } = "manual"; // manual | partner_proxy | health_connect | apple_health
    public int CreatedByUserId { get; set; }
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WorkoutTemplate
{
    public int Id { get; set; }
    public int DayOfWeekNumber { get; set; } // 1=Mon ... 7=Sun, 0=Period Mode
    [MaxLength(80)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(60)]
    public string Subtitle { get; set; } = string.Empty;
    public int DurationMinutes { get; set; } = 22;
    public bool IsRestDay { get; set; }
    public bool IsPeriodMode { get; set; }
    /// <summary>JSON array of { name, reps, note }</summary>
    public string ExercisesJson { get; set; } = "[]";
}

public class WorkoutLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    public int WorkoutTemplateId { get; set; }
    [MaxLength(100)]
    public string Title { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public bool PeriodModeUsed { get; set; }
    [MaxLength(30)]
    public string EnergyAfter { get; set; } = "good"; // easy | good | tired
    [MaxLength(240)]
    public string? Notes { get; set; }
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
}

public class DailyCheckIn
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    [MaxLength(40)]
    public string Mood { get; set; } = "Calm"; // Calm, Tired, Irritable/PMS, Happy/Relieved, Stressed from work
    [MaxLength(200)]
    public string PhysicalTags { get; set; } = string.Empty; // comma-separated: Stomach pinch/gas, Left ovary twinge, etc.
    public int FissureComfort { get; set; } = 4; // 1 (uncomfortable) to 5 (great)
    public int EnergyLevel { get; set; } = 3; // 1-5
    [MaxLength(200)]
    public string? CervicalMucusNote { get; set; }
    [MaxLength(400)]
    public string? FreeNote { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CravingCard
{
    public int Id { get; set; }
    [MaxLength(80)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(40)]
    public string Category { get; set; } = "Savory"; // Street Food, Sweet, Crunch, PG Easy
    [MaxLength(260)]
    public string ZeroGuiltTip { get; set; } = string.Empty;
    [MaxLength(180)]
    public string SmartPairing { get; set; } = string.Empty;
    [MaxLength(40)]
    public string BestTime { get; set; } = "5:00 PM";
    [MaxLength(20)]
    public string Accent { get; set; } = "sage";
}

public class MedicationItem
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int CreatedByUserId { get; set; }
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(30)]
    public string ItemType { get; set; } = "oral"; // oral | topical
    [MaxLength(30)]
    public string TimeWindow { get; set; } = "night"; // morning | afternoon | evening | night
    [MaxLength(10)]
    public string ScheduledTime { get; set; } = "21:45"; // HH:mm 24h
    [MaxLength(240)]
    public string Instructions { get; set; } = string.Empty;
    public int GraceMinutesBeforePartnerAlert { get; set; } = 25;
    public int? RemainingDays { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class MedicationLog
{
    public int Id { get; set; }
    public int MedicationItemId { get; set; }
    public MedicationItem? MedicationItem { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? SnoozedUntilUtc { get; set; }
    public DateTime? PartnerNotifiedAtUtc { get; set; }
    public int? CompletedByUserId { get; set; }
    [MaxLength(30)]
    public string Status { get; set; } = "completed"; // completed | snoozed
}

public class ComfortNote
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int SenderUserId { get; set; }
    [MaxLength(400)]
    public string Message { get; set; } = string.Empty;
    [MaxLength(30)]
    public string MoodContext { get; set; } = "any"; // any | pre_period | period | stressed
    public DateOnly? PinnedDate { get; set; }
    public bool IsSystemSeed { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Strictly Boyfriend/CareAdmin-only cycle tracking records.
/// Never returned in User-role companion endpoints.
/// </summary>
public class PartnerCycleRecord
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int LoggedByUserId { get; set; }
    public DateOnly PeriodStartDate { get; set; }
    public DateOnly? PeriodEndDate { get; set; }
    public int EstimatedFlowDays { get; set; } = 7;
    public bool IsApproximateDate { get; set; }
    public bool WasDelayed { get; set; }
    [MaxLength(300)]
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class PeriodSignalAlert
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly SignalDate { get; set; }
    [MaxLength(240)]
    public string Message { get; set; } = string.Empty;
    public bool Acknowledged { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class GamificationState
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int TotalXp { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    public int ShieldsRemaining { get; set; } = 3;
    public DateOnly? LastStreakDate { get; set; }
    public bool PeriodShieldActiveToday { get; set; }
}

public class XpEvent
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly LogDate { get; set; }
    [MaxLength(60)]
    public string ActionKey { get; set; } = string.Empty;
    [MaxLength(120)]
    public string Label { get; set; } = string.Empty;
    public int XpAmount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Placeholder schema prepared for Phase 2 encrypted BYOK Gemini configuration.
/// </summary>
public class UserAiConfig
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    [MaxLength(40)]
    public string Provider { get; set; } = "gemini";
    [MaxLength(80)]
    public string ModelName { get; set; } = "gemini-3.5-flash-lite";
    public string? EncryptedApiKey { get; set; }
    [MaxLength(32)]
    public string? KeyPreview { get; set; } // e.g. AIza...7f3Q (never exposes full key)
    public bool IsEnabled { get; set; }
    public int DailyCallLimit { get; set; } = 25;
    public int CallsToday { get; set; }
    public DateOnly? CallsCountDate { get; set; }
    public DateTime? LastTestedAtUtc { get; set; }
    [MaxLength(200)]
    public string? LastTestStatus { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class DailyDigest
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public DateOnly DigestDate { get; set; }
    [MaxLength(800)]
    public string SummaryForHer { get; set; } = string.Empty;
    [MaxLength(800)]
    public string SummaryForPartner { get; set; } = string.Empty;
    [MaxLength(30)]
    public string GeneratedBy { get; set; } = "rule_engine"; // gemini | rule_engine
    public double ProteinG { get; set; }
    public double FiberG { get; set; }
    public int WaterMl { get; set; }
    public int Steps { get; set; }
    public int MedsCompleted { get; set; }
    public int MedsTotal { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
}

public class NotificationEvent
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    [MaxLength(20)]
    public string RecipientRole { get; set; } = "CareAdmin"; // User | CareAdmin
    [MaxLength(40)]
    public string Category { get; set; } = "medicine"; // medicine | water | meal | digest | period_signal
    [MaxLength(120)]
    public string DedupeKey { get; set; } = string.Empty;
    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(400)]
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class PushSubscriptionRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    [MaxLength(500)]
    public string Endpoint { get; set; } = string.Empty;
    [MaxLength(300)]
    public string P256dh { get; set; } = string.Empty;
    [MaxLength(200)]
    public string Auth { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CallLog
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int CallerUserId { get; set; }
    [MaxLength(16)]
    public string CallType { get; set; } = "voice"; // voice | video
    [MaxLength(20)]
    public string Status { get; set; } = "completed"; // completed | missed | declined | cancelled
    public int DurationSeconds { get; set; }
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAtUtc { get; set; }
}

public class ChatMessage
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; } // Workspace / couple scope (strict isolation!)
    public int SenderUserId { get; set; }
    [MaxLength(1000)]
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
}

public class PendingEmailSignup
{
    public int Id { get; set; }
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;
    [MaxLength(80)]
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    [MaxLength(12)]
    public string VerificationCode { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class PrescriptionRecord
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public int UploadedByUserId { get; set; }
    [MaxLength(140)]
    public string DoctorName { get; set; } = string.Empty;
    public DateOnly PrescriptionDate { get; set; }
    [MaxLength(500)]
    public string? FileUrl { get; set; }
    [MaxLength(1000)]
    public string Notes { get; set; } = string.Empty;
    [MaxLength(800)]
    public string DietaryAdvice { get; set; } = string.Empty;
    /// <summary>JSON array of { name, itemType, timeWindow, scheduledTime, instructions }</summary>
    public string ExtractedMedsJson { get; set; } = "[]";
    [MaxLength(30)]
    public string AnalysisSource { get; set; } = "manual"; // manual | gemini
    public bool MedsImported { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
