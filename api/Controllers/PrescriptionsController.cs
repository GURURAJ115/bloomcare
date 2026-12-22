using System.Text.Json;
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
public class PrescriptionsController(
    AppDbContext db,
    IPhotoStorageService photoStorage,
    GeminiAnalysisService geminiAnalysis) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PrescriptionDto>>> GetAll()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var items = await db.Prescriptions
            .Where(p => p.OwnerUserId == ownerId)
            .OrderByDescending(p => p.PrescriptionDate)
            .ThenByDescending(p => p.CreatedAtUtc)
            .ToListAsync();

        return Ok(items.Select(ToDto).ToList());
    }

    [HttpPost]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<PrescriptionDto>> Create(
        [FromForm] string doctorName,
        [FromForm] string? prescriptionDate,
        [FromForm] string? notes,
        [FromForm] IFormFile? file)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var date = DateOnly.TryParse(prescriptionDate, out var d) ? d : DateOnly.FromDateTime(DateTime.Now);

        string? fileUrl = null;
        byte[]? bytes = null;
        string? mime = null;
        if (file != null && file.Length > 0)
        {
            await using (var ms = new MemoryStream())
            {
                await file.CopyToAsync(ms);
                bytes = ms.ToArray();
            }
            mime = string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType;
            fileUrl = await photoStorage.SaveMealPhotoAsync(file, ownerId);
        }

        var (dietaryAdvice, extractedMeds, source) = await geminiAnalysis.AnalyzePrescriptionAsync(
            ownerId, notes ?? "", bytes, mime);

        var rec = new PrescriptionRecord
        {
            OwnerUserId = ownerId,
            UploadedByUserId = userId,
            DoctorName = string.IsNullOrWhiteSpace(doctorName) ? "Doctor Visit" : doctorName.Trim(),
            PrescriptionDate = date,
            FileUrl = fileUrl,
            Notes = notes?.Trim() ?? "",
            DietaryAdvice = dietaryAdvice,
            ExtractedMedsJson = JsonSerializer.Serialize(extractedMeds),
            AnalysisSource = source,
            MedsImported = false
        };

        db.Prescriptions.Add(rec);
        await db.SaveChangesAsync();
        return Ok(ToDto(rec));
    }

    /// <summary>
    /// Human-confirmed import: copies draft medicines extracted from a prescription into active reminders.
    /// </summary>
    [HttpPost("{id:int}/confirm-meds")]
    public async Task<IActionResult> ConfirmMeds(int id)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var rec = await db.Prescriptions.FirstOrDefaultAsync(p => p.Id == id && p.OwnerUserId == ownerId);
        if (rec == null) return NotFound();

        var drafts = JsonSerializer.Deserialize<List<ExtractedMedDraftDto>>(
            rec.ExtractedMedsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();

        int added = 0;
        foreach (var m in drafts)
        {
            if (string.IsNullOrWhiteSpace(m.Name)) continue;
            db.Medications.Add(new MedicationItem
            {
                OwnerUserId = ownerId,
                CreatedByUserId = userId,
                Name = m.Name.Trim(),
                ItemType = m.ItemType == "topical" ? "topical" : "oral",
                TimeWindow = string.IsNullOrWhiteSpace(m.TimeWindow) ? "night" : m.TimeWindow.ToLowerInvariant(),
                ScheduledTime = string.IsNullOrWhiteSpace(m.ScheduledTime) ? "21:30" : m.ScheduledTime,
                Instructions = string.IsNullOrWhiteSpace(m.Instructions) ? $"From {rec.DoctorName}" : m.Instructions.Trim(),
                GraceMinutesBeforePartnerAlert = 25,
                IsActive = true
            });
            added++;
        }

        rec.MedsImported = true;
        await db.SaveChangesAsync();
        return Ok(new { added, message = $"Added {added} confirmed item(s) to daily reminders!" });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var rec = await db.Prescriptions.FirstOrDefaultAsync(p => p.Id == id && p.OwnerUserId == ownerId);
        if (rec == null) return NotFound();
        db.Prescriptions.Remove(rec);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static PrescriptionDto ToDto(PrescriptionRecord p)
    {
        var meds = JsonSerializer.Deserialize<List<ExtractedMedDraftDto>>(
            p.ExtractedMedsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        return new PrescriptionDto(
            p.Id, p.DoctorName, p.PrescriptionDate.ToString("yyyy-MM-dd"),
            p.FileUrl, p.Notes, p.DietaryAdvice, meds, p.AnalysisSource, p.MedsImported, p.CreatedAtUtc
        );
    }
}
