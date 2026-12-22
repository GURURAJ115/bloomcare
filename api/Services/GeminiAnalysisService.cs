using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Services;

/// <summary>
/// Server-side BYOK Gemini integration with strict quota guardrails,
/// encrypted key storage, multimodal meal photo analysis, nightly dual digest,
/// and seamless fallback to the built-in NutritionEstimatorService.
/// </summary>
public class GeminiAnalysisService(
    AppDbContext db,
    IHttpClientFactory httpClientFactory,
    KeyProtectionService keyProtection,
    NutritionEstimatorService fallbackEstimator,
    ReminderService reminders,
    ILogger<GeminiAnalysisService> logger)
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    private sealed class GeminiMealJson
    {
        [JsonPropertyName("proteinG")] public double ProteinG { get; set; }
        [JsonPropertyName("fiberG")] public double FiberG { get; set; }
        [JsonPropertyName("hasHealthyFat")] public bool HasHealthyFat { get; set; }
        [JsonPropertyName("fissureFriendly")] public bool FissureFriendly { get; set; }
        [JsonPropertyName("highlightNote")] public string HighlightNote { get; set; } = "";
        [JsonPropertyName("gentleSuggestion")] public string GentleSuggestion { get; set; } = "";
        [JsonPropertyName("partnerAlertNote")] public string? PartnerAlertNote { get; set; }
    }

    private sealed class GeminiDigestJson
    {
        [JsonPropertyName("summaryForHer")] public string SummaryForHer { get; set; } = "";
        [JsonPropertyName("summaryForPartner")] public string SummaryForPartner { get; set; } = "";
    }

    public async Task<UserAiConfig> GetOrCreateConfigAsync(int ownerUserId)
    {
        var cfg = await db.UserAiConfigs.FirstOrDefaultAsync(a => a.OwnerUserId == ownerUserId);
        if (cfg == null)
        {
            cfg = new UserAiConfig { OwnerUserId = ownerUserId, Provider = "gemini", ModelName = "gemini-3.5-flash-lite", DailyCallLimit = 25 };
            db.UserAiConfigs.Add(cfg);
            await db.SaveChangesAsync();
        }
        return cfg;
    }

    public async Task<TestAiKeyResultDto> TestConnectionAsync(int ownerUserId, string? plainKeyOverride, string? modelOverride)
    {
        var cfg = await GetOrCreateConfigAsync(ownerUserId);
        var key = !string.IsNullOrWhiteSpace(plainKeyOverride) ? plainKeyOverride.Trim() : keyProtection.TryUnprotect(cfg.EncryptedApiKey);
        var model = !string.IsNullOrWhiteSpace(modelOverride) ? modelOverride.Trim() : cfg.ModelName;

        if (string.IsNullOrWhiteSpace(key))
            return new TestAiKeyResultDto(false, "No Gemini API key provided or saved yet.", 0);

        var sw = Stopwatch.StartNew();
        try
        {
            var payload = new
            {
                contents = new[] { new { parts = new object[] { new { text = "Reply with only: OK" } } } }
            };

            var client = httpClientFactory.CreateClient("gemini");
            var res = await client.PostAsJsonAsync($"{BaseUrl}/{model}:generateContent?key={Uri.EscapeDataString(key)}", payload);
            sw.Stop();

            if (!res.IsSuccessStatusCode)
            {
                var err = await res.Content.ReadAsStringAsync();
                var shortErr = err.Length > 180 ? err[..180] : err;
                cfg.LastTestedAtUtc = DateTime.UtcNow;
                cfg.LastTestStatus = $"Failed ({(int)res.StatusCode})";
                await db.SaveChangesAsync();
                return new TestAiKeyResultDto(false, $"Gemini returned {(int)res.StatusCode}: {shortErr}", sw.ElapsedMilliseconds);
            }

            cfg.LastTestedAtUtc = DateTime.UtcNow;
            cfg.LastTestStatus = $"Connected ({sw.ElapsedMilliseconds} ms)";
            await db.SaveChangesAsync();
            return new TestAiKeyResultDto(true, $"Connected to {model} successfully!", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogWarning(ex, "Gemini test connection failed");
            return new TestAiKeyResultDto(false, $"Connection error: {ex.Message}", sw.ElapsedMilliseconds);
        }
    }

    public async Task<NutritionEstimateResult> AnalyzeMealAsync(
        int ownerUserId,
        DateOnly date,
        string intervalTag,
        string description,
        IEnumerable<string> selectedFoodNames,
        bool saladProteinFirst,
        bool fissureFiberChecked,
        int todayWaterMlSoFar,
        byte[]? photoBytes,
        string? photoMimeType)
    {
        var fallback = await fallbackEstimator.EstimateMealAsync(
            description, selectedFoodNames, saladProteinFirst, fissureFiberChecked, intervalTag, todayWaterMlSoFar);

        var cfg = await GetOrCreateConfigAsync(ownerUserId);
        ResetDailyCounterIfNeeded(cfg, date);

        if (!cfg.IsEnabled || string.IsNullOrWhiteSpace(cfg.EncryptedApiKey) || cfg.CallsToday >= cfg.DailyCallLimit)
            return fallback;

        var key = keyProtection.TryUnprotect(cfg.EncryptedApiKey);
        if (string.IsNullOrWhiteSpace(key))
            return fallback;

        try
        {
            var prompt = $$"""
                You are a warm, non-judgmental nutrition assistant for a 24yo woman with Lean PCOS (50–52 kg maintenance goal, NOT weight loss!) living in an Indian PG accommodation, managing an anal fissure (needs steady hydration & soft soluble fiber).
                Never mention calorie deficits, diet shaming, or losing weight.

                Meal interval: {{intervalTag}}
                User description: {{(string.IsNullOrWhiteSpace(description) ? "(photo only)" : description)}}
                Quick-selected staples: {{string.Join(", ", selectedFoodNames)}}
                Checked Salad & Protein First: {{saladProteinFirst}}
                Checked Fissure-Friendly Fiber: {{fissureFiberChecked}}
                Water logged so far today: {{todayWaterMlSoFar}} ml

                Return STRICT JSON matching this schema:
                {
                  "proteinG": number,
                  "fiberG": number,
                  "hasHealthyFat": boolean,
                  "fissureFriendly": boolean,
                  "highlightNote": "1 short warm sentence celebrating what's good in this meal",
                  "gentleSuggestion": "1 short zero-guilt suggestion if protein/fiber/water is light",
                  "partnerAlertNote": "short caring tip for her boyfriend if something key was missed, or null"
                }
                """;

            var parts = new List<object> { new { text = prompt } };
            if (photoBytes != null && photoBytes.Length > 0)
            {
                parts.Add(new
                {
                    inline_data = new
                    {
                        mime_type = string.IsNullOrWhiteSpace(photoMimeType) ? "image/jpeg" : photoMimeType,
                        data = Convert.ToBase64String(photoBytes)
                    }
                });
            }

            var payload = new
            {
                contents = new[] { new { parts } },
                generationConfig = new { responseMimeType = "application/json", temperature = 0.35 }
            };

            var client = httpClientFactory.CreateClient("gemini");
            var res = await client.PostAsJsonAsync($"{BaseUrl}/{cfg.ModelName}:generateContent?key={Uri.EscapeDataString(key)}", payload);
            if (!res.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini meal analysis returned {Status}; falling back to catalog.", res.StatusCode);
                return fallback;
            }

            cfg.CallsToday += 1;
            await db.SaveChangesAsync();

            var rawText = await ExtractGeminiTextAsync(res);
            if (string.IsNullOrWhiteSpace(rawText)) return fallback;

            var parsed = JsonSerializer.Deserialize<GeminiMealJson>(rawText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed == null) return fallback;

            return new NutritionEstimateResult(
                Math.Round(Math.Clamp(parsed.ProteinG, 0, 120), 1),
                Math.Round(Math.Clamp(parsed.FiberG, 0, 50), 1),
                parsed.HasHealthyFat || fallback.HasHealthyFat,
                parsed.FissureFriendly || fallback.FissureFriendly,
                string.IsNullOrWhiteSpace(parsed.HighlightNote) ? fallback.HighlightNote : parsed.HighlightNote.Trim(),
                string.IsNullOrWhiteSpace(parsed.GentleSuggestion) ? fallback.GentleSuggestion : parsed.GentleSuggestion.Trim(),
                string.IsNullOrWhiteSpace(parsed.PartnerAlertNote) ? null : parsed.PartnerAlertNote.Trim(),
                "gemini"
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gemini meal analysis error; falling back to catalog.");
            return fallback;
        }
    }

    public async Task<DailyDigestDto> GenerateDailyDigestAsync(int ownerUserId, DateOnly date)
    {
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == ownerUserId);
        var meals = await db.MealLogs.Where(m => m.OwnerUserId == ownerUserId && m.LogDate == date).ToListAsync();
        var waterMl = await db.HydrationLogs.Where(h => h.OwnerUserId == ownerUserId && h.LogDate == date).SumAsync(h => h.AmountMl);
        var steps = await db.WalkLogs.Where(w => w.OwnerUserId == ownerUserId && w.LogDate == date).SumAsync(w => w.Steps);
        var workoutDone = await db.WorkoutLogs.AnyAsync(w => w.OwnerUserId == ownerUserId && w.LogDate == date);
        var checkIn = await db.DailyCheckIns.FirstOrDefaultAsync(c => c.OwnerUserId == ownerUserId && c.LogDate == date);
        var meds = await reminders.GetTodayMedicationsAsync(ownerUserId, date, TimeOnly.FromDateTime(DateTime.Now));

        double protein = Math.Round(meals.Sum(m => m.EstimatedProteinG), 1);
        double fiber = Math.Round(meals.Sum(m => m.EstimatedFiberG), 1);
        int medsDone = meds.Count(m => m.CompletedToday);
        int medsTotal = meds.Count;

        // Rule-engine fallback summaries (always warm & actionable)
        var herSummary = meals.Count > 0
            ? $"You logged {meals.Count} meal(s) today (~{protein}g protein, ~{fiber}g fiber) and {(waterMl / 1000.0):0.0}L of water! {(waterMl >= 2000 ? "Amazing hydration glow!" : "A cozy glass of water tonight helps your tummy stay happy.")} {(workoutDone ? "And you even moved gently — proud of you!" : "Rest counts too — your body loves steadiness.")}"
            : $"Gentle day! Even a tiny check-in counts. Tomorrow let's start easy with water + soaked badam at 8 AM and a calm breakfast.";

        var partnerGaps = new List<string>();
        if (protein < 35) partnerGaps.Add($"protein looks light (~{protein}g)");
        if (fiber < 15) partnerGaps.Add($"soft fiber is low (~{fiber}g — papaya/guava/flaxseed idea)");
        if (waterMl < 1800) partnerGaps.Add($"water is {waterMl}ml/{profile.WaterTargetMl}ml");
        if (medsDone < medsTotal) partnerGaps.Add($"{medsTotal - medsDone} med/care item(s) still open");
        if (checkIn != null) partnerGaps.Add($"she logged mood '{checkIn.Mood}'");

        var partnerSummary = partnerGaps.Count > 0
            ? $"Daily care note ({date:MMM d}): {string.Join("; ", partnerGaps)}. A soft, warm message tonight goes a long way!"
            : $"Wonderful day ({date:MMM d})! Meals, hydration ({waterMl}ml), and care items stayed steady. Send her a sweet 'proud of you' note!";

        string generatedBy = "rule_engine";

        var cfg = await GetOrCreateConfigAsync(ownerUserId);
        ResetDailyCounterIfNeeded(cfg, date);
        if (cfg.IsEnabled && !string.IsNullOrWhiteSpace(cfg.EncryptedApiKey) && cfg.CallsToday < cfg.DailyCallLimit)
        {
            var key = keyProtection.TryUnprotect(cfg.EncryptedApiKey);
            if (!string.IsNullOrWhiteSpace(key))
            {
                try
                {
                    var prompt = $$"""
                        Generate a warm, supportive end-of-day recap for a 24yo woman with Lean PCOS (maintaining 50–52 kg, zero diet-shaming, managing an anal fissure) AND a separate practical caring summary for her boyfriend.

                        Date: {{date:yyyy-MM-dd}}
                        Period Mode Active: {{profile.PeriodModeActive}}
                        Meals logged: {{meals.Count}} ({{string.Join(" | ", meals.Select(m => $"{m.IntervalTag}: {m.Description} {string.Join(',', m.SelectedFoodNames)}"))}})
                        Protein: {{protein}}g / {{profile.ProteinTargetG}}g
                        Fiber: {{fiber}}g / {{profile.FiberTargetG}}g
                        Water: {{waterMl}} ml / {{profile.WaterTargetMl}} ml
                        Steps: {{steps}} / {{profile.StepTarget}}
                        Workout done: {{workoutDone}}
                        Meds/care completed: {{medsDone}} / {{medsTotal}}
                        Mood check-in: {{(checkIn == null ? "none" : $"{checkIn.Mood}, energy {checkIn.EnergyLevel}/5, fissure comfort {checkIn.FissureComfort}/5, tags: {checkIn.PhysicalTags}")}}

                        Return STRICT JSON:
                        {
                          "summaryForHer": "2-3 warm encouraging sentences, zero guilt, 1 gentle win for tomorrow",
                          "summaryForPartner": "2-3 concise practical sentences noting anything missed (water/protein/fiber/meds) and a sweet way he can support her tonight"
                        }
                        """;

                    var payload = new
                    {
                        contents = new[] { new { parts = new object[] { new { text = prompt } } } },
                        generationConfig = new { responseMimeType = "application/json", temperature = 0.5 }
                    };

                    var client = httpClientFactory.CreateClient("gemini");
                    var res = await client.PostAsJsonAsync($"{BaseUrl}/{cfg.ModelName}:generateContent?key={Uri.EscapeDataString(key)}", payload);
                    if (res.IsSuccessStatusCode)
                    {
                        cfg.CallsToday += 1;
                        var raw = await ExtractGeminiTextAsync(res);
                        var parsed = string.IsNullOrWhiteSpace(raw) ? null : JsonSerializer.Deserialize<GeminiDigestJson>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        if (parsed != null && !string.IsNullOrWhiteSpace(parsed.SummaryForHer))
                        {
                            herSummary = parsed.SummaryForHer.Trim();
                            partnerSummary = string.IsNullOrWhiteSpace(parsed.SummaryForPartner) ? partnerSummary : parsed.SummaryForPartner.Trim();
                            generatedBy = "gemini";
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Gemini EOD digest failed; using rule engine summary.");
                }
            }
        }

        var existing = await db.DailyDigests.FirstOrDefaultAsync(d => d.OwnerUserId == ownerUserId && d.DigestDate == date);
        if (existing == null)
        {
            existing = new DailyDigest { OwnerUserId = ownerUserId, DigestDate = date };
            db.DailyDigests.Add(existing);
        }

        existing.SummaryForHer = herSummary;
        existing.SummaryForPartner = partnerSummary;
        existing.GeneratedBy = generatedBy;
        existing.ProteinG = protein;
        existing.FiberG = fiber;
        existing.WaterMl = waterMl;
        existing.Steps = steps;
        existing.MedsCompleted = medsDone;
        existing.MedsTotal = medsTotal;
        existing.GeneratedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return ToDto(existing);
    }

    public static DailyDigestDto ToDto(DailyDigest d) => new(
        d.DigestDate.ToString("yyyy-MM-dd"),
        d.SummaryForHer,
        d.SummaryForPartner,
        d.GeneratedBy,
        d.ProteinG,
        d.FiberG,
        d.WaterMl,
        d.Steps,
        d.MedsCompleted,
        d.MedsTotal,
        d.GeneratedAtUtc
    );

    private static void ResetDailyCounterIfNeeded(UserAiConfig cfg, DateOnly today)
    {
        if (cfg.CallsCountDate != today)
        {
            cfg.CallsToday = 0;
            cfg.CallsCountDate = today;
        }
    }

    private static async Task<string?> ExtractGeminiTextAsync(HttpResponseMessage res)
    {
        using var stream = await res.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
            return null;
        var parts = candidates[0].GetProperty("content").GetProperty("parts");
        return parts.GetArrayLength() > 0 ? parts[0].GetProperty("text").GetString() : null;
    }
}
