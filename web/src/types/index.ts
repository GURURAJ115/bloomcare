export type UserRole = 'User' | 'CareAdmin';

export interface UserSummary {
  id: number;
  email: string;
  displayName: string;
  role: UserRole;
  ownerUserId: number;
  avatarUrl?: string | null;
  onboardingCompleted?: boolean;
  partnerInviteCode?: string | null;
  linkedPartnerName?: string | null;
  linkedPartnerAvatarUrl?: string | null;
  linkedPartnerEmail?: string | null;
}

export interface ExtractedMedDraftDto {
  name: string;
  itemType: 'oral' | 'topical' | string;
  timeWindow: string;
  scheduledTime: string;
  instructions: string;
}

export interface PrescriptionDto {
  id: number;
  doctorName: string;
  prescriptionDate: string;
  fileUrl?: string | null;
  notes: string;
  dietaryAdvice: string;
  extractedMeds: ExtractedMedDraftDto[];
  analysisSource: string;
  medsImported: boolean;
  createdAtUtc: string;
}

export interface MealSuggestionDto {
  title: string;
  whyItFits: string;
  approxProteinG: number;
  approxFiberG: number;
  quickTip: string;
}

export interface MealSuggestionsResponseDto {
  intervalLabel: string;
  summaryNote: string;
  source: string;
  suggestions: MealSuggestionDto[];
}

export interface AuthResponse {
  token: string;
  user: UserSummary;
}

export interface ProfileSummary {
  age: number;
  heightCm: number;
  maintenanceMinKg: number;
  maintenanceMaxKg: number;
  waterTargetMl: number;
  stepTarget: number;
  proteinTargetG: number;
  fiberTargetG: number;
  livingContext: string;
  goalSummary: string;
  foodStaples?: string;
  dislikesOrAllergies?: string;
  healthFactors?: string;
}

export interface BadgeDto {
  key: string;
  title: string;
  description: string;
  emoji: string;
  unlocked: boolean;
}

export interface GamificationDto {
  totalXp: number;
  level: number;
  xpIntoLevel: number;
  xpForNextLevel: number;
  currentStreak: number;
  longestStreak: number;
  shieldsRemaining: number;
  periodShieldActiveToday: boolean;
  streakExtendedToday: boolean;
  badges: BadgeDto[];
}

export interface ComfortNoteDto {
  id: number;
  message: string;
  moodContext: string;
  senderLabel?: string;
  createdAtUtc: string;
}

export interface RoutineSlotDto {
  id: number;
  sortOrder: number;
  timeLabel: string;
  displayTime: string;
  title: string;
  description: string;
  category: string;
  intervalTag: string;
  xpReward: number;
  tipText?: string;
  iconName: string;
  completed: boolean;
  completedSource?: string;
}

export interface NutritionProgressDto {
  proteinG: number;
  proteinTargetG: number;
  fiberG: number;
  fiberTargetG: number;
  healthyFatLogged: boolean;
  mealsLoggedCount: number;
  dataSourceLabel: string;
}

export interface WaterFiberDto {
  totalWaterMl: number;
  targetMl: number;
  hadPapaya: boolean;
  hadGuava: boolean;
  hadSalad: boolean;
  hadFlaxseed: boolean;
  hadSeeds: boolean;
  avoidedDryTriggers: boolean;
  fiberChecksDone: number;
}

export interface WalkEntryDto {
  id: number;
  steps: number;
  label: string;
  source: string;
  loggedAtUtc: string;
}

export interface WalkSummaryDto {
  totalSteps: number;
  targetSteps: number;
  entries: WalkEntryDto[];
}

export interface WorkoutExerciseDto {
  name: string;
  reps: string;
  note: string;
}

export interface WorkoutSummaryDto {
  templateId: number;
  dayOfWeekNumber: number;
  title: string;
  subtitle: string;
  durationMinutes: number;
  isRestDay: boolean;
  isPeriodMode: boolean;
  completedToday: boolean;
  exercises: WorkoutExerciseDto[];
}

export interface PendingMedDto {
  id: number;
  name: string;
  itemType: 'oral' | 'topical';
  timeWindow: string;
  scheduledTime: string;
  instructions: string;
  graceMinutesBeforePartnerAlert: number;
  remainingDays?: number | null;
  completedToday: boolean;
  isSnoozed: boolean;
  needsGentleAttention: boolean;
  partnerAlertDue: boolean;
}

export interface DailyCheckInDto {
  mood: string;
  physicalTags: string[];
  fissureComfort: number;
  energyLevel: number;
  cervicalMucusNote?: string;
  freeNote?: string;
}

export interface TodayDashboardDto {
  date: string;
  displayName: string;
  periodModeActive: boolean;
  profile: ProfileSummary;
  gamification: GamificationDto;
  activeComfortNote?: ComfortNoteDto | null;
  routineSlots: RoutineSlotDto[];
  nutrition: NutritionProgressDto;
  waterFiber: WaterFiberDto;
  walk: WalkSummaryDto;
  todayWorkout: WorkoutSummaryDto;
  pendingMeds: PendingMedDto[];
  checkIn?: DailyCheckInDto | null;
  mascotMood: string;
  mascotMessage: string;
  latestDigest?: DailyDigestDto | null;
  partnerDisplayName?: string | null;
  partnerAvatarUrl?: string | null;
}

export interface FoodCatalogItem {
  id: number;
  name: string;
  keywords: string;
  category: string;
  servingLabel: string;
  proteinG: number;
  fiberG: number;
  healthyFat: boolean;
  fissureFriendly: boolean;
  microTags: string;
}

export interface CravingCard {
  id: number;
  title: string;
  category: string;
  zeroGuiltTip: string;
  smartPairing: string;
  bestTime: string;
  accent: string;
}

export interface MealLogDto {
  id: number;
  logDate: string;
  intervalTag: string;
  description: string;
  selectedFoods: string[];
  photoUrl?: string | null;
  saladProteinFirst: boolean;
  fissureFriendlyFiber: boolean;
  estimatedProteinG: number;
  estimatedFiberG: number;
  hasHealthyFat: boolean;
  highlightNote: string;
  gentleSuggestion: string;
  partnerAlertNote?: string | null;
  analysisSource: string;
  source: string;
  loggedAtUtc: string;
}

export interface CreateMealResultDto {
  meal: MealLogDto;
  xpAwarded: number;
  mascotToast: string;
}

export interface CareAdminAlertDto {
  id: string;
  severity: 'high' | 'medium' | 'low';
  category: string;
  title: string;
  detail: string;
}

export interface PeriodSignalAlertDto {
  id: number;
  signalDate: string;
  message: string;
  acknowledged: boolean;
  createdAtUtc: string;
}

export interface AuthConfigDto {
  googleEnabled: boolean;
  googleClientId?: string | null;
  emailVerificationDeliveryConfigured?: boolean;
}

export interface RegisterResponseDto {
  requiresVerification: boolean;
  email: string;
  message: string;
  devCodePreview?: string | null;
}

export interface ChatMessageDto {
  id: number;
  senderUserId: number;
  senderName: string;
  senderAvatarUrl?: string | null;
  body: string;
  isRead: boolean;
  sentAtUtc: string;
}

export interface ChatThreadDto {
  messages: ChatMessageDto[];
  unreadCount: number;
}

export interface DailyDigestDto {
  digestDate: string;
  summaryForHer: string;
  summaryForPartner: string;
  generatedBy: 'gemini' | 'rule_engine' | string;
  proteinG: number;
  fiberG: number;
  waterMl: number;
  steps: number;
  medsCompleted: number;
  medsTotal: number;
  generatedAtUtc: string;
}

export interface NotificationEventDto {
  id: number;
  recipientRole: string;
  category: string;
  title: string;
  body: string;
  createdAtUtc: string;
}

export interface TestAiKeyResultDto {
  success: boolean;
  message: string;
  latencyMs: number;
}

export interface AiConfigStatusDto {
  provider: string;
  modelName: string;
  hasKeyConfigured: boolean;
  keyPreview?: string | null;
  isEnabled: boolean;
  dailyCallLimit: number;
  callsToday: number;
  lastTestedAtUtc?: string | null;
  lastTestStatus?: string | null;
  statusNote: string;
}

export interface CarePulseDashboardDto {
  date: string;
  nutrition: NutritionProgressDto;
  waterFiber: WaterFiberDto;
  walk: WalkSummaryDto;
  routineDoneCount: number;
  routineTotalCount: number;
  workoutCompleted: boolean;
  periodModeActive: boolean;
  gamification: GamificationDto;
  checkIn?: DailyCheckInDto | null;
  medications: PendingMedDto[];
  todayMeals: MealLogDto[];
  alerts: CareAdminAlertDto[];
  unreadPeriodSignals: PeriodSignalAlertDto[];
  dailyPartnerSummary: string;
  currentPhaseShortLabel: string;
  currentCycleDay?: number | null;
  aiConfig: AiConfigStatusDto;
}

export interface CycleRecordDto {
  id: number;
  periodStartDate: string;
  periodEndDate?: string | null;
  estimatedFlowDays: number;
  isApproximateDate: boolean;
  wasDelayed: boolean;
  cycleLengthDaysToNext?: number | null;
  notes?: string | null;
}

export interface DayPhaseForecastDto {
  date: string;
  cycleDay: number;
  phaseName: string;
  moodExpectation: string;
  careTip: string;
  isOvulationWindow: boolean;
  isPeriodWindow: boolean;
  isPrePeriodDipWindow: boolean;
}

export interface BoyfriendCycleIntelligenceDto {
  todayDate: string;
  currentCycleDay?: number | null;
  currentPhaseName: string;
  currentPhaseSummary: string;
  moodGuideForToday: string;
  actionableCareTip: string;
  estimatedOvulationWindowLabel?: string | null;
  nextPeriodEstimateLabel?: string | null;
  averageCycleLengthDays: number;
  cycleLooksIrregular: boolean;
  medicalDisclaimer: string;
  herPeriodModeActive: boolean;
  recentPeriodSignals: PeriodSignalAlertDto[];
  history: CycleRecordDto[];
  upcomingDays: DayPhaseForecastDto[];
}

export interface MedicationItem {
  id: number;
  name: string;
  itemType: 'oral' | 'topical';
  timeWindow: string;
  scheduledTime: string;
  instructions: string;
  graceMinutesBeforePartnerAlert: number;
  remainingDays?: number | null;
  isActive: boolean;
}

export interface ComfortNoteRecord {
  id: number;
  message: string;
  moodContext: string;
  pinnedDate?: string | null;
  isSystemSeed: boolean;
  createdAtUtc: string;
}
