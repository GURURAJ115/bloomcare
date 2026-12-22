using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    /// <summary>
    /// Allows CareAdmin to assign or update her real Gmail/email on a pre-created companion account
    /// so she lands straight inside it when she signs in with Google.
    /// </summary>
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

        owner.Email = email;
        owner.EmailVerified = true; // Ready for instant Google Sign-In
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
    /// Guided Couple / Self Onboarding Wizard.
    /// - "self": configures the logged-in user's own companion profile.
    /// - "partner_link": links the logged-in user as CareAdmin to an existing User via Invite Code.
    /// - "partner_create": creates a REAL SEPARATE companion User account for her email (or placeholder + invite code)
    ///   and links the logged-in user as CareAdmin to it!
    /// </summary>
    [HttpPost("onboarding")]
    public async Task<ActionResult<AuthResponse>> CompleteOnboarding([FromBody] CompleteOnboardingRequest req)
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return NotFound();

        int targetOwnerId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;

        if (req.SetupRole == "partner_link")
        {
            var code = req.PartnerInviteCode?.Trim().ToUpperInvariant() ?? "";
            if (string.IsNullOrWhiteSpace(code))
                return BadRequest(new { message = "Please enter her 6-character Partner Invite Code." });

            var owner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.User && u.PartnerInviteCode == code);
            if (owner == null)
                return NotFound(new { message = "Invite code not found. Double-check the code from her Profile screen!" });

            user.Role = AppRoles.CareAdmin;
            user.LinkedOwnerUserId = owner.Id;
            targetOwnerId = owner.Id;
            await db.SaveChangesAsync();
        }
        else
        {
            if (req.SetupRole == "partner_create")
            {
                user.Role = AppRoles.CareAdmin;

                // Ensure we have a REAL SEPARATE AppUser row for her companion account!
                var needsSeparateOwner = !user.LinkedOwnerUserId.HasValue || user.LinkedOwnerUserId.Value == user.Id;
                var normalizedHerEmail = req.HerEmail?.Trim().ToLowerInvariant();

                if (needsSeparateOwner)
                {
                    AppUser? existingHer = null;
                    if (!string.IsNullOrWhiteSpace(normalizedHerEmail))
                    {
                        existingHer = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedHerEmail);
                        if (existingHer != null && existingHer.Id == user.Id)
                            return BadRequest(new { message = "Her email must be different from your own partner email!" });
                    }

                    if (existingHer != null)
                    {
                        targetOwnerId = existingHer.Id;
                    }
                    else
                    {
                        var tempCode = SchemaUpgradeService.GenerateInviteCode();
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
                    }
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
                        if (!string.IsNullOrWhiteSpace(normalizedHerEmail) && normalizedHerEmail != existingOwner.Email)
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
        }

        // Rebuild AuthResponse with fresh role claims in JWT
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

        return Ok(new AuthResponse(
            token,
            new UserSummaryDto(
                user.Id, user.Email, user.DisplayName, user.Role, targetOwnerId,
                user.AvatarUrl, prof?.OnboardingCompleted ?? true,
                ownerEntity?.PartnerInviteCode ?? user.PartnerInviteCode,
                partnerName, partnerAvatar, partnerEmail
            )
        ));
    }
}
