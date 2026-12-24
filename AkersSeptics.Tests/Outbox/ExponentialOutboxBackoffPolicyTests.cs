using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Tests.Outbox;

public class ExponentialOutboxBackoffPolicyTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    public void DelaysDoubleEachAttemptUntilCapped(int attemptCount, int expectedMinutes)
    {
        var policy = new ExponentialOutboxBackoffPolicy
        {
            BaseDelay = TimeSpan.FromMinutes(1),
            MaxDelay = TimeSpan.FromHours(1),
        };
        var now = DateTimeOffset.UtcNow;

        var next = policy.NextAttemptAt(attemptCount, now);

        Assert.Equal(now.AddMinutes(expectedMinutes), next);
    }

    [Fact]
    public void DelayNeverExceedsMaxDelay()
    {
        var policy = new ExponentialOutboxBackoffPolicy
        {
            BaseDelay = TimeSpan.FromMinutes(1),
            MaxDelay = TimeSpan.FromMinutes(5),
        };
        var now = DateTimeOffset.UtcNow;

        var next = policy.NextAttemptAt(10, now);

        Assert.Equal(now.AddMinutes(5), next);
    }

    [Fact]
    public void ThrowsForNonPositiveAttemptCount()
    {
        var policy = new ExponentialOutboxBackoffPolicy();

        Assert.Throws<ArgumentOutOfRangeException>(() => policy.NextAttemptAt(0, DateTimeOffset.UtcNow));
    }
}
