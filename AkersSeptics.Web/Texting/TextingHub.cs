using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// Broadcasts new text messages/thread updates to every connected staff
/// inbox client (Features/06-two-way-texting-compliance/02-inbox-logging.md),
/// mirroring <c>SchedulingHub</c>'s pattern from Features/04. Restricted to
/// authenticated staff — unlike <c>SchedulingHub</c>, this carries real
/// customer conversation content, not just anonymous slot-hold signals.
/// </summary>
[Authorize(Policy = StaffAuthorization.AnyStaffPolicy)]
public class TextingHub : Hub
{
    public const string GroupName = "staff-inbox";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName);
        await base.OnDisconnectedAsync(exception);
    }
}
