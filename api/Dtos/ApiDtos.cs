namespace LeanPcos.Api.Dtos;

public record LoginRequest(string Email, string Password);
public record RegisterRequest(string DisplayName, string Email, string Password);
public record RegisterResponseDto(bool RequiresVerification, string Email, string Message, string? DevCodePreview = null);
public record VerifyEmailRequest(string Email, string Code);
public record ResendCodeRequest(string Email);
public record GoogleAuthRequest(string IdToken);
public record AuthConfigDto(bool GoogleEnabled, string? GoogleClientId, bool EmailVerificationDeliveryConfigured);
public record AuthResponse(string Token, UserSummaryDto User);
public record UserSummaryDto(
    int Id,
    string Email,
    string DisplayName,
    string Role,
    int OwnerUserId,
    string? AvatarUrl = null,
    bool OnboardingCompleted = true,
    string? PartnerInviteCode = null,
    string? LinkedPartnerName = null,
    string? LinkedPartnerAvatarUrl = null,
    string? LinkedPartnerEmail = null
);

public record UpdateProfileNameRequest(string DisplayName);
public record UpdateCompanionEmailRequest(string Email);
public record JoinByInviteCodeRequest(string InviteCode);

public record CompleteOnboardingRequest(
    string SetupRole, // "self" | "partner_link" | "partner_create"
    string? PartnerInviteCode,
    string? HerName,
    string? HerEmail,
    int Age,
    double HeightCm,
    double MaintenanceMinKg,
    double MaintenanceMaxKg,
    int WaterTargetMl,
    int StepTarget,
    int ProteinTargetG,
    int FiberTargetG,
    string LivingContext,
    string GoalSummary,
    string FoodStaples,
    string DislikesOrAllergies,
    string HealthFactors
);

public record ExtractedMedDraftDto(
    string Name,
    string ItemType,
    string TimeWindow,
    string ScheduledTime,
    string Instructions
);

public record PrescriptionDto(
    int Id,
    string DoctorName,
    string PrescriptionDate,
    string? FileUrl,
    string Notes,
    string DietaryAdvice,
    List<ExtractedMedDraftDto> ExtractedMeds,
    string AnalysisSource,
    bool MedsImported,
    DateTime CreatedAtUtc
);

public record MealSuggestionDto(
    string Title,
    string WhyItFits,
    double ApproxProteinG,
    double ApproxFiberG,
    string QuickTip
);

public record MealSuggestionsResponseDto(
    string IntervalLabel,
    string SummaryNote,
    string Source,
    List<MealSuggestionDto> Suggestions
);

public record TodayDashboardDto(
    string Date,
    string DisplayName,
    bool PeriodModeActive,
    ProfileSummaryDto Profile,
    GamificationDto Gamification,
    ComfortNoteDto? ActiveComfortNote,
    List<RoutineSlotDto> RoutineSlots,
    NutritionProgressDto Nutrition,
    WaterFiberDto WaterFiber,
    WalkSummaryDto Walk,
    WorkoutSummaryDto TodayWorkout,
    List<PendingMedDto> PendingMeds,
    DailyCheckInDto? CheckIn,
    string MascotMood,
    string MascotMessage,
    DailyDigestDto? LatestDigest,
    string? PartnerDisplayName = null,
    string? PartnerAvatarUrl = null
);

public record DailyDigestDto(
    string DigestDate,
    string SummaryForHer,
    string SummaryForPartner,
    string GeneratedBy,
    double ProteinG,
    double FiberG,
    int WaterMl,
    int Steps,
    int MedsCompleted,
    int MedsTotal,
    DateTime GeneratedAtUtc
);

public record NotificationEventDto(
    int Id,
    string RecipientRole,
    string Category,
    string Title,
    string Body,
    DateTime CreatedAtUtc
);

public record SavePushSubscriptionRequest(string Endpoint, string P256dh, string Auth);

public record ChatMessageDto(
    int Id,
    int SenderUserId,
    string SenderName,
    string? SenderAvatarUrl,
    string Body,
    bool IsRead,
    DateTime SentAtUtc
);

public record ChatThreadDto(
    List<ChatMessageDto> Messages,
    int UnreadCount
);

public record SendChatMessageRequest(string Body);

public record CreateCallLogRequest(string CallType, string Status, int DurationSeconds, int? CallerUserId = null);

public record CallLogDto(
    int Id,
    int CallerUserId,
    string CallerName,
    string CallType,
    string Status,
    int DurationSeconds,
    DateTime StartedAtUtc
);

public record ProfileSummaryDto(
    int Age,
    double HeightCm,
    double MaintenanceMinKg,
    double MaintenanceMaxKg,
    int WaterTargetMl,
    int StepTarget,
    int ProteinTargetG,
    int FiberTargetG,
    string LivingContext,
    string GoalSummary,
    string FoodStaples = "",
    string DislikesOrAllergies = "",
    string HealthFactors = ""
);

public record GamificationDto(
    int TotalXp,
    int Level,
    int XpIntoLevel,
    int XpForNextLevel,
    int CurrentStreak,
    int LongestStreak,
    int ShieldsRemaining,
    bool PeriodShieldActiveToday,
    bool StreakExtendedToday,
    List<BadgeDto> Badges
);

public record BadgeDto(string Key, string Title, string Description, string Emoji, bool Unlocked);

public record ComfortNoteDto(int Id, string Message, string MoodContext, string? SenderLabel, DateTime CreatedAtUtc);

public record RoutineSlotDto(
    int Id,
    int SortOrder,
    string TimeLabel,
    string DisplayTime,
    string Title,
    string Description,
    string Category,
    string IntervalTag,
    int XpReward,
    string? TipText,
    string IconName,
    bool Completed,
    string? CompletedSource
);

public record NutritionProgressDto(
    double ProteinG,
    int ProteinTargetG,
    double FiberG,
    int FiberTargetG,
    bool HealthyFatLogged,
    int MealsLoggedCount,
    string DataSourceLabel
);

public record WaterFiberDto(
    int TotalWaterMl,
    int TargetMl,
    bool HadPapaya,
    bool HadGuava,
    bool HadSalad,
    bool HadFlaxseed,
    bool HadSeeds,
    bool AvoidedDryTriggers,
    int FiberChecksDone
);

public record WalkSummaryDto(int TotalSteps, int TargetSteps, List<WalkEntryDto> Entries);
public record WalkEntryDto(int Id, int Steps, string Label, string Source, DateTime LoggedAtUtc);

public record WorkoutExerciseDto(string Name, string Reps, string Note);
public record WorkoutSummaryDto(
    int TemplateId,
    int DayOfWeekNumber,
    string Title,
    string Subtitle,
    int DurationMinutes,
    bool IsRestDay,
    bool IsPeriodMode,
    bool CompletedToday,
    List<WorkoutExerciseDto> Exercises
);

public record PendingMedDto(
    int Id,
    string Name,
    string ItemType,
    string TimeWindow,
    string ScheduledTime,
    string Instructions,
    int GraceMinutesBeforePartnerAlert,
    int? RemainingDays,
    bool CompletedToday,
    bool IsSnoozed,
    bool NeedsGentleAttention,
    bool PartnerAlertDue
);

public record DailyCheckInDto(
    string Mood,
    List<string> PhysicalTags,
    int FissureComfort,
    int EnergyLevel,
    string? CervicalMucusNote,
    string? FreeNote
);

public record AddWaterRequest(int AmountMl);
public record UpdateFiberRequest(bool HadPapaya, bool HadGuava, bool HadSalad, bool HadFlaxseed, bool HadSeeds, bool AvoidedDryTriggers);
public record AddWalkRequest(int Steps, string Label);
public record CompleteWorkoutRequest(int WorkoutTemplateId, int DurationMinutes, bool PeriodModeUsed, string EnergyAfter, string? Notes);
public record TogglePeriodModeRequest(bool Active);
public record SaveCheckInRequest(string Mood, List<string> PhysicalTags, int FissureComfort, int EnergyLevel, string? CervicalMucusNote, string? FreeNote);

public record MealLogDto(
    int Id,
    string LogDate,
    string IntervalTag,
    string Description,
    List<string> SelectedFoods,
    string? PhotoUrl,
    bool SaladProteinFirst,
    bool FissureFriendlyFiber,
    double EstimatedProteinG,
    double EstimatedFiberG,
    bool HasHealthyFat,
    string HighlightNote,
    string GentleSuggestion,
    string? PartnerAlertNote,
    string AnalysisSource,
    string Source,
    DateTime LoggedAtUtc
);

public record CreateMealResultDto(MealLogDto Meal, int XpAwarded, string MascotToast);

public record MedicationActionRequest(string Action); // complete | snooze
public record CreateMedicationRequest(
    string Name,
    string ItemType,
    string TimeWindow,
    string ScheduledTime,
    string Instructions,
    int GraceMinutesBeforePartnerAlert,
    int? RemainingDays
);

public record UpdateMedicationRequest(
    string Name,
    string ItemType,
    string TimeWindow,
    string ScheduledTime,
    string Instructions,
    int GraceMinutesBeforePartnerAlert,
    int? RemainingDays,
    bool IsActive
);

public record CreateComfortNoteRequest(string Message, string MoodContext, string? PinnedDate);

public record CreateCycleRecordRequest(
    string PeriodStartDate,
    string? PeriodEndDate,
    int EstimatedFlowDays,
    bool IsApproximateDate,
    bool WasDelayed,
    string? Notes,
    bool ActivateHerPeriodMode
);

public record UpdateCycleRecordRequest(
    string PeriodStartDate,
    string? PeriodEndDate,
    int EstimatedFlowDays,
    bool IsApproximateDate,
    bool WasDelayed,
    string? Notes
);

public record CycleRecordDto(
    int Id,
    string PeriodStartDate,
    string? PeriodEndDate,
    int EstimatedFlowDays,
    bool IsApproximateDate,
    bool WasDelayed,
    int? CycleLengthDaysToNext,
    string? Notes
);

public record DayPhaseForecastDto(
    string Date,
    int CycleDay,
    string PhaseName,
    string MoodExpectation,
    string CareTip,
    bool IsOvulationWindow,
    bool IsPeriodWindow,
    bool IsPrePeriodDipWindow
);

public record BoyfriendCycleIntelligenceDto(
    string TodayDate,
    int? CurrentCycleDay,
    string CurrentPhaseName,
    string CurrentPhaseSummary,
    string MoodGuideForToday,
    string ActionableCareTip,
    string? EstimatedOvulationWindowLabel,
    string? NextPeriodEstimateLabel,
    int AverageCycleLengthDays,
    bool CycleLooksIrregular,
    string MedicalDisclaimer,
    bool HerPeriodModeActive,
    List<PeriodSignalAlertDto> RecentPeriodSignals,
    List<CycleRecordDto> History,
    List<DayPhaseForecastDto> UpcomingDays
);

public record PeriodSignalAlertDto(int Id, string SignalDate, string Message, bool Acknowledged, DateTime CreatedAtUtc);

public record CareAdminAlertDto(string Id, string Severity, string Category, string Title, string Detail);

public record CarePulseDashboardDto(
    string Date,
    NutritionProgressDto Nutrition,
    WaterFiberDto WaterFiber,
    WalkSummaryDto Walk,
    int RoutineDoneCount,
    int RoutineTotalCount,
    bool WorkoutCompleted,
    bool PeriodModeActive,
    GamificationDto Gamification,
    DailyCheckInDto? CheckIn,
    List<PendingMedDto> Medications,
    List<MealLogDto> TodayMeals,
    List<CareAdminAlertDto> Alerts,
    List<PeriodSignalAlertDto> UnreadPeriodSignals,
    string DailyPartnerSummary,
    string CurrentPhaseShortLabel,
    int? CurrentCycleDay,
    AiConfigStatusDto AiConfig
);

public record AiConfigStatusDto(
    string Provider,
    string ModelName,
    bool HasKeyConfigured,
    string? KeyPreview,
    bool IsEnabled,
    int DailyCallLimit,
    int CallsToday,
    DateTime? LastTestedAtUtc,
    string? LastTestStatus,
    string StatusNote
);

public record SaveAiKeyRequest(string? ApiKey, string ModelName, bool IsEnabled, int DailyCallLimit);
public record TestAiKeyRequest(string? ApiKey, string? ModelName);
public record TestAiKeyResultDto(bool Success, string Message, long LatencyMs);
