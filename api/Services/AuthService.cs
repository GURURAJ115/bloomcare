using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LeanPcos.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace LeanPcos.Api.Services;

public class AuthService(IConfiguration config)
{
    public string CreateToken(AppUser user)
    {
        var key = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
            throw new InvalidOperationException("Jwt:Key is missing or too short.");
        var issuer = config["Jwt:Issuer"] ?? "LeanPcos.Api";
        var audience = config["Jwt:Audience"] ?? "LeanPcos.Web";
        var ownerUserId = user.Role == AppRoles.CareAdmin ? (user.LinkedOwnerUserId ?? user.Id) : user.Id;

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("owner_user_id", ownerUserId.ToString())
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(30),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static (int UserId, int OwnerUserId, string Role) GetClaims(ClaimsPrincipal principal)
    {
        var userIdStr = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "0";
        var ownerStr = principal.FindFirstValue("owner_user_id") ?? userIdStr;
        var role = principal.FindFirstValue(ClaimTypes.Role) ?? AppRoles.User;
        return (int.Parse(userIdStr), int.Parse(ownerStr), role);
    }
}
