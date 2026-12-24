using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Leads;

/// <summary>
/// Covers Features/docs/zoho-credential-retrofit-roadmap.md Step 1's "real,
/// visible effect" requirement for the <c>/webhooks/zoho</c> handler: a lead
/// synced to Zoho CRM can be found back by its remote ID, and an inbound
/// webhook delivery updates that same local record's status.
/// </summary>
public class EfLeadStoreTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task MarkSyncedToCrm_SetsRemoteIdAndStatus()
    {
        await using var db = CreateContext();
        var store = new EfLeadStore(db);
        var lead = new AkersSeptics.Core.Leads.Lead { Name = "Jane Homeowner", Phone = "5551234567", Source = "website-contact-form", ServiceType = AkersSeptics.Core.Leads.LeadServiceType.Repair };
        await store.AddAsync(lead);

        await store.MarkSyncedToCrmAsync(lead.Id, "7555497000000817002");

        var reloaded = await store.FindByIdAsync(lead.Id);
        Assert.NotNull(reloaded);
        Assert.Equal("7555497000000817002", reloaded!.MarkateLeadId);
        Assert.Equal(AkersSeptics.Core.Leads.LeadStatus.SyncedToCrm, reloaded.Status);
    }

    [Fact]
    public async Task FindByMarkateLeadId_LocatesLeadForInboundWebhook()
    {
        await using var db = CreateContext();
        var store = new EfLeadStore(db);
        var lead = new AkersSeptics.Core.Leads.Lead { Name = "Jane Homeowner", Phone = "5551234567", Source = "website-contact-form", ServiceType = AkersSeptics.Core.Leads.LeadServiceType.Repair };
        await store.AddAsync(lead);
        await store.MarkSyncedToCrmAsync(lead.Id, "7555497000000817002");

        var found = await store.FindByMarkateLeadIdAsync("7555497000000817002");

        Assert.NotNull(found);
        Assert.Equal(lead.Id, found!.Id);
    }

    [Fact]
    public async Task MarkUpdatedViaWebhook_SetsStatusAndTimestamp()
    {
        await using var db = CreateContext();
        var store = new EfLeadStore(db);
        var lead = new AkersSeptics.Core.Leads.Lead { Name = "Jane Homeowner", Phone = "5551234567", Source = "website-contact-form", ServiceType = AkersSeptics.Core.Leads.LeadServiceType.Repair };
        await store.AddAsync(lead);
        await store.MarkSyncedToCrmAsync(lead.Id, "7555497000000817002");

        await store.MarkUpdatedViaWebhookAsync(lead.Id);

        var reloaded = await store.FindByIdAsync(lead.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(AkersSeptics.Core.Leads.LeadStatus.UpdatedViaWebhook, reloaded!.Status);
        Assert.NotNull(reloaded.LastCrmSyncAt);
    }

    [Fact]
    public async Task FindByMarkateLeadId_ReturnsNullWhenNoLeadMatches()
    {
        await using var db = CreateContext();
        var store = new EfLeadStore(db);

        var found = await store.FindByMarkateLeadIdAsync("no-such-id");

        Assert.Null(found);
    }
}
