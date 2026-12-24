using AkersSeptics.Core.Staffing;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// Seeds staff logins from the `StaffUsers` configuration section at
/// startup, mirroring <c>EstimateRuleSeeder</c>'s "seed if missing" pattern.
/// There is no public staff registration endpoint — accounts are owner-
/// managed via configuration/user-secrets, not self-service.
/// </summary>
public static class StaffUserSeeder
{
    public static async Task SeedAsync(IStaffUserStore store, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var entries = configuration.GetSection("StaffUsers").Get<List<StaffUserSeedEntry>>() ?? [];

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Username) || string.IsNullOrWhiteSpace(entry.Password))
            {
                continue;
            }

            var existing = await store.FindByUsernameAsync(entry.Username, cancellationToken);
            if (existing is not null)
            {
                continue;
            }

            if (!Enum.TryParse<StaffRole>(entry.Role, ignoreCase: true, out var role))
            {
                role = StaffRole.Dispatch;
            }

            await store.AddAsync(new StaffUser
            {
                Username = entry.Username,
                PasswordHash = PasswordHasher.Hash(entry.Password),
                DisplayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Username : entry.DisplayName,
                Role = role,
            }, cancellationToken);
        }
    }

    private sealed class StaffUserSeedEntry
    {
        public string? Username { get; set; }

        public string? Password { get; set; }

        public string? DisplayName { get; set; }

        public string? Role { get; set; }
    }
}
