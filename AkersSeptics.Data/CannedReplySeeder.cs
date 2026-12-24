using AkersSeptics.Core.Texting;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

/// <summary>
/// Seeds a few starter canned replies for the staff texting inbox
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md). Idempotent
/// (only inserts when no canned reply exists with the same name yet), same
/// pattern as <see cref="EstimateRuleSeeder"/> — owner-editable afterward via
/// direct database access until a dedicated admin CRUD UI exists (out of
/// scope for this sub-feature).
/// </summary>
public static class CannedReplySeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        foreach (var (name, body) in BuildSeedReplies())
        {
            var exists = await db.CannedReplies.AnyAsync(r => r.Name == name, cancellationToken);
            if (!exists)
            {
                db.CannedReplies.Add(new CannedReply { Name = name, Body = body });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static IEnumerable<(string Name, string Body)> BuildSeedReplies()
    {
        yield return ("On our way", "Thanks for the heads up — we're on our way and will text when we're close.");
        yield return ("Need more info", "Could you send a photo or describe what you're seeing/hearing? That helps us prep the right parts.");
        yield return ("After-hours ack", "We got your message after hours and will follow up during business hours. For an active emergency, please call us directly.");
        yield return ("Scheduling follow-up", "You can pick a time that works for you here: https://akersseptics.com/schedule");
    }
}
