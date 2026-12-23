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
public class ChatHub : Hub
{
    public static string GroupName(int ownerUserId) => $"couple_{ownerUserId}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User != null)
        {
            var (_, ownerId, _) = AuthService.GetClaims(Context.User);
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(ownerId));
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.User != null)
        {
            var (_, ownerId, _) = AuthService.GetClaims(Context.User);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(ownerId));
        }
        await base.OnDisconnectedAsync(exception);
    }

    // --- WebRTC Peer-to-Peer Signaling (broadcast to the other person in the couple room) ---
    public async Task SendCallOffer(string callType, string sdpOffer, string callerName, string? callerAvatarUrl)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("IncomingCall", new
        {
            callerUserId = userId,
            callerName,
            callerAvatarUrl,
            callType = callType == "video" ? "video" : "voice",
            sdpOffer
        });
    }

    public async Task SendCallAnswer(string sdpAnswer)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("CallAnswered", new
        {
            answerByUserId = userId,
            sdpAnswer
        });
    }

    public async Task SendIceCandidate(string candidateJson)
    {
        if (Context.User == null) return;
        var (_, ownerId, _) = AuthService.GetClaims(Context.User);
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("IceCandidate", new { candidateJson });
    }

    public async Task EndCall(string reason)
    {
        if (Context.User == null) return;
        var (userId, ownerId, _) = AuthService.GetClaims(Context.User);
        await Clients.OthersInGroup(GroupName(ownerId)).SendAsync("CallEnded", new
        {
            endedByUserId = userId,
            reason
        });
    }
}
