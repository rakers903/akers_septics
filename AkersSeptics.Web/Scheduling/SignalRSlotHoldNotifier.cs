using AkersSeptics.Core.Scheduling;
using Microsoft.AspNetCore.SignalR;

namespace AkersSeptics.Web.Scheduling;

/// <summary>
/// <see cref="ISlotHoldNotifier"/> backed by <see cref="SchedulingHub"/>.
/// Lives in AkersSeptics.Web (not Core) because SignalR's hub context is a
/// hosting concern; <c>SchedulingService</c> in Core only depends on the interface.
/// </summary>
public class SignalRSlotHoldNotifier : ISlotHoldNotifier
{
    private readonly IHubContext<SchedulingHub> _hubContext;

    public SignalRSlotHoldNotifier(IHubContext<SchedulingHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifySlotHeldAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(SchedulingHub.GroupName(serviceAreaZip))
            .SendAsync("SlotHeld", windowStart, windowEnd, cancellationToken);

    public Task NotifySlotReleasedAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(SchedulingHub.GroupName(serviceAreaZip))
            .SendAsync("SlotReleased", windowStart, windowEnd, cancellationToken);
}
