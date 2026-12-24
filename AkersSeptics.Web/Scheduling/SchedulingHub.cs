using Microsoft.AspNetCore.SignalR;

namespace AkersSeptics.Web.Scheduling;

/// <summary>
/// Broadcasts slot-hold/slot-release events to every connected scheduling
/// client so a time window disappears from other in-flight sessions the
/// instant someone holds it (Features/04-online-scheduling.md). Clients
/// join a group per ZIP so updates for one service area don't fan out to
/// browsers looking at a different area.
/// </summary>
public class SchedulingHub : Hub
{
    public Task JoinServiceArea(string serviceAreaZip) =>
        Groups.AddToGroupAsync(Context.ConnectionId, GroupName(serviceAreaZip));

    public Task LeaveServiceArea(string serviceAreaZip) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(serviceAreaZip));

    public static string GroupName(string serviceAreaZip) => $"schedule:{serviceAreaZip}";
}
