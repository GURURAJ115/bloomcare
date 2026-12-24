using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ProfileController(
    AppDbContext db,
    AuthService authService,
    UserProvisioningService provisioning,
    IPhotoStorageService photoStorage) : ControllerBase
{
    [HttpPut("name")]
    public async Task<IActionResult> UpdateDisplayName([FromBody] UpdateProfileNameRequest req)
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.DisplayName))
        {
            user.DisplayName = req.DisplayName.Trim();
            await db.SaveChangesAsync();
        }
        return Ok(new { displayName = user.DisplayName });
    }

    [HttpPut("companion-email")]
    [Authorize(Roles = AppRoles.CareAdmin)]
    public async Task<IActionResult> UpdateCompanionEmail([FromBody] UpdateCompanionEmailRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        if (ownerId == userId)
            return BadRequest(new { message = "No separate companion account is linked yet. Re-run setup wizard to create one." });

        var email = req.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return BadRequest(new { message = "Please enter a valid email address." });

        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email && u.Id != ownerId))
            return Conflict(new { message = "Another account already uses that email." });

        var owner = await db.Users.FindAsync(ownerId);
        if (owner == null) return NotFound();

        // Security: only allow setting email on an UNCLAIMED placeholder account (never hijack a verified user's email!)
        if (!owner.Email.StartsWith("pending-", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Her companion account already has a verified email and cannot be changed from Care Console." });

        owner.Email = email;
        owner.EmailVerified = true;
        await db.SaveChangesAsync();
        return Ok(new { email = owner.Email, message = $"Updated! Tell her to sign in with Google using {owner.Email}." });
    }

    [HttpPost("avatar")]
    [RequestSizeLimit(5_000_000)]
    public async Task<IActionResult> UploadAvatar([FromForm] IFormFile file)
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return NotFound();
        if (file == null || file.Length == 0) return BadRequest(new { message = "Please pick an image." });

        var url = await photoStorage.SaveMealPhotoAsync(file, userId);
        user.AvatarUrl = url;
        await db.SaveChangesAsync();
        return Ok(new { avatarUrl = url });
    }

    /// <summary>
    /// Universal 1-Box Invite Code Endpoint!
    /// Automatically determines the right role:
    ///  - If code belongs to a placeholder account created by a CareAdmin -> caller CLAIMS that profile as User (her app)!
    ///  - If code belongs to a real User -> caller links as CareAdmin (boyfriend/partner console)!
    /// </summary>
    [HttpPost("join-code")]
    [EnableRateLimiting("invite")]
    public async Task<ActionResult<AuthResponse>> JoinByInviteCode([FromBody] JoinByInviteCodeRequest req)
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var me = await db.Users.FindAsync(userId);
        if (me == null) return NotFound();

        var code = req.InviteCode?.Trim().ToUpperInvariant() ?? "";
        if (string.IsNullOrWhiteSpace(code))
            return BadRequest(new { message = "Please enter the 6-character invite code." });

        // Match either a companion owner's invite code OR a CareAdmin's linked owner's invite code
        var target = await db.Users.FirstOrDefaultAsync(u => u.PartnerInviteCode == code);
        if (target == null)
            return NotFound(new { message = "Invite code not found. Double-check the 6 characters!" });

        // Resolve to the companion owner row if the code happened to sit on a CareAdmin
        if (target.Role == AppRoles.CareAdmin && target.LinkedOwnerUserId.HasValue)
        {
            var resolved = await db.Users.FindAsync(target.LinkedOwnerUserId.Value);
            if (resolved != null) target = resolved;
        }

        if (target.Id == me.Id)
            return BadRequest(new { message = "That's your own invite code — share it with your partner!" });

        // CASE A: Target is a placeholder profile pre-created by a CareAdmin (pending-...@bloomcare.local)
        // Transfer ALL pre-configured data directly to HER real account (`me` becomes User)!
        if (target.Email.StartsWith("pending-", StringComparison.OrdinalIgnoreCase))
        {
            var oldOwnerId = target.Id;
            var newOwnerId = me.Id;

            // Remove caller's empty starter profile/slots/gamification/aiConfig so claimed data moves cleanly
            var oldCallerProfile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == newOwnerId);
            if (oldCallerProfile != null) db.UserProfiles.Remove(oldCallerProfile);
            var oldCallerSlots = await db.RoutineSlots.Where(s => s.OwnerUserId == newOwnerId).ToListAsync();
            db.RoutineSlots.RemoveRange(oldCallerSlots);
            var oldCallerGami = await db.GamificationStates.FirstOrDefaultAsync(g => g.OwnerUserId == newOwnerId);
            if (oldCallerGami != null) db.GamificationStates.Remove(oldCallerGami);
            var oldCallerAi = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == newOwnerId);
            if (oldCallerAi != null) db.UserAiConfigs.Remove(oldCallerAi);
            var oldCallerNotes = await db.ComfortNotes.Where(n => n.OwnerUserId == newOwnerId && n.IsSystemSeed).ToListAsync();
            db.ComfortNotes.RemoveRange(oldCallerNotes);
            await db.SaveChangesAsync();

            // Re-point placeholder's rich setup to caller's real User ID
            var targetProfile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == oldOwnerId);
            if (targetProfile != null) { targetProfile.UserId = newOwnerId; targetProfile.OnboardingCompleted = true; }

            var targetGami = await db.GamificationStates.FirstOrDefaultAsync(g => g.OwnerUserId == oldOwnerId);
            if (targetGami != null) targetGami.OwnerUserId = newOwnerId;

            var targetAi = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == oldOwnerId);
            if (targetAi != null) targetAi.OwnerUserId = newOwnerId;

            foreach (var x in await db.RoutineSlots.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.RoutineCheckIns.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.MealLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.HydrationLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.FiberChecks.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.WalkLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.WorkoutLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.DailyCheckIns.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.Medications.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.MedicationLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.ComfortNotes.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.PartnerCycleRecords.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.PeriodSignalAlerts.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.Prescriptions.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.DailyDigests.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.XpEvents.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.NotificationEvents.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.ChatMessages.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;
            foreach (var x in await db.CallLogs.Where(r => r.OwnerUserId == oldOwnerId).ToListAsync()) x.OwnerUserId = newOwnerId;

            // Point the CareAdmin partner to HER real account now
            foreach (var admin in await db.Users.Where(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == oldOwnerId).ToListAsync())
                admin.LinkedOwnerUserId = newOwnerId;

            me.Role = AppRoles.User;
            me.LinkedOwnerUserId = null;
            me.PartnerInviteCode = SchemaUpgradeService.GenerateInviteCode(); // Rotate after claim (single-use)
            db.Users.Remove(target);
            await db.SaveChangesAsync();

            return Ok(await BuildAuthResponseAsync(me, newOwnerId));
        }

        // CASE B: Target is a real User (she set up her own account first) -> caller joins as CareAdmin!
        var existingPartner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == target.Id);
        if (existingPartner != null && existingPartner.Id != me.Id)
            return Conflict(new { message = "A partner is already linked to this account. Ask the owner to reset the invite code if needed." });

        me.Role = AppRoles.CareAdmin;
        me.LinkedOwnerUserId = target.Id;
        target.PartnerInviteCode = SchemaUpgradeService.GenerateInviteCode(); // Rotate code so old code can't be reused
        await db.SaveChangesAsync();

        return Ok(await BuildAuthResponseAsync(me, target.Id));
    }

    [HttpPost("onboarding")]
    public async Task<ActionResult<AuthResponse>> CompleteOnboarding([FromBody] CompleteOnboardingRequest req)
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return NotFound();

        // Route any invite-code link directly through our universal resolver!
        if (req.SetupRole == "partner_link")
            return await JoinByInviteCode(new JoinByInviteCodeRequest(req.PartnerInviteCode ?? ""));

        int targetOwnerId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;

        if (req.SetupRole == "partner_create")
        {
            user.Role = AppRoles.CareAdmin;
            var needsSeparateOwner = !user.LinkedOwnerUserId.HasValue || user.LinkedOwnerUserId.Value == user.Id;
            var normalizedHerEmail = req.HerEmail?.Trim().ToLowerInvariant();

            if (needsSeparateOwner)
            {
                var tempCode = SchemaUpgradeService.GenerateInviteCode();
                if (!string.IsNullOrWhiteSpace(normalizedHerEmail))
                {
                    var existingHer = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedHerEmail);
                    if (existingHer != null)
                        return Conflict(new { message = "An account with this email already exists! Ask her to share her 6-character Invite Code instead." });
                }

                var herEmailToUse = !string.IsNullOrWhiteSpace(normalizedHerEmail)
                    ? normalizedHerEmail
                    : $"pending-{tempCode.ToLowerInvariant()}@bloomcare.local";

                var herUser = await provisioning.ProvisionNewUserAsync(
                    string.IsNullOrWhiteSpace(req.HerName) ? "Bloom" : req.HerName.Trim(),
                    herEmailToUse,
                    "google",
                    onboardingCompleted: true,
                    emailVerified: true
                );
                targetOwnerId = herUser.Id;
                user.LinkedOwnerUserId = targetOwnerId;
            }
            else
            {
                targetOwnerId = user.LinkedOwnerUserId!.Value;
                var existingOwner = await db.Users.FindAsync(targetOwnerId);
                if (existingOwner != null)
                {
                    if (!string.IsNullOrWhiteSpace(req.HerName))
                        existingOwner.DisplayName = req.HerName.Trim();
                    if (!string.IsNullOrWhiteSpace(normalizedHerEmail)
                        && normalizedHerEmail != existingOwner.Email
                        && existingOwner.Email.StartsWith("pending-", StringComparison.OrdinalIgnoreCase))
                    {
                        var taken = await db.Users.AnyAsync(u => u.Email.ToLower() == normalizedHerEmail && u.Id != existingOwner.Id);
                        if (!taken) existingOwner.Email = normalizedHerEmail;
                    }
                }
            }
        }

        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == targetOwnerId);
        if (profile == null)
        {
            profile = new UserProfile { UserId = targetOwnerId };
            db.UserProfiles.Add(profile);
        }

        profile.Age = Math.Clamp(req.Age > 0 ? req.Age : 24, 13, 80);
        profile.HeightCm = Math.Clamp(req.HeightCm > 0 ? req.HeightCm : 162, 120, 220);
        profile.MaintenanceMinKg = req.MaintenanceMinKg > 0 ? req.MaintenanceMinKg : 50;
        profile.MaintenanceMaxKg = req.MaintenanceMaxKg > 0 ? req.MaintenanceMaxKg : 52;
        profile.WaterTargetMl = Math.Clamp(req.WaterTargetMl > 0 ? req.WaterTargetMl : 2500, 1200, 4500);
        profile.StepTarget = Math.Clamp(req.StepTarget > 0 ? req.StepTarget : 4500, 1000, 20000);
        profile.ProteinTargetG = Math.Clamp(req.ProteinTargetG > 0 ? req.ProteinTargetG : 55, 25, 150);
        profile.FiberTargetG = Math.Clamp(req.FiberTargetG > 0 ? req.FiberTargetG : 25, 12, 60);
        profile.LivingContext = string.IsNullOrWhiteSpace(req.LivingContext) ? profile.LivingContext : req.LivingContext.Trim();
        profile.GoalSummary = string.IsNullOrWhiteSpace(req.GoalSummary) ? profile.GoalSummary : req.GoalSummary.Trim();
        profile.FoodStaples = req.FoodStaples?.Trim() ?? "";
        profile.DislikesOrAllergies = req.DislikesOrAllergies?.Trim() ?? "";
        profile.HealthFactors = req.HealthFactors?.Trim() ?? "";
        profile.OnboardingCompleted = true;

        if (req.SetupRole == "self" && !string.IsNullOrWhiteSpace(req.HerName))
            user.DisplayName = req.HerName.Trim();

        await db.SaveChangesAsync();
        return Ok(await BuildAuthResponseAsync(user, targetOwnerId));
    }

    private async Task<AuthResponse> BuildAuthResponseAsync(AppUser user, int targetOwnerId)
    {
        var token = authService.CreateToken(user);
        var ownerEntity = await db.Users.FindAsync(targetOwnerId);
        var prof = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == targetOwnerId);

        string? partnerName = null;
        string? partnerAvatar = null;
        string? partnerEmail = null;
        if (user.Role == AppRoles.CareAdmin)
        {
            partnerName = ownerEntity?.DisplayName;
            partnerAvatar = ownerEntity?.AvatarUrl;
            partnerEmail = ownerEntity?.Email;
        }
        else
        {
            var partner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == user.Id);
            partnerName = partner?.DisplayName;
            partnerAvatar = partner?.AvatarUrl;
            partnerEmail = partner?.Email;
        }

        return new AuthResponse(
            token,
            new UserSummaryDto(
                user.Id, user.Email, user.DisplayName, user.Role, targetOwnerId,
                user.AvatarUrl, prof?.OnboardingCompleted ?? true,
                ownerEntity?.PartnerInviteCode ?? user.PartnerInviteCode,
                partnerName, partnerAvatar, partnerEmail
            )
        );
    }
}
