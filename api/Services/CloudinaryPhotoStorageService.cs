using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LeanPcos.Api.Services;

/// <summary>
/// Free zero-card cloud photo storage via Cloudinary signed REST upload.
/// Activated when Storage:Provider = "Cloudinary" (or Storage__Provider env var).
/// </summary>
public class CloudinaryPhotoStorageService(
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    ILogger<CloudinaryPhotoStorageService> logger) : IPhotoStorageService
{
    public async Task<string> SaveMealPhotoAsync(IFormFile file, int ownerUserId, CancellationToken ct = default)
    {
        var cloudName = config["Cloudinary:CloudName"];
        var apiKey = config["Cloudinary:ApiKey"];
        var apiSecret = config["Cloudinary:ApiSecret"];

        if (string.IsNullOrWhiteSpace(cloudName) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(apiSecret))
            throw new InvalidOperationException("Cloudinary credentials missing. Set Cloudinary__CloudName, Cloudinary__ApiKey, and Cloudinary__ApiSecret.");

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var folder = $"bloomcare/user_{ownerUserId}";
        var toSign = $"folder={folder}&timestamp={timestamp}{apiSecret}";
        var sigBytes = SHA1.HashData(Encoding.UTF8.GetBytes(toSign));
        var signature = Convert.ToHexString(sigBytes).ToLowerInvariant();

        using var form = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType);

        form.Add(fileContent, "file", string.IsNullOrWhiteSpace(file.FileName) ? "meal.jpg" : file.FileName);
        form.Add(new StringContent(apiKey), "api_key");
        form.Add(new StringContent(timestamp), "timestamp");
        form.Add(new StringContent(folder), "folder");
        form.Add(new StringContent(signature), "signature");

        var client = httpClientFactory.CreateClient("cloudinary");
        var res = await client.PostAsync($"https://api.cloudinary.com/v1_1/{Uri.EscapeDataString(cloudName)}/image/upload", form, ct);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync(ct);
            logger.LogError("Cloudinary upload failed ({Status}): {Body}", res.StatusCode, body);
            throw new InvalidOperationException($"Cloud image upload failed ({(int)res.StatusCode}).");
        }

        using var jsonStream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(jsonStream, cancellationToken: ct);
        if (doc.RootElement.TryGetProperty("secure_url", out var urlProp))
            return urlProp.GetString() ?? throw new InvalidOperationException("Cloudinary returned empty URL.");

        throw new InvalidOperationException("Cloudinary response missing secure_url.");
    }
}
