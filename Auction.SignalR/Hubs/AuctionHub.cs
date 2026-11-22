using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Auction.Observability;

namespace Auction.SignalR.Hubs;

[Authorize]
public class AuctionHub : Hub
{
    public override Task OnConnectedAsync()
    {
        AuctionTelemetry.SignalRActiveConnections.Add(1);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        AuctionTelemetry.SignalRActiveConnections.Add(-1);
        return base.OnDisconnectedAsync(exception);
    }
    public async Task JoinLotsGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "lots");
    }

    public async Task LeaveLotsGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "lots");
    }

    public async Task JoinLotGroup(string lotId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"lot-{lotId}");
    }

    public async Task LeaveLotGroup(string lotId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"lot-{lotId}");
    }

    public async Task JoinUserGroup(string userId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{userId}");
    }

    public async Task LeaveUserGroup(string userId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user-{userId}");
    }
}