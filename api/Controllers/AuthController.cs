using Google.Apis.Auth;
using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponseDto>> Register([FromBody] RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            return BadRequest(new { message = "Please provide a valid email and a password of at least 6 characters." });

        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
            return Conflict(new { message = "An account with that email already exists. Please sign in!" });

        var user = await provisioning.ProvisionNewUserAsync(
            req.DisplayName,
            email,
            "local",
            BCrypt.Net.BCrypt.HashPassword(req.Password),
            onboardingCompleted: false,
            emailVerified: false
        );

        var code = GenerateSixDigitCode();
        user.EmailVerificationCode = code;
        user.EmailVerificationExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        await db.SaveChangesAsync();

        var sent = await emailService.SendVerificationCodeAsync(user.Email, user.DisplayName, code);
        var message = sent
            ? $"We sent a 6-digit verification code to {user.Email}. Check your inbox (and spam folder)!"
            : env.IsDevelopment()
                ? "Email delivery isn't configured locally — use the dev preview code below."
                : "Email sender isn't configured on the server yet (add RESEND_API_KEY in Render). For instant verified access, please tap Continue with Google!";

        return Ok(new RegisterResponseDto(true, user.Email, message, (!sent && env.IsDevelopment()) ? code : null));
    }

    [HttpPost("verify-email")]
    public async Task<ActionResult<AuthResponse>> VerifyEmail([FromBody] VerifyEmailRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var code = req.Code.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null)
            return NotFound(new { message = "Account not found." });

        if (user.EmailVerified)
            return Ok(await BuildAuthResponseAsync(user));

        if (string.IsNullOrWhiteSpace(user.EmailVerificationCode) || user.EmailVerificationCode != code)
            return BadRequest(new { message = "That 6-digit code doesn't match. Please check and try again." });

        if (user.EmailVerificationExpiresAtUtc.HasValue && user.EmailVerificationExpiresAtUtc.Value < DateTime.UtcNow)
            return BadRequest(new { message = "That code expired. Tap 'Resend code' to get a fresh one!" });

        user.EmailVerified = true;
        user.EmailVerificationCode = null;
        user.EmailVerificationExpiresAtUtc = null;
        await db.SaveChangesAsync();

        return Ok(await BuildAuthResponseAsync(user));
    }

    [HttpPost("resend-code")]
    public async Task<ActionResult<RegisterResponseDto>> ResendCode([FromBody] ResendCodeRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null) return NotFound(new { message = "Account not found." });
        if (user.EmailVerified) return Ok(new RegisterResponseDto(false, user.Email, "Email is already verified — you can sign in!"));

        var code = GenerateSixDigitCode();
        user.EmailVerificationCode = code;
        user.EmailVerificationExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        await db.SaveChangesAsync();

        var sent = await emailService.SendVerificationCodeAsync(user.Email, user.DisplayName, code);
        var message = sent
            ? $"Sent a fresh 6-digit code to {user.Email}!"
            : env.IsDevelopment()
                ? "Email delivery isn't configured locally — use the dev preview code below."
                : "Email sender isn't configured yet (add RESEND_API_KEY in Render). Please use Continue with Google!";

        return Ok(new RegisterResponseDto(true, user.Email, message, (!sent && env.IsDevelopment()) ? code : null));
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
            var dirty = false;
            if (!user.EmailVerified) { user.EmailVerified = true; dirty = true; }
            if (string.IsNullOrWhiteSpace(user.GoogleSubjectId))
            {
                user.GoogleSubjectId = payload.Subject;
                user.AuthProvider = "google";
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(payload.Picture))
            {
                user.AvatarUrl = payload.Picture;
                dirty = true;
            }
            if (dirty) await db.SaveChangesAsync();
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

    private static string GenerateSixDigitCode() => Random.Shared.Next(100000, 999999).ToString();
}
