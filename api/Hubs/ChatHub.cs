using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LeanPcos.Api.Hubs;

/// <summary>
/// Private per-couple SignalR WebSocket hub.
/// Each couple is strictly isolated inside group "couple_{ownerUserId}".
/// All messages are persisted to PostgreSQL via ChatController BEFORE broadcast.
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
}
