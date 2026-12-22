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
public class MealsController(
    AppDbContext db,
    IPhotoStorageService photoStorage,
    GeminiAnalysisService geminiAnalysis,
    GamificationService gamification) : ControllerBase
{
    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog()
    {
        var items = await db.FoodCatalog.OrderBy(c => c.Category).ThenBy(c => c.Name).ToListAsync();
        return Ok(items);
    }

    [HttpGet("cravings")]
    public async Task<IActionResult> GetCravings()
    {
        var cards = await db.CravingCards.OrderBy(c => c.Id).ToListAsync();
        return Ok(cards);
    }

    [HttpPost("suggest")]
    public async Task<ActionResult<MealSuggestionsResponseDto>> Suggest([FromQuery] string intervalTag = "afternoon")
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        return Ok(await geminiAnalysis.SuggestMealsAsync(ownerId, intervalTag));
    }

    [HttpGet("history")]
    public async Task<ActionResult<List<MealLogDto>>> GetHistory([FromQuery] int days = 7)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var since = DateOnly.FromDateTime(DateTime.Now).AddDays(-Math.Clamp(days, 1, 60));
        var meals = await db.MealLogs
            .Where(m => m.OwnerUserId == ownerId && m.LogDate >= since)
            .OrderByDescending(m => m.LoggedAtUtc)
            .ToListAsync();

        return Ok(meals.Select(ToDto).ToList());
    }

    [HttpPost]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<CreateMealResultDto>> CreateMeal(
        [FromForm] string intervalTag,
        [FromForm] string? description,
        [FromForm] string? selectedFoodsJson,
        [FromForm] bool saladProteinFirst,
        [FromForm] bool fissureFriendlyFiber,
        [FromForm] IFormFile? photo,
        [FromForm] string? logDate)
    {
        var (userId, ownerId, role) = AuthService.GetClaims(User);
        var date = DateOnly.TryParse(logDate, out var parsed) ? parsed : DateOnly.FromDateTime(DateTime.Now);

        var selectedFoods = new List<string>();
        if (!string.IsNullOrWhiteSpace(selectedFoodsJson))
        {
            selectedFoods = System.Text.Json.JsonSerializer.Deserialize<List<string>>(selectedFoodsJson) ?? new();
        }

        string? photoUrl = null;
        byte[]? photoBytes = null;
        string? photoMime = null;
        if (photo != null && photo.Length > 0)
        {
            await using (var ms = new MemoryStream())
            {
                await photo.CopyToAsync(ms);
                photoBytes = ms.ToArray();
            }
            photoMime = string.IsNullOrWhiteSpace(photo.ContentType) ? "image/jpeg" : photo.ContentType;
            photoUrl = await photoStorage.SaveMealPhotoAsync(photo, ownerId);
        }

        var todayWater = await db.HydrationLogs
            .Where(h => h.OwnerUserId == ownerId && h.LogDate == date)
            .SumAsync(h => h.AmountMl);

        var slot = string.IsNullOrWhiteSpace(intervalTag) ? "afternoon" : intervalTag.ToLowerInvariant();
        var est = await geminiAnalysis.AnalyzeMealAsync(
            ownerId,
            date,
            slot,
            description ?? string.Empty,
            selectedFoods,
            saladProteinFirst,
            fissureFriendlyFiber,
            todayWater,
            photoBytes,
            photoMime
        );

        var meal = new MealLog
        {
            OwnerUserId = ownerId,
            LogDate = date,
            IntervalTag = slot,
            Description = description?.Trim() ?? string.Empty,
            SelectedFoodNames = string.Join(", ", selectedFoods),
            PhotoUrl = photoUrl,
            SaladProteinFirst = saladProteinFirst,
            FissureFriendlyFiber = est.FissureFriendly,
            EstimatedProteinG = est.ProteinG,
            EstimatedFiberG = est.FiberG,
            HasHealthyFat = est.HasHealthyFat,
            HighlightNote = est.HighlightNote,
            GentleSuggestion = est.GentleSuggestion,
            PartnerAlertNote = est.PartnerAlertNote,
            AnalysisSource = est.AnalysisSource,
            Source = role == AppRoles.CareAdmin ? "partner_proxy" : "self",
            CreatedByUserId = userId,
            LoggedAtUtc = DateTime.UtcNow
        };

        db.MealLogs.Add(meal);
        await db.SaveChangesAsync();

        var baseXp = photoUrl != null ? 25 : 15;
        if (saladProteinFirst) baseXp += 5;
        var xpAwarded = await gamification.AwardXpAsync(ownerId, date, $"meal_{meal.Id}", "Logged nourishing meal", baseXp, uniquePerDay: false);

        var badge = est.AnalysisSource == "gemini" ? " (Gemini ✨)" : "";
        var toast = photoUrl != null
            ? $"Meal photo saved{badge}! +{xpAwarded} Bloom XP 📸"
            : $"Yum, logged{badge}! +{xpAwarded} Bloom XP ✨";

        return Ok(new CreateMealResultDto(ToDto(meal), xpAwarded, toast));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteMeal(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var meal = await db.MealLogs.FirstOrDefaultAsync(m => m.Id == id && m.OwnerUserId == ownerId);
        if (meal == null) return NotFound();
        db.MealLogs.Remove(meal);
        await db.SaveChangesAsync();
        return NoContent();
    }

    public static MealLogDto ToDto(MealLog m) => new(
        m.Id,
        m.LogDate.ToString("yyyy-MM-dd"),
        m.IntervalTag,
        m.Description,
        m.SelectedFoodNames.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
        m.PhotoUrl,
        m.SaladProteinFirst,
        m.FissureFriendlyFiber,
        m.EstimatedProteinG,
        m.EstimatedFiberG,
        m.HasHealthyFat,
        m.HighlightNote,
        m.GentleSuggestion,
        m.PartnerAlertNote,
        m.AnalysisSource,
        m.Source,
        m.LoggedAtUtc
    );
}
