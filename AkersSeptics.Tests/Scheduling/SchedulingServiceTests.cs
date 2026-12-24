using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Scheduling;
using AkersSeptics.Tests.Leads;
using AkersSeptics.Tests.Outbox;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Tests.Scheduling;

/// <summary>
/// Covers Feature 04 acceptance criteria: slot holds prevent double-booking,
/// bookings land locally immediately with a Markate job write queued via
/// the outbox, service-area validation, and held-slot conflict handling.
/// </summary>
public class SchedulingServiceTests
{
    private static (SchedulingService Service, FakeSlotHoldStore Holds, FakeSlotHoldNotifier Notifier, FakeAppointmentStore Appointments, FakeConsentStore Consents, FakeOutboxStore Outbox, FakeServiceAreaValidator ServiceArea)
        CreateService()
    {
        var holds = new FakeSlotHoldStore();
        var notifier = new FakeSlotHoldNotifier();
        var appointments = new FakeAppointmentStore();
        var consents = new FakeConsentStore();
        var outbox = new FakeOutboxStore();
        var serviceArea = new FakeServiceAreaValidator();
        var siteOptions = Options.Create(new SiteOptions { BaseUrl = "https://akersseptics.com" });

        var service = new SchedulingService(holds, notifier, appointments, consents, outbox, serviceArea, siteOptions);
        return (service, holds, notifier, appointments, consents, outbox, serviceArea);
    }

    private static DateTimeOffset Window(int daysFromNow, int hour) =>
        new(DateTime.UtcNow.Date.AddDays(daysFromNow).AddHours(hour), TimeSpan.Zero);

    [Fact]
    public async Task HoldSlotAsync_NoConflict_ReturnsSuccessAndNotifiesHeld()
    {
        var (service, holds, notifier, _, _, _, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);

        var result = await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-1"));

        Assert.True(result.Success);
        Assert.Single(holds.Holds);
        Assert.Single(notifier.Held);
    }

    [Fact]
    public async Task HoldSlotAsync_ConflictingHold_ReturnsConflict()
    {
        var (service, _, _, _, _, _, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);

        await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-1"));
        var second = await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-2"));

        Assert.False(second.Success);
        Assert.NotNull(second.Error);
    }

    [Fact]
    public async Task BookAsync_ValidHeldSlot_WritesAppointmentAndQueuesOutboxJob()
    {
        var (service, _, _, appointments, _, outbox, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);
        var hold = await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-1"));

        var result = await service.BookAsync(new BookingRequest(
            hold.HoldId,
            SchedulingServiceType.RepairDiagnostic,
            false,
            "Alarm sounding",
            "123 Main St",
            "20175",
            null,
            start,
            end,
            "Jane Homeowner",
            "5551234567",
            "jane@example.com",
            false,
            "website-scheduler",
            "203.0.113.5"));

        Assert.True(result.Success);
        Assert.Single(appointments.Appointments);
        Assert.Equal(BookingConfirmation.Message, result.ConfirmationMessage);
        Assert.Contains(outbox.Messages, m => m.MessageType == SchedulingService.OutboxMessageType);
    }

    [Fact]
    public async Task BookAsync_ReleasesHoldOnSuccess()
    {
        var (service, holds, _, _, _, _, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);
        var hold = await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-1"));

        await service.BookAsync(new BookingRequest(
            hold.HoldId, SchedulingServiceType.RepairDiagnostic, false, null, "123 Main St", "20175",
            null, start, end, "Jane Homeowner", "5551234567", null, false, "website-scheduler", "203.0.113.5"));

        Assert.True(holds.Holds.Single().Released);
    }

    [Fact]
    public async Task BookAsync_ExpiredHold_FailsValidation()
    {
        var (service, holds, _, appointments, _, _, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);
        var hold = await service.HoldSlotAsync(new SlotHoldRequest("20175", start, end, "session-1"));
        holds.Holds.Single().ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);

        var result = await service.BookAsync(new BookingRequest(
            hold.HoldId, SchedulingServiceType.RepairDiagnostic, false, null, "123 Main St", "20175",
            null, start, end, "Jane Homeowner", "5551234567", null, false, "website-scheduler", "203.0.113.5"));

        Assert.False(result.Success);
        Assert.Empty(appointments.Appointments);
    }

    [Fact]
    public async Task BookAsync_OutsideServiceArea_FailsValidation()
    {
        var (service, _, _, appointments, _, _, serviceArea) = CreateService();
        serviceArea.AllowAll = false;
        serviceArea.AllowedZips.Add("20175");
        var start = Window(1, 8);
        var end = Window(1, 10);

        var result = await service.BookAsync(new BookingRequest(
            null, SchedulingServiceType.RepairDiagnostic, false, null, "123 Main St", "99999",
            null, start, end, "Jane Homeowner", "5551234567", null, false, "website-scheduler", "203.0.113.5"));

        Assert.False(result.Success);
        Assert.Contains("Sorry, that address is outside our current service area.", result.ValidationErrors);
        Assert.Empty(appointments.Appointments);
    }

    [Fact]
    public async Task BookAsync_ConsentGiven_StoresConsentAndQueuesConfirmationSms()
    {
        var (service, _, _, appointments, consents, outbox, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);

        await service.BookAsync(new BookingRequest(
            null, SchedulingServiceType.RepairDiagnostic, false, null, "123 Main St", "20175",
            null, start, end, "Jane Homeowner", "5551234567", null, true, "website-scheduler", "203.0.113.5"));

        Assert.Single(consents.Consents);
        Assert.Equal(consents.Consents[0].Id, appointments.Appointments[0].ConsentId);
        Assert.Contains(outbox.Messages, m => m.MessageType == SchedulingService.SmsSendMessageType);
    }

    [Fact]
    public async Task CancelAsync_ValidToken_MarksCancelledAndQueuesOutboxUpdate()
    {
        var (service, _, _, appointments, _, outbox, _) = CreateService();
        var start = Window(1, 8);
        var end = Window(1, 10);
        await service.BookAsync(new BookingRequest(
            null, SchedulingServiceType.RepairDiagnostic, false, null, "123 Main St", "20175",
            null, start, end, "Jane Homeowner", "5551234567", null, false, "website-scheduler", "203.0.113.5"));

        var appointment = appointments.Appointments[0];
        outbox.Messages.Clear();

        var cancelled = await service.CancelAsync(appointment.ManageToken);

        Assert.True(cancelled);
        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.Contains(outbox.Messages, m => m.MessageType == SchedulingService.OutboxMessageType);
    }

    [Fact]
    public async Task CancelAsync_UnknownToken_ReturnsFalse()
    {
        var (service, _, _, _, _, _, _) = CreateService();

        var cancelled = await service.CancelAsync("unknown-token");

        Assert.False(cancelled);
    }
}
