using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

/// <summary>
/// Strictly Boyfriend / CareAdmin-only API endpoints.
/// Hosts Cycle Intelligence, Meds Management, Comfort Notes, Dual Alerts, and AI Key Settings.
/// </summary>
[ApiController]
[Authorize(Roles = AppRoles.CareAdmin)]
[Route("api/admin")]
public class CareAdminController(
    AppDbContext db,
    GamificationService gamification,
    ReminderService reminders,
    CycleIntelligenceService cycleIntel) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<CarePulseDashboardDto>> GetDashboard()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);

        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerId);
        var meals = await db.MealLogs.Where(m => m.OwnerUserId == ownerId && m.LogDate == today).OrderByDescending(m => m.LoggedAtUtc).ToListAsync();
        var protein = Math.Round(meals.Sum(m => m.EstimatedProteinG), 1);
        var fiber = Math.Round(meals.Sum(m => m.EstimatedFiberG), 1);

        var nutrition = new NutritionProgressDto(
            protein, profile.ProteinTargetG, fiber, profile.FiberTargetG,
            meals.Any(m => m.HasHealthyFat), meals.Count,
            meals.Any(m => m.AnalysisSource == "gemini") ? "Gemini + Catalog" : "Built-in Nutrition Catalog"
        );

        var waterMl = await db.HydrationLogs.Where(h => h.OwnerUserId == ownerId && h.LogDate == today).SumAsync(h => h.AmountMl);
        var fc = await db.FiberChecks.FirstOrDefaultAsync(f => f.OwnerUserId == ownerId && f.LogDate == today) ?? new FiberCheckLog();
        var fcCount = (fc.HadPapaya ? 1 : 0) + (fc.HadGuava ? 1 : 0) + (fc.HadSalad ? 1 : 0) + (fc.HadFlaxseed ? 1 : 0) + (fc.HadSeeds ? 1 : 0);
        var waterFiber = new WaterFiberDto(waterMl, profile.WaterTargetMl, fc.HadPapaya, fc.HadGuava, fc.HadSalad, fc.HadFlaxseed, fc.HadSeeds, fc.AvoidedDryTriggers, fcCount);

        var walks = await db.WalkLogs.Where(w => w.OwnerUserId == ownerId && w.LogDate == today).OrderByDescending(w => w.LoggedAtUtc).ToListAsync();
        var walkDto = new WalkSummaryDto(walks.Sum(w => w.Steps), profile.StepTarget, walks.Select(w => new WalkEntryDto(w.Id, w.Steps, w.Label, w.Source, w.LoggedAtUtc)).ToList());

        var routineTotal = await db.RoutineSlots.CountAsync(r => r.OwnerUserId == ownerId);
        var routineDone = await db.RoutineCheckIns.CountAsync(r => r.OwnerUserId == ownerId && r.LogDate == today);
        var workoutDone = await db.WorkoutLogs.AnyAsync(w => w.OwnerUserId == ownerId && w.LogDate == today);
        var gami = await gamification.BuildDtoAsync(ownerId, today);

        var checkIn = await db.DailyCheckIns.FirstOrDefaultAsync(c => c.OwnerUserId == ownerId && c.LogDate == today);
        var checkInDto = checkIn == null ? null : new DailyCheckInDto(
            checkIn.Mood,
            checkIn.PhysicalTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            checkIn.FissureComfort, checkIn.EnergyLevel, checkIn.CervicalMucusNote, checkIn.FreeNote
        );

        var meds = await reminders.GetTodayMedicationsAsync(ownerId, today, nowTime);
        var alerts = await reminders.BuildPartnerAlertsAsync(ownerId, today, nowTime, waterMl, profile.WaterTargetMl, meals.Count, meds);

        var unreadSignals = await db.PeriodSignalAlerts
            .Where(s => s.OwnerUserId == ownerId && !s.Acknowledged)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => new PeriodSignalAlertDto(s.Id, s.SignalDate.ToString("yyyy-MM-dd"), s.Message, s.Acknowledged, s.CreatedAtUtc))
            .ToListAsync();

        var cycleSummary = await cycleIntel.GetIntelligenceAsync(ownerId, today);
        var aiCfg = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == ownerId) ?? new UserAiConfig();

        var summaryParts = new List<string>();
        summaryParts.Add(meals.Count == 0 ? "No meals logged yet today." : $"{meals.Count} meal(s) logged (~{protein}g protein, ~{fiber}g fiber).");
        summaryParts.Add($"Water: {waterMl} ml / {profile.WaterTargetMl} ml.");
        if (meds.Any(m => m.PartnerAlertDue)) summaryParts.Add("A medicine/care item is waiting for a gentle reminder.");
        if (profile.PeriodModeActive) summaryParts.Add("Cozy Period Mode is active — extra warmth today!");

        return Ok(new CarePulseDashboardDto(
            today.ToString("yyyy-MM-dd"),
            nutrition,
            waterFiber,
            walkDto,
            routineDone,
            routineTotal,
            workoutDone,
            profile.PeriodModeActive,
            gami,
            checkInDto,
            meds,
            meals.Select(MealsController.ToDto).ToList(),
            alerts,
            unreadSignals,
            string.Join(" ", summaryParts),
            cycleSummary.CurrentPhaseName,
            cycleSummary.CurrentCycleDay,
            new AiConfigStatusDto(
                aiCfg.Provider, aiCfg.ModelName, !string.IsNullOrEmpty(aiCfg.EncryptedApiKey),
                aiCfg.IsEnabled, aiCfg.DailyCallLimit, aiCfg.CallsToday,
                "Phase 2 activates live encrypted Gemini API key storage, vision meal analysis & nightly dual digest."
            )
        ));
    }

    // --- Boyfriend-Only Cycle Intelligence ---
    [HttpGet("cycle")]
    public async Task<ActionResult<BoyfriendCycleIntelligenceDto>> GetCycleIntelligence()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var dto = await cycleIntel.GetIntelligenceAsync(ownerId, DateOnly.FromDateTime(DateTime.Now));
        return Ok(dto);
    }

    [HttpPost("cycle")]
    public async Task<ActionResult<BoyfriendCycleIntelligenceDto>> AddCycleRecord([FromBody] CreateCycleRecordRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        if (!DateOnly.TryParse(req.PeriodStartDate, out var startDate))
            return BadRequest(new { message = "Invalid period start date." });

        DateOnly? endDate = null;
        if (!string.IsNullOrWhiteSpace(req.PeriodEndDate) && DateOnly.TryParse(req.PeriodEndDate, out var parsedEnd))
            endDate = parsedEnd;
        else
            endDate = startDate.AddDays(Math.Clamp(req.EstimatedFlowDays, 2, 12) - 1);

        db.PartnerCycleRecords.Add(new PartnerCycleRecord
        {
            OwnerUserId = ownerId,
            LoggedByUserId = userId,
            PeriodStartDate = startDate,
            PeriodEndDate = endDate,
            EstimatedFlowDays = Math.Clamp(req.EstimatedFlowDays, 2, 12),
            IsApproximateDate = req.IsApproximateDate,
            WasDelayed = req.WasDelayed,
            Notes = req.Notes?.Trim()
        });

        if (req.ActivateHerPeriodMode)
        {
            var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerId);
            profile.PeriodModeActive = true;
            profile.PeriodModeStartedOn = startDate;
            var gami = await gamification.GetOrCreateAsync(ownerId);
            gami.PeriodShieldActiveToday = true;
        }

        await db.SaveChangesAsync();
        return Ok(await cycleIntel.GetIntelligenceAsync(ownerId, DateOnly.FromDateTime(DateTime.Now)));
    }

    [HttpDelete("cycle/{id:int}")]
    public async Task<IActionResult> DeleteCycleRecord(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var rec = await db.PartnerCycleRecords.FirstOrDefaultAsync(r => r.Id == id && r.OwnerUserId == ownerId);
        if (rec == null) return NotFound();
        db.PartnerCycleRecords.Remove(rec);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("period-signals/{id:int}/ack")]
    public async Task<IActionResult> AcknowledgePeriodSignal(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var signal = await db.PeriodSignalAlerts.FirstOrDefaultAsync(s => s.Id == id && s.OwnerUserId == ownerId);
        if (signal == null) return NotFound();
        signal.Acknowledged = true;
        await db.SaveChangesAsync();
        return Ok(new { acknowledged = true });
    }

    // --- Medicines & Topical Care ---
    [HttpGet("medications")]
    public async Task<IActionResult> GetMedications()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var meds = await db.Medications.Where(m => m.OwnerUserId == ownerId).OrderBy(m => m.ScheduledTime).ToListAsync();
        return Ok(meds);
    }

    [HttpPost("medications")]
    public async Task<IActionResult> CreateMedication([FromBody] CreateMedicationRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var item = new MedicationItem
        {
            OwnerUserId = ownerId,
            CreatedByUserId = userId,
            Name = req.Name.Trim(),
            ItemType = req.ItemType == "topical" ? "topical" : "oral",
            TimeWindow = req.TimeWindow.ToLowerInvariant(),
            ScheduledTime = req.ScheduledTime,
            Instructions = req.Instructions.Trim(),
            GraceMinutesBeforePartnerAlert = Math.Clamp(req.GraceMinutesBeforePartnerAlert, 5, 180),
            RemainingDays = req.RemainingDays,
            IsActive = true
        };
        db.Medications.Add(item);
        await db.SaveChangesAsync();
        return Ok(item);
    }

    [HttpPut("medications/{id:int}")]
    public async Task<IActionResult> UpdateMedication(int id, [FromBody] UpdateMedicationRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var item = await db.Medications.FirstOrDefaultAsync(m => m.Id == id && m.OwnerUserId == ownerId);
        if (item == null) return NotFound();

        item.Name = req.Name.Trim();
        item.ItemType = req.ItemType == "topical" ? "topical" : "oral";
        item.TimeWindow = req.TimeWindow.ToLowerInvariant();
        item.ScheduledTime = req.ScheduledTime;
        item.Instructions = req.Instructions.Trim();
        item.GraceMinutesBeforePartnerAlert = Math.Clamp(req.GraceMinutesBeforePartnerAlert, 5, 180);
        item.RemainingDays = req.RemainingDays;
        item.IsActive = req.IsActive;
        await db.SaveChangesAsync();
        return Ok(item);
    }

    [HttpDelete("medications/{id:int}")]
    public async Task<IActionResult> DeleteMedication(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var item = await db.Medications.FirstOrDefaultAsync(m => m.Id == id && m.OwnerUserId == ownerId);
        if (item == null) return NotFound();
        db.Medications.Remove(item);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // --- Comfort Notes ---
    [HttpGet("notes")]
    public async Task<IActionResult> GetNotes()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var notes = await db.ComfortNotes
            .Where(n => n.OwnerUserId == ownerId)
            .OrderBy(n => n.IsSystemSeed)
            .ThenByDescending(n => n.CreatedAtUtc)
            .ToListAsync();
        return Ok(notes);
    }

    [HttpPost("notes")]
    public async Task<IActionResult> CreateNote([FromBody] CreateComfortNoteRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        DateOnly? pinned = DateOnly.TryParse(req.PinnedDate, out var d) ? d : DateOnly.FromDateTime(DateTime.Now);
        var note = new ComfortNote
        {
            OwnerUserId = ownerId,
            SenderUserId = userId,
            Message = req.Message.Trim(),
            MoodContext = string.IsNullOrWhiteSpace(req.MoodContext) ? "any" : req.MoodContext,
            PinnedDate = pinned,
            IsSystemSeed = false
        };
        db.ComfortNotes.Add(note);
        await db.SaveChangesAsync();
        return Ok(note);
    }

    [HttpDelete("notes/{id:int}")]
    public async Task<IActionResult> DeleteNote(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var note = await db.ComfortNotes.FirstOrDefaultAsync(n => n.Id == id && n.OwnerUserId == ownerId);
        if (note == null) return NotFound();
        db.ComfortNotes.Remove(note);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // --- AI Config Placeholder (Phase 2 wires encrypted Gemini key + Vision calls) ---
    [HttpGet("ai-config")]
    public async Task<ActionResult<AiConfigStatusDto>> GetAiConfig()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var cfg = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == ownerId) ?? new UserAiConfig();
        return Ok(new AiConfigStatusDto(
            cfg.Provider, cfg.ModelName, !string.IsNullOrEmpty(cfg.EncryptedApiKey),
            cfg.IsEnabled, cfg.DailyCallLimit, cfg.CallsToday,
            "Ready for Phase 2: encrypted BYOK Gemini key storage, photo analysis, and nightly dual digest."
        ));
    }

    [HttpPut("ai-config")]
    public async Task<ActionResult<AiConfigStatusDto>> UpdateAiConfigPlaceholder([FromBody] UpdateAiConfigPlaceholderRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var cfg = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == ownerId);
        if (cfg == null)
        {
            cfg = new UserAiConfig { OwnerUserId = ownerId };
            db.UserAiConfigs.Add(cfg);
        }
        cfg.ModelName = string.IsNullOrWhiteSpace(req.ModelName) ? "gemini-2.5-flash" : req.ModelName.Trim();
        cfg.DailyCallLimit = Math.Clamp(req.DailyCallLimit, 5, 200);
        cfg.IsEnabled = req.IsEnabled;
        cfg.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return Ok(new AiConfigStatusDto(
            cfg.Provider, cfg.ModelName, !string.IsNullOrEmpty(cfg.EncryptedApiKey),
            cfg.IsEnabled, cfg.DailyCallLimit, cfg.CallsToday,
            "Preferences saved! Live Gemini API key entry lands in Phase 2."
        ));
    }
}
