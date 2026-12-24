namespace AkersSeptics.Core.Texting;

/// <summary>
/// Real-time broadcast of new text messages to connected staff inbox
/// clients, backed by SignalR in AkersSeptics.Web (<c>TextingHub</c>) —
/// mirrors <c>ISlotHoldNotifier</c> from Features/04-online-scheduling.md's
/// scheduling hub. Kept as an interface here so <see cref="TextingService"/>
/// stays testable without a live hub connection.
/// </summary>
public interface ITextMessageNotifier
{
    Task NotifyMessageAsync(TextThread thread, TextMessage message, CancellationToken cancellationToken = default);

    Task NotifyThreadUpdatedAsync(TextThread thread, CancellationToken cancellationToken = default);
}
