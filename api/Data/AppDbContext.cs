using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<RoutineSlotTemplate> RoutineSlots => Set<RoutineSlotTemplate>();
    public DbSet<RoutineCheckIn> RoutineCheckIns => Set<RoutineCheckIn>();
    public DbSet<FoodCatalogItem> FoodCatalog => Set<FoodCatalogItem>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<HydrationLog> HydrationLogs => Set<HydrationLog>();
    public DbSet<FiberCheckLog> FiberChecks => Set<FiberCheckLog>();
    public DbSet<WalkLog> WalkLogs => Set<WalkLog>();
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<WorkoutLog> WorkoutLogs => Set<WorkoutLog>();
    public DbSet<DailyCheckIn> DailyCheckIns => Set<DailyCheckIn>();
    public DbSet<CravingCard> CravingCards => Set<CravingCard>();
    public DbSet<MedicationItem> Medications => Set<MedicationItem>();
    public DbSet<MedicationLog> MedicationLogs => Set<MedicationLog>();
    public DbSet<ComfortNote> ComfortNotes => Set<ComfortNote>();
    public DbSet<PartnerCycleRecord> PartnerCycleRecords => Set<PartnerCycleRecord>();
    public DbSet<PeriodSignalAlert> PeriodSignalAlerts => Set<PeriodSignalAlert>();
    public DbSet<GamificationState> GamificationStates => Set<GamificationState>();
    public DbSet<XpEvent> XpEvents => Set<XpEvent>();
    public DbSet<UserAiConfig> UserAiConfigs => Set<UserAiConfig>();
    public DbSet<DailyDigest> DailyDigests => Set<DailyDigest>();
    public DbSet<NotificationEvent> NotificationEvents => Set<NotificationEvent>();
    public DbSet<PushSubscriptionRecord> PushSubscriptions => Set<PushSubscriptionRecord>();
    public DbSet<PrescriptionRecord> Prescriptions => Set<PrescriptionRecord>();
    public DbSet<PendingEmailSignup> PendingEmailSignups => Set<PendingEmailSignup>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<CallLog> CallLogs => Set<CallLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<AppUser>()
            .HasOne(u => u.Profile)
            .WithOne(p => p.User)
            .HasForeignKey<UserProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RoutineCheckIn>()
            .HasIndex(r => new { r.OwnerUserId, r.RoutineSlotTemplateId, r.LogDate })
            .IsUnique();

        modelBuilder.Entity<FiberCheckLog>()
            .HasIndex(f => new { f.OwnerUserId, f.LogDate })
            .IsUnique();

        modelBuilder.Entity<DailyCheckIn>()
            .HasIndex(c => new { c.OwnerUserId, c.LogDate })
            .IsUnique();

        modelBuilder.Entity<GamificationState>()
            .HasIndex(g => g.OwnerUserId)
            .IsUnique();

        modelBuilder.Entity<UserAiConfig>()
            .HasIndex(a => a.OwnerUserId)
            .IsUnique();

        modelBuilder.Entity<DailyDigest>()
            .HasIndex(d => new { d.OwnerUserId, d.DigestDate })
            .IsUnique();

        modelBuilder.Entity<NotificationEvent>()
            .HasIndex(n => new { n.OwnerUserId, n.DedupeKey })
            .IsUnique();

        modelBuilder.Entity<PendingEmailSignup>()
            .HasIndex(p => p.Email)
            .IsUnique();

        modelBuilder.Entity<ChatMessage>()
            .HasIndex(c => new { c.OwnerUserId, c.SentAtUtc });

        modelBuilder.Entity<CallLog>()
            .HasIndex(c => new { c.OwnerUserId, c.StartedAtUtc });

        modelBuilder.Entity<MedicationLog>()
            .HasIndex(m => new { m.MedicationItemId, m.LogDate })
            .IsUnique();
    }
}
