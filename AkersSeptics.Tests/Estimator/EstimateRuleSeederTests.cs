using AkersSeptics.Core.Estimator;
using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Estimator;

/// <summary>
/// Confirms the starter seed data covers every repair type and that
/// re-seeding is idempotent (never overwrites owner edits), per
/// Features/05 sub-feature 01.
/// </summary>
public class EstimateRuleSeederTests
{
    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task SeedAsync_SeedsOneActiveRulePerRepairType()
    {
        using var db = CreateDb();

        await EstimateRuleSeeder.SeedAsync(db);

        foreach (var repairType in Enum.GetValues<RepairType>())
        {
            var rule = await db.EstimateRules.FirstOrDefaultAsync(r => r.RepairType == repairType);
            Assert.NotNull(rule);
            Assert.True(rule!.IsActive);
            Assert.True(rule.BaseHigh - rule.BaseLow >= 0);
            Assert.True(rule.MinimumSpread > 0);
        }
    }

    [Fact]
    public async Task SeedAsync_CalledTwice_DoesNotDuplicateOrOverwriteRules()
    {
        using var db = CreateDb();

        await EstimateRuleSeeder.SeedAsync(db);
        var firstRuleId = (await db.EstimateRules.FirstAsync(r => r.RepairType == RepairType.Pump)).Id;

        // Simulate an owner edit between the two seed calls.
        var pumpRule = await db.EstimateRules.FirstAsync(r => r.RepairType == RepairType.Pump);
        pumpRule.BaseLow = 999m;
        await db.SaveChangesAsync();

        await EstimateRuleSeeder.SeedAsync(db);

        var pumpRules = await db.EstimateRules.Where(r => r.RepairType == RepairType.Pump).ToListAsync();
        Assert.Single(pumpRules);
        Assert.Equal(firstRuleId, pumpRules[0].Id);
        Assert.Equal(999m, pumpRules[0].BaseLow);
    }
}
