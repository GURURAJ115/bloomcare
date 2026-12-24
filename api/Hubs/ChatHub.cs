using LeanPcos.Api.Data;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LeanPcos.Api.Hubs;

/// <summary>
/// Private per-couple SignalR WebSocket hub for:
///  1) Instant chat messages (saved in PostgreSQL first)
///  2) Peer-to-peer WebRTC voice/video call signaling (ZERO audio/video stored on server!)
/// </summary>
[Authorize]
public class ChatHub(AppDbContext db) : Hub
{
    public static string GroupName(int ownerUserId) => $"couple_{ownerUserId}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User == null)
        {
            Context.Abort();
            return;
        }

        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        if (userId <= 0 || ownerId <= 0)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(ownerId));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.User != null)
        {
            var (_, ownerId, _) = AuthService.GetClaims(Context.User);
            if (ownerId > 0)
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(ownerId));
        }
        await base.OnDisconnectedAsync(exception);
    }

    // --- WebRTC Peer-to-Peer Signaling (broadcast to the other person in the couple room) ---
    // Note: callerName/callerAvatarUrl parameters are kept for wire compatibility with existing clients
    // but intentionally IGNORED — sender identity is always resolved server-side from the authenticated user.
    public async Task SendCallOffer(string callType, string sdpOffer, string callerName, string? callerAvatarUrl)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        if (userId <= 0 || ownerId <= 0) return;

        var sender = await db.Users.FindAsync(userId);
        if (sender == null) return;

        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("IncomingCall", new
        {
            callerUserId = userId,
            callerName = sender.DisplayName,
            callerAvatarUrl = sender.AvatarUrl,
            callType = callType == "video" ? "video" : "voice",
            sdpOffer
        });
    }

    public async Task SendCallAnswer(string sdpAnswer)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        if (userId <= 0 || ownerId <= 0) return;
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("CallAnswered", new
        {
            answerByUserId = userId,
            sdpAnswer
        });
    }

    public async Task SendIceCandidate(string candidateJson)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        if (userId <= 0 || ownerId <= 0) return;
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("IceCandidate", new { candidateJson });
    }

    public async Task EndCall(string reason)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        if (userId <= 0 || ownerId <= 0) return;
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("CallEnded", new
        {
            endedByUserId = userId,
            reason
        });
    }
}
