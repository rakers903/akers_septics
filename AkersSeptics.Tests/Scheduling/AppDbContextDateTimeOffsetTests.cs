using AkersSeptics.Core.Scheduling;
using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Scheduling;

/// <summary>
/// Regression coverage for the real "clicking a slot breaks and asks to
/// reload" bug reported after the Zoho timezone fix went live: Npgsql's
/// "timestamp with time zone" column type throws
/// <c>ArgumentException</c> ("only offset 0 (UTC) is supported") for any
/// DateTimeOffset whose Offset isn't exactly zero. Once
/// <c>ZohoCrmClient.GetAvailabilityAsync</c> started returning real
/// business-offset times (e.g. -06:00) instead of the old UTC-mistagged
/// ones, <see cref="SlotHold.WindowStart"/>/<see cref="SlotHold.WindowEnd"/>
/// carried that non-zero offset straight into <c>EfSlotHoldStore.AddAsync</c>
/// and crashed. <see cref="AppDbContext.OnModelCreating"/> now applies a
/// model-wide value converter that normalizes every DateTimeOffset column
/// to UTC before it reaches the provider — this proves that conversion
/// actually runs for a real scheduling entity.
/// </summary>
public class AppDbContextDateTimeOffsetTests
{
    [Fact]
    public async Task SlotHold_NonUtcOffsetWindow_IsNormalizedToUtcByTheModelConverter()
    {
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var centralOffset = new TimeSpan(-6, 0, 0);
        var localStart = new DateTimeOffset(2026, 6, 1, 9, 0, 0, centralOffset);
        var localEnd = new DateTimeOffset(2026, 6, 1, 10, 30, 0, centralOffset);
        Guid holdId;

        await using (var db = new AppDbContext(options))
        {
            var hold = new SlotHold
            {
                ServiceAreaZip = "12345",
                WindowStart = localStart,
                WindowEnd = localEnd,
                HolderSessionId = "session-1",
                ExpiresAt = localStart,
            };

            db.SlotHolds.Add(hold);
            await db.SaveChangesAsync();
            holdId = hold.Id;
        }

        // Fresh context instance against the same named in-memory database,
        // so this reads back whatever the converter actually persisted
        // rather than the in-process object the test just constructed.
        await using var readDb = new AppDbContext(options);
        var reloaded = await readDb.SlotHolds.SingleAsync(h => h.Id == holdId);

        Assert.Equal(TimeSpan.Zero, reloaded.WindowStart.Offset);
        Assert.Equal(TimeSpan.Zero, reloaded.WindowEnd.Offset);
        Assert.Equal(localStart.ToUniversalTime(), reloaded.WindowStart);
        Assert.Equal(localEnd.ToUniversalTime(), reloaded.WindowEnd);
    }
}
