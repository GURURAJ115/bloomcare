using LeanPcos.Api.Data;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

public record NutritionEstimateResult(
    double ProteinG,
    double FiberG,
    bool HasHealthyFat,
    bool FissureFriendly,
    string HighlightNote,
    string GentleSuggestion,
    string? PartnerAlertNote,
    string AnalysisSource
);

/// <summary>
/// Built-in rule & Indian PG catalog nutrition estimator.
/// Works seamlessly even when no Gemini API key is configured.
/// Phase 2 wraps/enriches this with GeminiAnalysisService when a key is active.
/// </summary>
public class NutritionEstimatorService(AppDbContext db)
{
    public async Task<NutritionEstimateResult> EstimateMealAsync(
        string description,
        IEnumerable<string> selectedFoodNames,
        bool saladProteinFirst,
        bool fissureFiberChecked,
        string intervalTag,
        int todayWaterMlSoFar)
    {
        var catalog = await db.FoodCatalog.ToListAsync();
        var matched = new List<FoodCatalogItem>();
        var selectedSet = new HashSet<string>(selectedFoodNames.Where(s => !string.IsNullOrWhiteSpace(s)), StringComparer.OrdinalIgnoreCase);

        foreach (var item in catalog)
        {
            if (selectedSet.Contains(item.Name))
            {
                matched.Add(item);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(description))
            {
                var descLower = description.ToLowerInvariant();
                var keywords = item.Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (keywords.Any(k => descLower.Contains(k.ToLowerInvariant())))
                {
                    matched.Add(item);
                }
            }
        }

        // Remove duplicates by Id
        matched = matched.DistinctBy(m => m.Id).ToList();

        double protein = matched.Sum(m => m.ProteinG);
        double fiber = matched.Sum(m => m.FiberG);
        bool hasHealthyFat = matched.Any(m => m.HealthyFat);
        bool hasFissureFriendly = fissureFiberChecked || matched.Any(m => m.FissureFriendly && m.FiberG >= 2.0);
        bool hasDryTrigger = matched.Any(m => m.Category == "craving" && !m.FissureFriendly);

        // Reasonable fallback floor if user typed a free-text meal not in catalog
        if (matched.Count == 0 && !string.IsNullOrWhiteSpace(description))
        {
            protein = intervalTag is "afternoon" or "night" ? 8.0 : 5.0;
            fiber = fissureFiberChecked ? 4.0 : 2.0;
        }

        if (fissureFiberChecked && fiber < 3.0) fiber += 2.5;

        // Build warm, zero-shaming highlight & gentle suggestion
        string highlight;
        if (saladProteinFirst && protein >= 10)
            highlight = $"Awesome! Salad & protein first (~{Math.Round(protein)}g protein, ~{Math.Round(fiber, 1)}g fiber).";
        else if (hasHealthyFat && hasFissureFriendly)
            highlight = $"Nourishing combo with healthy fats & gentle fiber (~{Math.Round(protein)}g protein, ~{Math.Round(fiber, 1)}g fiber).";
        else if (matched.Count > 0)
            highlight = $"Logged ~{Math.Round(protein)}g protein & ~{Math.Round(fiber, 1)}g fiber — steady fuel matters!";
        else
            highlight = "Meal logged! Every check-in helps keep your energy steady.";

        var suggestions = new List<string>();
        string? partnerNote = null;

        if (intervalTag is "morning" or "afternoon" or "night" && protein < 8)
        {
            suggestions.Add("Protein looks a bit light — adding 1 boiled egg, thicker sambar, or seeds later will help steady energy.");
            partnerNote = $"{Cap(intervalTag)} meal looks light on protein (~{Math.Round(protein)}g). Gentle idea: remind her about eggs/seeds next slot.";
        }

        if (!hasFissureFriendly && fiber < 3.0)
        {
            suggestions.Add("Pair today with juicy soluble fiber (papaya, guava, salad, or flaxseed) for easy tummy & fissure comfort.");
            partnerNote ??= $"Fiber is light so far in this {intervalTag} meal — ripe papaya/guava or flaxseed would be great today.";
        }

        if (hasDryTrigger && todayWaterMlSoFar < 1200)
        {
            suggestions.Add("Enjoy your snack guilt-free! Sip an extra glass of water alongside crunchy/dry foods.");
            partnerNote ??= "She enjoyed a crunchy snack — a gentle water reminder helps with fissure comfort.";
        }

        if (intervalTag == "afternoon" && !saladProteinFirst)
        {
            suggestions.Add("Tip for next lunch: try salad → protein → chapati/rice for calmer afternoon energy.");
        }

        var gentleSuggestion = suggestions.Count > 0
            ? string.Join(" ", suggestions.Take(2))
            : "Beautifully balanced — keep sipping water comfortably through the day!";

        return new NutritionEstimateResult(
            Math.Round(protein, 1),
            Math.Round(fiber, 1),
            hasHealthyFat,
            hasFissureFriendly,
            highlight,
            gentleSuggestion,
            partnerNote,
            "catalog_rule"
        );
    }

    private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];
}
