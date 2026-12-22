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
public class AuthController(AppDbContext db, AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (user == null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { message = "Incorrect email or password." });

        var token = authService.CreateToken(user);
        var ownerId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;
        return Ok(new AuthResponse(token, new UserSummaryDto(user.Id, user.Email, user.DisplayName, user.Role, ownerId)));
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
}
