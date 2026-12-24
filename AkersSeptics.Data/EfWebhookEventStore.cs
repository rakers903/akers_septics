using AkersSeptics.Core.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

/// <summary>
/// Relies on the unique (Source, EventId) index in <see cref="AppDbContext"/>
/// to guarantee idempotency even under concurrent delivery/replay: a
/// duplicate insert throws <see cref="DbUpdateException"/>, which is caught
/// and treated as "already processed".
/// </summary>
public class EfWebhookEventStore : IWebhookEventStore
{
    private readonly AppDbContext _db;

    public EfWebhookEventStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task<bool> TryMarkProcessedAsync(string source, string eventId, CancellationToken cancellationToken = default)
    {
        var alreadyProcessed = await _db.WebhookEvents
            .AnyAsync(e => e.Source == source && e.EventId == eventId, cancellationToken);
        if (alreadyProcessed)
        {
            return false;
        }

        _db.WebhookEvents.Add(new WebhookEvent { Source = source, EventId = eventId });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Lost a race against a concurrent/duplicate delivery; the unique index rejected it.
            return false;
        }
    }
}
