namespace AkersSeptics.Core.Outbox;

/// <summary>Computes the next retry time for a failed outbox message.</summary>
public interface IOutboxBackoffPolicy
{
    DateTimeOffset NextAttemptAt(int attemptCountAfterThisFailure, DateTimeOffset now);
}

/// <summary>
/// Exponential backoff with a cap, e.g. attempt 1 -> 1 min, 2 -> 2 min,
/// 3 -> 4 min, 4 -> 8 min, capped at <see cref="MaxDelay"/>.
/// </summary>
public sealed class ExponentialOutboxBackoffPolicy : IOutboxBackoffPolicy
{
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromHours(1);

    public DateTimeOffset NextAttemptAt(int attemptCountAfterThisFailure, DateTimeOffset now)
    {
        if (attemptCountAfterThisFailure < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attemptCountAfterThisFailure));
        }

        var exponent = attemptCountAfterThisFailure - 1;
        // Cap the exponent so Math.Pow/TimeSpan math never overflows for pathological attempt counts.
        var cappedExponent = Math.Min(exponent, 30);
        var multiplier = Math.Pow(2, cappedExponent);
        var delayMs = Math.Min(BaseDelay.TotalMilliseconds * multiplier, MaxDelay.TotalMilliseconds);

        return now.AddMilliseconds(delayMs);
    }
}
