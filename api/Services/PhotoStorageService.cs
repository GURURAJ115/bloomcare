namespace LeanPcos.Api.Services;

public interface IPhotoStorageService
{
    Task<string> SaveMealPhotoAsync(IFormFile file, int ownerUserId, CancellationToken ct = default);
}

/// <summary>
/// Phase 1 local disk storage. Phase 3 swaps this implementation to Cloudflare R2 / Cloudinary.
/// </summary>
public class LocalPhotoStorageService(IWebHostEnvironment env) : IPhotoStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".webp" };

    public async Task<string> SaveMealPhotoAsync(IFormFile file, int ownerUserId, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            ext = ".jpg";

        var folder = Path.Combine(env.ContentRootPath, "uploads", $"user_{ownerUserId}");
        Directory.CreateDirectory(folder);

        var fileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream, ct);

        return $"/uploads/user_{ownerUserId}/{fileName}";
    }
}
