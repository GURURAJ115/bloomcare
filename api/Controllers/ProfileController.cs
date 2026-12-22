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
    /// Returns a fresh JWT + updated UserSummary (so role/linkedOwnerUserId updates immediately!).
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
                // Boyfriend sets up her details inside his existing workspace
                user.Role = AppRoles.CareAdmin;
                if (!user.LinkedOwnerUserId.HasValue)
                {
                    user.LinkedOwnerUserId = user.Id;
                }
                targetOwnerId = user.LinkedOwnerUserId.Value;
                if (!string.IsNullOrWhiteSpace(req.HerName))
                {
                    var ownerUser = await db.Users.FindAsync(targetOwnerId);
                    if (ownerUser != null && ownerUser.Id != user.Id)
                    {
                        ownerUser.DisplayName = req.HerName.Trim();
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
        if (user.Role == AppRoles.CareAdmin)
        {
            partnerName = ownerEntity?.DisplayName;
            partnerAvatar = ownerEntity?.AvatarUrl;
        }
        else
        {
            var partner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == user.Id);
            partnerName = partner?.DisplayName;
            partnerAvatar = partner?.AvatarUrl;
        }

        return Ok(new AuthResponse(
            token,
            new UserSummaryDto(
                user.Id, user.Email, user.DisplayName, user.Role, targetOwnerId,
                user.AvatarUrl, prof?.OnboardingCompleted ?? true,
                ownerEntity?.PartnerInviteCode ?? user.PartnerInviteCode,
                partnerName, partnerAvatar
            )
        ));
    }
}
