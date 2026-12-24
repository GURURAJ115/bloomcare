using System.Security.Cryptography;
using Google.Apis.Auth;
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
[Route("api/[controller]")]
public class AuthController(
    AppDbContext db,
    AuthService authService,
    UserProvisioningService provisioning,
    EmailService emailService,
    IWebHostEnvironment env,
    IConfiguration config) : ControllerBase
{
    [HttpGet("config")]
    public ActionResult<AuthConfigDto> GetConfig()
    {
        var clientId = config["Google:ClientId"];
        return Ok(new AuthConfigDto(
            !string.IsNullOrWhiteSpace(clientId),
            string.IsNullOrWhiteSpace(clientId) ? null : clientId,
            emailService.IsDeliveryConfigured()
        ));
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { message = "Incorrect email or password." });

        if (!user.EmailVerified)
            return StatusCode(403, new
            {
                requiresVerification = true,
                email = user.Email,
                message = "Please verify your email with the 6-digit code first."
            });

        return Ok(await BuildAuthResponseAsync(user));
    }

    /// <summary>
    /// Stores email signups strictly in PendingEmailSignups until the 6-digit OTP is verified.
    /// NEVER creates a User row before verification (prevents stuck/unverified accounts blocking re-signup!).
    /// </summary>
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<RegisterResponseDto>> Register([FromBody] RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            return BadRequest(new { message = "Please provide a valid email and a password of at least 6 characters." });

        // Reject ONLY if a VERIFIED account already exists
        var existingUser = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (existingUser != null)
        {
            if (existingUser.EmailVerified)
                return Conflict(new { message = "An account with that email already exists. Please sign in!" });

            // Clean up legacy stale unverified local row from earlier testing so email is unlocked
            if (existingUser.AuthProvider == "local")
            {
                db.Users.Remove(existingUser);
                await db.SaveChangesAsync();
            }
        }

        var code = GenerateSixDigitCode();
        var pending = await db.PendingEmailSignups.FirstOrDefaultAsync(p => p.Email.ToLower() == email);
        if (pending == null)
        {
            pending = new PendingEmailSignup { Email = email };
            db.PendingEmailSignups.Add(pending);
        }

        pending.DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? email.Split('@')[0] : req.DisplayName.Trim();
        pending.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password);
        pending.VerificationCode = code;
        pending.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        pending.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var result = await emailService.SendVerificationCodeAsync(pending.Email, pending.DisplayName, code);
        var message = result.Sent
            ? $"We sent a 6-digit verification code to {pending.Email}. Check your inbox (and spam folder)!"
            : env.IsDevelopment()
                ? $"Email not sent locally ({result.ErrorDetail}) — use the dev preview code below."
                : $"Could not send verification email: {result.ErrorDetail}";

        return Ok(new RegisterResponseDto(true, pending.Email, message, (!result.Sent && env.IsDevelopment()) ? code : null));
    }

    /// <summary>
    /// Verifies the 6-digit OTP and ONLY THEN creates the real verified AppUser & starter profile.
    /// </summary>
    [HttpPost("verify-email")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> VerifyEmail([FromBody] VerifyEmailRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var code = req.Code.Trim();

        // Check PendingEmailSignups first (new zero-pollution flow)
        var pending = await db.PendingEmailSignups.FirstOrDefaultAsync(p => p.Email.ToLower() == email);
        if (pending != null)
        {
            if (pending.VerificationCode != code)
                return BadRequest(new { message = "That 6-digit code doesn't match. Please check and try again." });

            if (pending.ExpiresAtUtc < DateTime.UtcNow)
                return BadRequest(new { message = "That code expired. Tap 'Resend code' to get a fresh one!" });

            // Final safeguard against race condition
            var existingVerified = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
            if (existingVerified != null && existingVerified.EmailVerified)
            {
                db.PendingEmailSignups.Remove(pending);
                await db.SaveChangesAsync();
                return Ok(await BuildAuthResponseAsync(existingVerified));
            }
            if (existingVerified != null && !existingVerified.EmailVerified)
            {
                db.Users.Remove(existingVerified);
                await db.SaveChangesAsync();
            }

            var newUser = await provisioning.ProvisionNewUserAsync(
                pending.DisplayName,
                pending.Email,
                "local",
                pending.PasswordHash,
                onboardingCompleted: false,
                emailVerified: true
            );

            db.PendingEmailSignups.Remove(pending);
            await db.SaveChangesAsync();

            return Ok(await BuildAuthResponseAsync(newUser));
        }

        // Legacy fallback for any older unverified user row
        var legacy = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (legacy == null)
            return NotFound(new { message = "No pending signup found for that email. Please create an account again!" });

        if (legacy.EmailVerified)
            return Ok(await BuildAuthResponseAsync(legacy));

        if (string.IsNullOrWhiteSpace(legacy.EmailVerificationCode) || legacy.EmailVerificationCode != code)
            return BadRequest(new { message = "That 6-digit code doesn't match. Please check and try again." });

        if (legacy.EmailVerificationExpiresAtUtc.HasValue && legacy.EmailVerificationExpiresAtUtc.Value < DateTime.UtcNow)
            return BadRequest(new { message = "That code expired. Tap 'Resend code' to get a fresh one!" });

        legacy.EmailVerified = true;
        legacy.EmailVerificationCode = null;
        legacy.EmailVerificationExpiresAtUtc = null;
        await db.SaveChangesAsync();

        return Ok(await BuildAuthResponseAsync(legacy));
    }

    [HttpPost("resend-code")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<RegisterResponseDto>> ResendCode([FromBody] ResendCodeRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var pending = await db.PendingEmailSignups.FirstOrDefaultAsync(p => p.Email.ToLower() == email);
        if (pending != null)
        {
            var code = GenerateSixDigitCode();
            pending.VerificationCode = code;
            pending.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            pending.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();

            var result = await emailService.SendVerificationCodeAsync(pending.Email, pending.DisplayName, code);
            var message = result.Sent
                ? $"Sent a fresh 6-digit code to {pending.Email}!"
                : env.IsDevelopment()
                    ? $"Email not sent locally ({result.ErrorDetail}) — use the dev preview code below."
                    : $"Could not send verification email: {result.ErrorDetail}";

            return Ok(new RegisterResponseDto(true, pending.Email, message, (!result.Sent && env.IsDevelopment()) ? code : null));
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null) return NotFound(new { message = "No pending signup found. Please click Create Account first!" });
        if (user.EmailVerified) return Ok(new RegisterResponseDto(false, user.Email, "Email is already verified — you can sign in!"));

        var legacyCode = GenerateSixDigitCode();
        user.EmailVerificationCode = legacyCode;
        user.EmailVerificationExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        await db.SaveChangesAsync();

        var legacyRes = await emailService.SendVerificationCodeAsync(user.Email, user.DisplayName, legacyCode);
        var legacyMsg = legacyRes.Sent
            ? $"Sent a fresh 6-digit code to {user.Email}!"
            : env.IsDevelopment()
                ? $"Email not sent locally ({legacyRes.ErrorDetail}) — use the dev preview code below."
                : $"Could not send verification email: {legacyRes.ErrorDetail}";

        return Ok(new RegisterResponseDto(true, user.Email, legacyMsg, (!legacyRes.Sent && env.IsDevelopment()) ? legacyCode : null));
    }

    /// <summary>
    /// Seamless Google Account Sign-Up & Sign-In using verified Google ID Token.
    /// Automatically marks EmailVerified = true and captures name, email & profile photo.
    /// </summary>
    [HttpPost("google")]
    public async Task<ActionResult<AuthResponse>> GoogleSignIn([FromBody] GoogleAuthRequest req)
    {
        var clientId = config["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return BadRequest(new { message = "Google Sign-In is not configured yet on the server." });

        if (string.IsNullOrWhiteSpace(req.IdToken))
            return BadRequest(new { message = "Missing Google ID token." });

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(req.IdToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [clientId]
            });
        }
        catch
        {
            return Unauthorized(new { message = "Google sign-in token could not be verified." });
        }

        var email = payload.Email.Trim().ToLowerInvariant();

        // Clear any abandoned pending email signup if they chose Google instead
        var pending = await db.PendingEmailSignups.FirstOrDefaultAsync(p => p.Email.ToLower() == email);
        if (pending != null) db.PendingEmailSignups.Remove(pending);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null)
        {
            user = await provisioning.ProvisionNewUserAsync(
                payload.Name ?? email.Split('@')[0],
                email,
                "google",
                googleSubjectId: payload.Subject,
                avatarUrl: payload.Picture,
                onboardingCompleted: false,
                emailVerified: true
            );
        }
        else
        {
            // Defense-in-depth: never silently bind a Google identity onto an unverified partner-pre-created placeholder
            if ((user.AuthProvider == "pending_invite" || !user.EmailVerified) && string.IsNullOrWhiteSpace(user.GoogleSubjectId))
                return Conflict(new { message = "This email was pre-entered as an unverified invite placeholder. Please contact support or ask your partner for a 6-character Invite Code instead." });

            user.EmailVerified = true;
            if (string.IsNullOrWhiteSpace(user.GoogleSubjectId))
            {
                user.GoogleSubjectId = payload.Subject;
                user.AuthProvider = "google";
            }
            if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(payload.Picture))
            {
                user.AvatarUrl = payload.Picture;
            }
            await db.SaveChangesAsync();
        }

        return Ok(await BuildAuthResponseAsync(user));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserSummaryDto>> Me()
    {
        var (userId, _, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return Unauthorized();
        return Ok(await BuildUserSummaryAsync(user));
    }

    public async Task<UserSummaryDto> BuildUserSummaryAsync(AppUser user)
    {
        var ownerId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;
        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == ownerId);

        string? linkedName = null;
        string? linkedAvatar = null;
        string? linkedEmail = null;
        string? inviteCode = user.PartnerInviteCode;

        if (user.Role == AppRoles.CareAdmin && user.LinkedOwnerUserId.HasValue)
        {
            var owner = await db.Users.FindAsync(user.LinkedOwnerUserId.Value);
            linkedName = owner?.DisplayName;
            linkedAvatar = owner?.AvatarUrl;
            linkedEmail = owner?.Email;
            inviteCode = owner?.PartnerInviteCode;
        }
        else
        {
            var partner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == user.Id);
            linkedName = partner?.DisplayName;
            linkedAvatar = partner?.AvatarUrl;
            linkedEmail = partner?.Email;
        }

        return new UserSummaryDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role,
            ownerId,
            user.AvatarUrl,
            profile?.OnboardingCompleted ?? true,
            inviteCode,
            linkedName,
            linkedAvatar,
            linkedEmail
        );
    }

    private async Task<AuthResponse> BuildAuthResponseAsync(AppUser user)
    {
        var token = authService.CreateToken(user);
        return new AuthResponse(token, await BuildUserSummaryAsync(user));
    }

    private static string GenerateSixDigitCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
}
