using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Tests.Outbox;

namespace AkersSeptics.Tests.Leads;

/// <summary>
/// Covers Feature 03 acceptance criteria: consent is stored with
/// timestamp/IP/source, the lead lands locally immediately, and a Markate
/// write is queued via the outbox rather than performed synchronously.
/// </summary>
public class LeadSubmissionServiceTests
{
    private static (LeadSubmissionService Service, FakeLeadStore Leads, FakeConsentStore Consents, FakeOutboxStore Outbox) CreateService()
    {
        var leads = new FakeLeadStore();
        var consents = new FakeConsentStore();
        var outbox = new FakeOutboxStore();
        var service = new LeadSubmissionService(leads, consents, outbox);
        return (service, leads, consents, outbox);
    }

    private static LeadSubmissionRequest ValidRequest(bool consent = true) => new(
        "Jane Homeowner",
        "(555) 123-4567",
        "jane@example.com",
        "Alarm is sounding",
        LeadServiceType.Repair,
        consent,
        "website-contact-form",
        "203.0.113.5");

    [Fact]
    public async Task ValidSubmission_WritesLeadImmediately()
    {
        var (service, leads, _, _) = CreateService();

        var result = await service.SubmitAsync(ValidRequest());

        Assert.True(result.Success);
        Assert.Single(leads.Leads);
        Assert.Equal("Jane Homeowner", leads.Leads[0].Name);
        Assert.Equal("5551234567", leads.Leads[0].Phone);
        Assert.Equal(LeadConfirmation.Message, result.ConfirmationMessage);
    }

    [Fact]
    public async Task ConsentGiven_StoresConsentWithTimestampIpAndSource()
    {
        var (service, leads, consents, _) = CreateService();

        await service.SubmitAsync(ValidRequest(consent: true));

        Assert.Single(consents.Consents);
        var consent = consents.Consents[0];
        Assert.Equal("5551234567", consent.Phone);
        Assert.Equal("website-contact-form", consent.Source);
        Assert.Equal("203.0.113.5", consent.IpAddress);
        Assert.True(consent.CreatedAt <= DateTimeOffset.UtcNow);
        Assert.Null(consent.RevokedAt);
        Assert.Equal(consent.Id, leads.Leads[0].ConsentId);
    }

    [Fact]
    public async Task ConsentNotGiven_NoConsentRecordStoredAndLeadHasNoConsentId()
    {
        var (service, leads, consents, _) = CreateService();

        await service.SubmitAsync(ValidRequest(consent: false));

        Assert.Empty(consents.Consents);
        Assert.Null(leads.Leads[0].ConsentId);
    }

    [Fact]
    public async Task ValidSubmission_EnqueuesMarkateLeadCreationViaOutbox()
    {
        var (service, leads, _, outbox) = CreateService();

        var result = await service.SubmitAsync(ValidRequest());

        var message = Assert.Single(outbox.Messages);
        Assert.Equal(LeadSubmissionService.OutboxMessageType, message.MessageType);
        Assert.Equal($"lead:{result.LeadId}", message.IdempotencyKey);

        var payload = JsonSerializer.Deserialize<LeadOutboxPayload>(message.Payload);
        Assert.NotNull(payload);
        Assert.Equal(result.LeadId, payload!.LeadId);
        Assert.Equal(leads.Leads[0].Name, payload.Crm.Name);
        Assert.Equal(leads.Leads[0].Phone, payload.Crm.Phone);
    }

    [Theory]
    [InlineData("", "5551234567", "Name is required.")]
    [InlineData("Jane", "123", "A valid phone number is required.")]
    public async Task InvalidSubmission_FailsValidationWithoutWritingAnything(string name, string phone, string expectedError)
    {
        var (service, leads, consents, outbox) = CreateService();
        var request = ValidRequest() with { Name = name, Phone = phone };

        var result = await service.SubmitAsync(request);

        Assert.False(result.Success);
        Assert.Contains(expectedError, result.ValidationErrors);
        Assert.Empty(leads.Leads);
        Assert.Empty(consents.Consents);
        Assert.Empty(outbox.Messages);
    }

    [Fact]
    public async Task InvalidEmail_FailsValidation()
    {
        var (service, _, _, _) = CreateService();
        var request = ValidRequest() with { Email = "not-an-email" };

        var result = await service.SubmitAsync(request);

        Assert.False(result.Success);
        Assert.Contains("Email address is not valid.", result.ValidationErrors);
    }
}
