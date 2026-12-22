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
    IConfiguration config) : ControllerBase
{
    [HttpGet("config")]
    public ActionResult<AuthConfigDto> GetConfig()
    {
        var clientId = config["Google:ClientId"];
        return Ok(new AuthConfigDto(!string.IsNullOrWhiteSpace(clientId), string.IsNullOrWhiteSpace(clientId) ? null : clientId));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { message = "Incorrect email or password." });

        return Ok(ToAuthResponse(user));
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            return BadRequest(new { message = "Please provide a valid email and a password of at least 6 characters." });

        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
            return Conflict(new { message = "An account with that email already exists. Please sign in!" });

        var user = await provisioning.ProvisionNewUserAsync(
            req.DisplayName,
            email,
            "local",
            BCrypt.Net.BCrypt.HashPassword(req.Password)
        );

        return Ok(ToAuthResponse(user));
    }

    /// <summary>
    /// Seamless Google Account Sign-Up & Sign-In using verified Google ID Token.
    /// Automatically creates a starter PCOS profile using just name & email on first login.
    /// </summary>
    [HttpPost("google")]
    public async Task<ActionResult<AuthResponse>> GoogleSignIn([FromBody] GoogleAuthRequest req)
    {
        var clientId = config["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return BadRequest(new { message = "Google Sign-In is not configured yet on the server. Set Google:ClientId in appsettings or environment variables." });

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
                googleSubjectId: payload.Subject
            );
        }
        else if (string.IsNullOrWhiteSpace(user.GoogleSubjectId))
        {
            user.GoogleSubjectId = payload.Subject;
            user.AuthProvider = "google";
            await db.SaveChangesAsync();
        }

        return Ok(ToAuthResponse(user));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserSummaryDto>> Me()
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var user = await db.Users.FindAsync(userId);
        if (user == null) return Unauthorized();
        return Ok(new UserSummaryDto(user.Id, user.Email, user.DisplayName, user.Role, ownerId));
    }

    private AuthResponse ToAuthResponse(AppUser user)
    {
        var token = authService.CreateToken(user);
        var ownerId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;
        return new AuthResponse(token, new UserSummaryDto(user.Id, user.Email, user.DisplayName, user.Role, ownerId));
    }
}
