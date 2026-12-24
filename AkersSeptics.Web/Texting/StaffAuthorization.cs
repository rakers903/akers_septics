using AkersSeptics.Core.Staffing;
using Microsoft.AspNetCore.Authorization;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// Role-based access policies for staff-only tooling (the texting inbox
/// here; project_start_revised.md's "Staff inbox permissions" edge case
/// also expects this pattern reused by the manual-review queue UI,
/// Features/10/07). <see cref="AnyStaffPolicy"/> covers all three
/// <see cref="StaffRole"/> values; narrower policies restrict to
/// office/owner for assignment-across-staff actions.
/// </summary>
public static class StaffAuthorization
{
    public const string AnyStaffPolicy = "AnyStaff";
    public const string OfficeOrOwnerPolicy = "OfficeOrOwner";

    public const string RoleClaimType = "akers:staff-role";

    public static void AddStaffAuthorizationPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(AnyStaffPolicy, policy => policy
            .RequireAuthenticatedUser()
            .RequireClaim(RoleClaimType, nameof(StaffRole.Dispatch), nameof(StaffRole.Office), nameof(StaffRole.Owner)));

        options.AddPolicy(OfficeOrOwnerPolicy, policy => policy
            .RequireAuthenticatedUser()
            .RequireClaim(RoleClaimType, nameof(StaffRole.Office), nameof(StaffRole.Owner)));
    }
}
