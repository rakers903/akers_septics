using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Scheduling;
using AkersSeptics.Data;
using AkersSeptics.Jobs.Outbox;
using Microsoft.Extensions.DependencyInjection;

namespace AkersSeptics.Jobs;

/// <summary>
/// Wires the outbox store, backoff policy, manual-review queue, message
/// handlers, the core processor, and the polling hosted service. Call from
/// <c>Program.cs</c> alongside <c>AddMarkateIntegrations</c>.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOutboxProcessing(this IServiceCollection services)
    {
        services.AddScoped<IOutboxStore, EfOutboxStore>();
        services.AddScoped<IManualReviewQueue, EfManualReviewQueue>();
        services.AddSingleton<IOutboxBackoffPolicy, ExponentialOutboxBackoffPolicy>();

        services.AddScoped<IAppointmentStore, EfAppointmentStore>();

        services.AddScoped<IOutboxMessageHandler, CrmUpsertCustomerHandler>();
        services.AddScoped<IOutboxMessageHandler, CrmCreateLeadHandler>();
        services.AddScoped<IOutboxMessageHandler, CrmCreateOrUpdateJobHandler>();
        services.AddScoped<IOutboxMessageHandler, SmsSendHandler>();
        services.AddScoped<IOutboxMessageHandler, CrmLogTextMessageHandler>();

        services.AddScoped<OutboxProcessor>();
        services.AddHostedService<OutboxDispatcherHostedService>();

        return services;
    }
}
