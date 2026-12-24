using System.Security.Cryptography;
using System.Text;
using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Hubs;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

/// <summary>
/// External cron webhook endpoints (triggered by GitHub Actions / cron-job.org).
/// Uses IST (+05:30) so scheduled medicine times match her real clock even when Render runs in UTC!
/// </summary>
[ApiController]
[Route("api/jobs")]
public class JobsController(
    AppDbContext db,
    ReminderService reminders,
    GeminiAnalysisService geminiAnalysis,
    IHubContext<ChatHub> hub,
    IWebHostEnvironment env,
    IConfiguration config) : ControllerBase
{
    private bool IsAuthorized()
    {
        var expected = config["Jobs:Secret"];
        if (string.IsNullOrWhiteSpace(expected)) return false;
        if (!env.IsDevelopment() && expected == "bloomcare-local-job-secret") return false;
        var actual = Request.Headers["X-Job-Secret"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(actual)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(actual)
        );
    }

    private static DateTime GetIstNow() => DateTime.UtcNow.AddHours(5).AddMinutes(30);

    [HttpPost("run-checks")]
    public async Task<IActionResult> RunReminderChecks()
    {
        if (!IsAuthorized()) return Unauthorized(new { message = "Invalid X-Job-Secret header." });

        var istNow = GetIstNow();
        var today = DateOnly.FromDateTime(istNow);
        var nowTime = TimeOnly.FromDateTime(istNow);
        var owners = await db.Users.Where(u => u.Role == AppRoles.User).ToListAsync();
        int created = 0;
        int chatSent = 0;

        foreach (var owner in owners)
        {
            var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == owner.Id);
            if (profile == null) continue;

            var waterMl = await db.HydrationLogs.Where(h => h.OwnerUserId == owner.Id && h.LogDate == today).SumAsync(h => h.AmountMl);
            var mealsCount = await db.MealLogs.CountAsync(m => m.OwnerUserId == owner.Id && m.LogDate == today);
            var meds = await reminders.GetTodayMedicationsAsync(owner.Id, today, nowTime);
            var alerts = await reminders.BuildPartnerAlertsAsync(owner.Id, today, nowTime, waterMl, profile.WaterTargetMl, mealsCount, meds);

            // 1. Log partner alerts (deduplicated)
            foreach (var a in alerts)
            {
                var dedupeKey = $"{today:yyyyMMdd}_{a.Id}";
                if (await db.NotificationEvents.AnyAsync(n => n.OwnerUserId == owner.Id && n.DedupeKey == dedupeKey))
                    continue;

                db.NotificationEvents.Add(new NotificationEvent
                {
                    OwnerUserId = owner.Id,
                    RecipientRole = "CareAdmin",
                    Category = a.Category,
                    DedupeKey = dedupeKey,
                    Title = a.Title,
                    Body = a.Detail
                });
                created++;
            }

            // 2. Auto-send medicine/topical reminders RIGHT INSIDE the couple's SignalR chat (as her boyfriend!)
            var partner = await db.Users.FirstOrDefaultAsync(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == owner.Id);
            foreach (var m in meds.Where(x => !x.CompletedToday && !x.IsSnoozed))
            {
                var scheduled = TimeOnly.TryParse(m.ScheduledTime, out var t) ? t : new TimeOnly(21, 45);
                var minsPast = (nowTime.ToTimeSpan() - scheduled.ToTimeSpan()).TotalMinutes;

                // Send once when scheduled time arrives (within 0..180 min window so old missed meds don't spam late at night)
                if (minsPast is < 0 or > 180) continue;

                var chatKey = $"chat_med_{today:yyyyMMdd}_{m.Id}";
                if (await db.NotificationEvents.AnyAsync(n => n.OwnerUserId == owner.Id && n.DedupeKey == chatKey))
                    continue;

                var senderId = partner?.Id ?? owner.Id;
                var senderName = partner?.DisplayName ?? "Care Reminder";
                var senderAvatar = partner?.AvatarUrl;
                var verb = m.ItemType == "topical" ? "apply" : "take";
                var instr = string.IsNullOrWhiteSpace(m.Instructions) ? "" : $" ({m.Instructions})";
                var body = $"Hey love, gentle reminder to {verb} your {m.Name}{instr} 💛";

                var chatMsg = new ChatMessage
                {
                    OwnerUserId = owner.Id,
                    SenderUserId = senderId,
                    Body = body.Length > 1000 ? body[..1000] : body,
                    IsRead = false,
                    SentAtUtc = DateTime.UtcNow
                };
                db.ChatMessages.Add(chatMsg);
                db.NotificationEvents.Add(new NotificationEvent
                {
                    OwnerUserId = owner.Id,
                    RecipientRole = "User",
                    Category = "medicine",
                    DedupeKey = chatKey,
                    Title = $"Sent chat reminder: {m.Name}",
                    Body = body
                });
                await db.SaveChangesAsync();

                var dto = new ChatMessageDto(chatMsg.Id, senderId, senderName, senderAvatar, chatMsg.Body, false, chatMsg.SentAtUtc);
                await hub.Clients.Group(ChatHub.GroupName(owner.Id)).SendAsync("ReceiveMessage", dto);
                chatSent++;
            }
        }

        await db.SaveChangesAsync();
        return Ok(new { checkedUsers = owners.Count, newNotificationsLogged = created, chatRemindersSent = chatSent, istTime = istNow.ToString("yyyy-MM-dd HH:mm") });
    }

    [HttpPost("eod-digest")]
    public async Task<IActionResult> RunEndOfDayDigest()
    {
        if (!IsAuthorized()) return Unauthorized(new { message = "Invalid X-Job-Secret header." });

        var today = DateOnly.FromDateTime(GetIstNow());
        var owners = await db.Users.Where(u => u.Role == AppRoles.User).ToListAsync();
        int generated = 0;

        foreach (var owner in owners)
        {
            await geminiAnalysis.GenerateDailyDigestAsync(owner.Id, today);
            generated++;
        }

        return Ok(new { generatedDigests = generated, date = today.ToString("yyyy-MM-dd") });
    }
}
