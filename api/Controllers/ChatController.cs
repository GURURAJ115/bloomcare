using LeanPcos.Api.Data;
using LeanPcos.Api.Dtos;
using LeanPcos.Api.Hubs;
using LeanPcos.Api.Models;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ChatController(
    AppDbContext db,
    IHubContext<ChatHub> hub) : ControllerBase
{
    [HttpGet("messages")]
    public async Task<ActionResult<ChatThreadDto>> GetMessages()
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);

        var rows = await db.ChatMessages
            .Where(m => m.OwnerUserId == ownerId)
            .OrderByDescending(m => m.SentAtUtc)
            .Take(100)
            .ToListAsync();
        rows.Reverse();

        var senderIds = rows.Select(r => r.SenderUserId).Distinct().ToList();
        var senders = await db.Users
            .Where(u => senderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.DisplayName, u.AvatarUrl });

        var dtos = rows.Select(m =>
        {
            senders.TryGetValue(m.SenderUserId, out var s);
            return new ChatMessageDto(
                m.Id, m.SenderUserId, s?.DisplayName ?? "Partner", s?.AvatarUrl,
                m.Body, m.IsRead, m.SentAtUtc
            );
        }).ToList();

        var unread = rows.Count(m => m.SenderUserId != userId && !m.IsRead);
        return Ok(new ChatThreadDto(dtos, unread));
    }

    [HttpPost("messages")]
    public async Task<ActionResult<ChatMessageDto>> SendMessage([FromBody] SendChatMessageRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var body = req.Body?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(body))
            return BadRequest(new { message = "Message cannot be empty." });

        var sender = await db.Users.FindAsync(userId);
        var msg = new ChatMessage
        {
            OwnerUserId = ownerId,
            SenderUserId = userId,
            Body = body.Length > 1000 ? body[..1000] : body,
            IsRead = false,
            SentAtUtc = DateTime.UtcNow
        };

        // 1. Always save durably to PostgreSQL / SQLite FIRST!
        db.ChatMessages.Add(msg);
        await db.SaveChangesAsync();

        var dto = new ChatMessageDto(
            msg.Id, msg.SenderUserId, sender?.DisplayName ?? "Partner", sender?.AvatarUrl,
            msg.Body, msg.IsRead, msg.SentAtUtc
        );

        // 2. Broadcast live over SignalR WebSocket to the couple's private room
        await hub.Clients.Group(ChatHub.GroupName(ownerId)).SendAsync("ReceiveMessage", dto);

        return Ok(dto);
    }

    [HttpPost("read")]
    public async Task<IActionResult> MarkRead()
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        var unread = await db.ChatMessages
            .Where(m => m.OwnerUserId == ownerId && m.SenderUserId != userId && !m.IsRead)
            .ToListAsync();

        if (unread.Count > 0)
        {
            foreach (var m in unread) m.IsRead = true;
            await db.SaveChangesAsync();
            await hub.Clients.Group(ChatHub.GroupName(ownerId)).SendAsync("MessagesRead", new { readByUserId = userId });
        }

        return Ok(new { marked = unread.Count });
    }

    // --- Call Logs (ONLY metadata saved — zero audio/video ever stored!) ---
    [HttpGet("calls")]
    public async Task<ActionResult<List<CallLogDto>>> GetCallLogs()
    {
        var (_, ownerId, _) = AuthService.GetClaims(User);
        var logs = await db.CallLogs
            .Where(c => c.OwnerUserId == ownerId)
            .OrderByDescending(c => c.StartedAtUtc)
            .Take(30)
            .ToListAsync();

        var ids = logs.Select(l => l.CallerUserId).Distinct().ToList();
        var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        return Ok(logs.Select(c => new CallLogDto(
            c.Id, c.CallerUserId, names.GetValueOrDefault(c.CallerUserId, "Partner"),
            c.CallType, c.Status, c.DurationSeconds, c.StartedAtUtc
        )).ToList());
    }

    [HttpPost("calls")]
    public async Task<ActionResult<CallLogDto>> LogCall([FromBody] CreateCallLogRequest req)
    {
        var (userId, ownerId, _) = AuthService.GetClaims(User);
        // Security: never trust arbitrary CallerUserId — only allow members of THIS couple's workspace!
        var partnerAdminId = await db.Users
            .Where(u => u.Role == AppRoles.CareAdmin && u.LinkedOwnerUserId == ownerId)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync();
        var allowedCallerIds = new HashSet<int> { userId, ownerId };
        if (partnerAdminId.HasValue) allowedCallerIds.Add(partnerAdminId.Value);

        var callerId = (req.CallerUserId.HasValue && allowedCallerIds.Contains(req.CallerUserId.Value))
            ? req.CallerUserId.Value
            : userId;
        var callType = req.CallType == "video" ? "video" : "voice";
        var status = req.Status is "completed" or "missed" or "declined" or "cancelled" ? req.Status : "completed";
        var duration = Math.Max(0, req.DurationSeconds);

        var entry = new CallLog
        {
            OwnerUserId = ownerId,
            CallerUserId = callerId,
            CallType = callType,
            Status = status,
            DurationSeconds = duration,
            StartedAtUtc = DateTime.UtcNow.AddSeconds(-duration),
            EndedAtUtc = DateTime.UtcNow
        };
        db.CallLogs.Add(entry);
        await db.SaveChangesAsync();

        // Also drop a neat call summary line right inside the couple's chat thread
        var caller = await db.Users.FindAsync(callerId);
        var sender = callerId == userId ? caller : await db.Users.FindAsync(userId);
        var durText = duration >= 60 ? $"{duration / 60}m {duration % 60}s" : $"{duration}s";
        var icon = callType == "video" ? "📹" : "📞";
        var chatBody = status switch
        {
            "completed" => $"{icon} {(callType == "video" ? "Video" : "Voice")} call · {durText}",
            "declined" => $"{icon} Declined {(callType == "video" ? "video" : "voice")} call",
            "missed" => $"{icon} Missed {(callType == "video" ? "video" : "voice")} call",
            _ => $"{icon} Cancelled {(callType == "video" ? "video" : "voice")} call"
        };

        // Security: SenderUserId on the generated chat message is ALWAYS the authenticated user (prevents impersonation)
        var msg = new ChatMessage
        {
            OwnerUserId = ownerId,
            SenderUserId = userId,
            Body = chatBody,
            IsRead = status == "completed",
            SentAtUtc = DateTime.UtcNow
        };
        db.ChatMessages.Add(msg);
        await db.SaveChangesAsync();

        var msgDto = new ChatMessageDto(
            msg.Id, msg.SenderUserId, sender?.DisplayName ?? "Partner", sender?.AvatarUrl,
            msg.Body, msg.IsRead, msg.SentAtUtc
        );
        await hub.Clients.Group(ChatHub.GroupName(ownerId)).SendAsync("ReceiveMessage", msgDto);

        return Ok(new CallLogDto(entry.Id, callerId, caller?.DisplayName ?? "Partner", callType, status, duration, entry.StartedAtUtc));
    }
}
