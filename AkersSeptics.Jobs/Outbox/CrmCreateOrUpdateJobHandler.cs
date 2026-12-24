using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Processes queued scheduling job writes against <see cref="ICrmClient"/>
/// (Features/04-online-scheduling.md). Mirrors <see cref="CrmCreateLeadHandler"/>:
/// a failed/throwing CRM call bubbles up so <see cref="OutboxProcessor"/> owns
/// retry/backoff/manual-review. On success, the returned Markate job ID is
/// written back onto the local appointment record.
/// </summary>
public class CrmCreateOrUpdateJobHandler : IOutboxMessageHandler
{
    public const string Type = SchedulingService.OutboxMessageType;

    private readonly ICrmClient _crmClient;
    private readonly IAppointmentStore _appointmentStore;

    public CrmCreateOrUpdateJobHandler(ICrmClient crmClient, IAppointmentStore appointmentStore)
    {
        _crmClient = crmClient;
        _appointmentStore = appointmentStore;
    }

    public string MessageType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Deserialize<SchedulingOutboxPayload>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unparseable {Type} payload.");

        var result = await _crmClient.CreateOrUpdateJobAsync(payload.Job, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Markate job write failed.");
        }

        var appointment = await _appointmentStore.GetAsync(payload.AppointmentId, cancellationToken);
        if (appointment is not null && !string.IsNullOrEmpty(result.RemoteId))
        {
            appointment.MarkateJobId = result.RemoteId;
            if (appointment.Status == AppointmentStatus.Requested)
            {
                appointment.Status = AppointmentStatus.Confirmed;
            }

            await _appointmentStore.UpdateAsync(appointment, cancellationToken);
        }
    }
}
