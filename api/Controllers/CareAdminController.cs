using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Hubs;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

/// <summary>
/// Strictly Boyfriend / CareAdmin-only API endpoints.
/// Hosts Cycle Intelligence, Doctor PDF export, Meds Management, Comfort Notes,
/// Dual Alerts, Nightly Dual Digest, and Encrypted Gemini BYOK settings.
/// </summary>
[ApiController]
[Authorize(Roles = AppRoles.CareAdmin)]
[Route("api/admin")]
public class CareAdminController(
    AppDbContext db,
    GamificationService gamification,
    ReminderService reminders,
    CycleIntelligenceService cycleIntel,
    KeyProtectionService keyProtection,
    GeminiAnalysisService geminiAnalysis,
    DoctorReportPdfService doctorPdf,
    IHubContext<ChatHub> hub) : ControllerBase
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
        var aiCfg = await geminiAnalysis.GetOrCreateConfigAsync(ownerId);

        var summaryParts = new List<string>
        {
            meals.Count == 0 ? "No meals logged yet today." : $"{meals.Count} meal(s) logged (~{protein}g protein, ~{fiber}g fiber).",
            $"Water: {waterMl} ml / {profile.WaterTargetMl} ml."
        };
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
            BuildAiStatusDto(aiCfg)
        ));
    }

    // --- Boyfriend-Only Cycle Intelligence ---
    [HttpGet("cycle")]
    public async Task<ActionResult<BoyfriendCycleIntelligenceDto>> GetCycleIntelligence()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        return Ok(await cycleIntel.GetIntelligenceAsync(ownerId, DateOnly.FromDateTime(DateTime.Now)));
    }

    [HttpPost("cycle")]
    public async Task<ActionResult<BoyfriendCycleIntelligenceDto>> AddCycleRecord([FromBody] CreateCycleRecordRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        if (!DateOnly.TryParse(req.PeriodStartDate, out var startDate))
            return BadRequest(new { message = "Invalid period start date." });

        DateOnly? endDate = !string.IsNullOrWhiteSpace(req.PeriodEndDate) && DateOnly.TryParse(req.PeriodEndDate, out var parsedEnd)
            ? parsedEnd
            : startDate.AddDays(Math.Clamp(req.EstimatedFlowDays, 2, 12) - 1);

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

    [HttpPut("cycle/{id:int}")]
    public async Task<ActionResult<BoyfriendCycleIntelligenceDto>> UpdateCycleRecord(int id, [FromBody] UpdateCycleRecordRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var rec = await db.PartnerCycleRecords.FirstOrDefaultAsync(r => r.Id == id && r.OwnerUserId == ownerId);
        if (rec == null) return NotFound();

        if (!DateOnly.TryParse(req.PeriodStartDate, out var startDate))
            return BadRequest(new { message = "Invalid period start date." });

        rec.PeriodStartDate = startDate;
        rec.PeriodEndDate = !string.IsNullOrWhiteSpace(req.PeriodEndDate) && DateOnly.TryParse(req.PeriodEndDate, out var parsedEnd)
            ? parsedEnd
            : startDate.AddDays(Math.Clamp(req.EstimatedFlowDays, 2, 12) - 1);
        rec.EstimatedFlowDays = Math.Clamp(req.EstimatedFlowDays, 2, 12);
        rec.IsApproximateDate = req.IsApproximateDate;
        rec.WasDelayed = req.WasDelayed;
        rec.Notes = req.Notes?.Trim();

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

    // --- 1-Click Gynecologist / Doctor Visit Summary PDF ---
    [HttpGet("report/doctor-pdf")]
    public async Task<IActionResult> DownloadDoctorPdf([FromQuery] int months = 6)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var bytes = await doctorPdf.GenerateDoctorSummaryPdfAsync(ownerId, months);
        var fileName = $"BloomCare_Doctor_Summary_{months}mo_{DateTime.Now:yyyy-MM-dd}.pdf";
        return File(bytes, "application/pdf", fileName);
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

    [HttpPost("medications/{id:int}/remind-chat")]
    public async Task<ActionResult<ChatMessageDto>> SendMedReminderInChat(int id)
    {
        var (partnerUserId, ownerId, _) = AuthService.GetClaims(User);
        var med = await db.Medications.FirstOrDefaultAsync(m => m.Id == id && m.OwnerUserId == ownerId);
        if (med == null) return NotFound();

        var sender = await db.Users.FindAsync(partnerUserId);
        var verb = med.ItemType == "topical" ? "apply" : "take";
        var note = string.IsNullOrWhiteSpace(med.Instructions) ? "" : $" ({med.Instructions})";
        var text = $"Hey love, gentle reminder to {verb} your {med.Name}{note} 💛";

        var msg = new ChatMessage
        {
            OwnerUserId = ownerId,
            SenderUserId = partnerUserId,
            Body = text.Length > 1000 ? text[..1000] : text,
            IsRead = false,
            SentAtUtc = DateTime.UtcNow
        };
        db.ChatMessages.Add(msg);
        await db.SaveChangesAsync();

        var dto = new ChatMessageDto(
            msg.Id, msg.SenderUserId, sender?.DisplayName ?? "Partner", sender?.AvatarUrl,
            msg.Body, msg.IsRead, msg.SentAtUtc
        );
        await hub.Clients.Group(ChatHub.GroupName(ownerId)).SendAsync("ReceiveMessage", dto);
        return Ok(dto);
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

    // --- Encrypted Gemini BYOK Settings ---
    [HttpGet("ai-config")]
    public async Task<ActionResult<AiConfigStatusDto>> GetAiConfig()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var cfg = await geminiAnalysis.GetOrCreateConfigAsync(ownerId);
        return Ok(BuildAiStatusDto(cfg));
    }

    [HttpPut("ai-config")]
    public async Task<ActionResult<AiConfigStatusDto>> SaveAiConfig([FromBody] SaveAiKeyRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var cfg = await geminiAnalysis.GetOrCreateConfigAsync(ownerId);

        if (!string.IsNullOrWhiteSpace(req.ApiKey))
        {
            cfg.EncryptedApiKey = keyProtection.Protect(req.ApiKey);
            cfg.KeyPreview = KeyProtectionService.MaskKey(req.ApiKey);
        }

        var requestedModel = string.IsNullOrWhiteSpace(req.ModelName) ? "gemini-3.5-flash-lite" : req.ModelName.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(requestedModel, @"^[a-zA-Z0-9._-]{3,80}$"))
            return BadRequest(new { message = "Invalid Gemini model name format." });
        cfg.ModelName = requestedModel;
        cfg.DailyCallLimit = Math.Clamp(req.DailyCallLimit, 5, 200);
        cfg.IsEnabled = req.IsEnabled && !string.IsNullOrEmpty(cfg.EncryptedApiKey);
        cfg.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return Ok(BuildAiStatusDto(cfg));
    }

    [HttpDelete("ai-config/key")]
    public async Task<ActionResult<AiConfigStatusDto>> RemoveAiKey()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var cfg = await geminiAnalysis.GetOrCreateConfigAsync(ownerId);
        cfg.EncryptedApiKey = null;
        cfg.KeyPreview = null;
        cfg.IsEnabled = false;
        cfg.LastTestStatus = null;
        cfg.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(BuildAiStatusDto(cfg));
    }

    [HttpPost("ai-config/test")]
    public async Task<ActionResult<TestAiKeyResultDto>> TestAiKey([FromBody] TestAiKeyRequest req)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        return Ok(await geminiAnalysis.TestConnectionAsync(ownerId, req.ApiKey, req.ModelName));
    }

    // --- End-of-Day Dual Digest ---
    [HttpGet("digest/latest")]
    public async Task<ActionResult<List<DailyDigestDto>>> GetRecentDigests()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var list = await db.DailyDigests
            .Where(d => d.OwnerUserId == ownerId)
            .OrderByDescending(d => d.DigestDate)
            .Take(7)
            .ToListAsync();
        return Ok(list.Select(GeminiAnalysisService.ToDto).ToList());
    }

    [HttpPost("digest/generate")]
    public async Task<ActionResult<DailyDigestDto>> GenerateTodayDigest()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var dto = await geminiAnalysis.GenerateDailyDigestAsync(ownerId, DateOnly.FromDateTime(DateTime.Now));
        return Ok(dto);
    }

    // --- Notification Event History ---
    [HttpGet("notifications")]
    public async Task<ActionResult<List<NotificationEventDto>>> GetNotifications()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var events = await db.NotificationEvents
            .Where(n => n.OwnerUserId == ownerId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(25)
            .Select(n => new NotificationEventDto(n.Id, n.RecipientRole, n.Category, n.Title, n.Body, n.CreatedAtUtc))
            .ToListAsync();
        return Ok(events);
    }

    private static AiConfigStatusDto BuildAiStatusDto(UserAiConfig cfg)
    {
        bool hasKey = !string.IsNullOrEmpty(cfg.EncryptedApiKey);
        string note = hasKey && cfg.IsEnabled
            ? $"Gemini active ({cfg.CallsToday}/{cfg.DailyCallLimit} calls today). Falls back to built-in catalog if quota reached."
            : hasKey
            ? "Key saved (encrypted) but paused — toggle ON to activate live photo analysis."
            : "No key added — using built-in Indian PG Nutrition Catalog (100% free & offline).";

        return new AiConfigStatusDto(
            cfg.Provider, cfg.ModelName, hasKey, cfg.KeyPreview,
            cfg.IsEnabled, cfg.DailyCallLimit, cfg.CallsToday,
            cfg.LastTestedAtUtc, cfg.LastTestStatus, note
        );
    }
}
