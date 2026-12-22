using Microsoft.AspNetCore.DataProtection;

namespace LeanPcos.Api.Services;

/// <summary>
/// Encrypts user-supplied Gemini API keys at rest using ASP.NET Core Data Protection.
/// Plain keys are never exposed back to the frontend.
/// </summary>
public class KeyProtectionService(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("BloomCare.ByokAiKey.v1");

    public string Protect(string plainKey) => _protector.Protect(plainKey.Trim());

    public string? TryUnprotect(string? encryptedKey)
    {
        if (string.IsNullOrWhiteSpace(encryptedKey)) return null;
        try
        {
            return _protector.Unprotect(encryptedKey);
        }
        catch
        {
            return null;
        }
    }

    public static string MaskKey(string plainKey)
    {
        var trimmed = plainKey.Trim();
        if (trimmed.Length <= 8) return "****";
        return $"{trimmed[..4]}...{trimmed[^4..]}";
    }
}
