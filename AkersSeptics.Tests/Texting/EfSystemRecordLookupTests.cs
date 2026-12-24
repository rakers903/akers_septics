using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Scheduling;
using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Texting;

/// <summary>Covers the "system-record sidebar" acceptance criterion in Features/06-two-way-texting-compliance/02-inbox-logging.md.</summary>
public class EfSystemRecordLookupTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetByPhoneAsync_ReturnsMatchingLeadsAndAppointmentsOnly()
    {
        await using var db = CreateContext();
        db.Leads.Add(new Lead { Name = "Jane", Phone = "5551234567", Source = "website-contact-form", ServiceType = LeadServiceType.Repair });
        db.Leads.Add(new Lead { Name = "Other Customer", Phone = "5559999999", Source = "website-contact-form", ServiceType = LeadServiceType.Repair });
        db.Appointments.Add(new Appointment
        {
            ServiceType = SchedulingServiceType.RepairDiagnostic,
            Address = "123 Main St",
            ServiceAreaZip = "20175",
            Name = "Jane",
            Phone = "5551234567",
            Source = "website-scheduler",
            WindowStart = DateTimeOffset.UtcNow,
            WindowEnd = DateTimeOffset.UtcNow.AddHours(1),
        });
        await db.SaveChangesAsync();

        var lookup = new EfSystemRecordLookup(db);
        var summary = await lookup.GetByPhoneAsync("5551234567");

        Assert.Single(summary.Leads);
        Assert.Single(summary.Appointments);
        Assert.Equal("Jane", summary.Leads[0].Name);
    }

    [Fact]
    public async Task GetByPhoneAsync_UnknownPhone_ReturnsEmptyLists()
    {
        await using var db = CreateContext();
        var lookup = new EfSystemRecordLookup(db);

        var summary = await lookup.GetByPhoneAsync("5550000000");

        Assert.Empty(summary.Leads);
        Assert.Empty(summary.Appointments);
    }
}
