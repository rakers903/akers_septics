using AkersSeptics.Core.Texting;
using Microsoft.AspNetCore.SignalR;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// <see cref="ITextMessageNotifier"/> backed by <see cref="TextingHub"/>.
/// Lives in AkersSeptics.Web (not Core) because SignalR's hub context is a
/// hosting concern, same reasoning as <c>SignalRSlotHoldNotifier</c>.
/// </summary>
public class SignalRTextMessageNotifier : ITextMessageNotifier
{
    private readonly IHubContext<TextingHub> _hubContext;

    public SignalRTextMessageNotifier(IHubContext<TextingHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyMessageAsync(TextThread thread, TextMessage message, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(TextingHub.GroupName)
            .SendAsync("MessageReceived", thread.Id, message.Id, cancellationToken);

    public Task NotifyThreadUpdatedAsync(TextThread thread, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(TextingHub.GroupName)
            .SendAsync("ThreadUpdated", thread.Id, cancellationToken);
}
