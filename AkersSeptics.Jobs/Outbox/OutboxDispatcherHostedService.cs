using AkersSeptics.Core.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Polls the outbox on a fixed interval and runs due messages through
/// <see cref="OutboxProcessor"/>. A scoped service provider is created per
/// tick because <c>AppDbContext</c>/EF-backed stores are scoped, while this
/// hosted service itself is a singleton.
/// </summary>
public class OutboxDispatcherHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxDispatcherHostedService> _logger;

    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(15);

    public OutboxDispatcherHostedService(IServiceScopeFactory scopeFactory, ILogger<OutboxDispatcherHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();
                await processor.ProcessBatchAsync(cancellationToken: stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Outbox dispatcher tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
