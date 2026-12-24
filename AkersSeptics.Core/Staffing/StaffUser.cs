namespace AkersSeptics.Core.Staffing;

/// <summary>
/// Role-based access tiers for the staff-only texting inbox
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md) and, per
/// project_start_revised.md's "Staff inbox permissions" edge case, any other
/// internal staff tooling built later (e.g. the manual-review queue UI,
/// Features/10/07). Ordered loosely by increasing privilege; `Dispatch` can
/// read/reply/assign/resolve, `Office`/`Owner` additionally manage
/// assignment across staff.
/// </summary>
public enum StaffRole
{
    Dispatch,
    Office,
    Owner,
}

/// <summary>
/// A staff (internal, non-customer) login. Seeded from configuration at
/// startup (see <c>StaffUserSeeder</c> in AkersSeptics.Web) rather than a
/// public registration flow, since this is an internal tool, not a
/// customer-facing account system (project_start_revised.md's "No
/// customer/account portal in v1" non-goal is unrelated to this — this is
/// staff, not customer, auth).
/// </summary>
public class StaffUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Username { get; set; }

    public required string PasswordHash { get; set; }

    public required string DisplayName { get; set; }

    public required StaffRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
