using System.Security.Claims;
using AkersSeptics.Core.Staffing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// Staff login/logout for the texting inbox and other internal staff tools
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md's "role-based
/// access" criterion). Cookie auth, not the customer-facing site's anonymous
/// browsing — there is no public registration endpoint; staff accounts are
/// seeded via <c>StaffUserSeeder</c> from configuration.
/// </summary>
public static class StaffAuthEndpoints
{
    public static void MapStaffAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/staff/auth");

        group.MapPost("/login", async (
            StaffLoginRequest request,
            IStaffUserStore staffUserStore,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var user = await staffUserStore.FindByUsernameAsync(request.Username ?? string.Empty, ct);
            if (user is null || !PasswordHasher.Verify(request.Password ?? string.Empty, user.PasswordHash))
            {
                return Results.Ok(new StaffLoginResponse(false, null, null));
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.DisplayName),
                new Claim(StaffAuthorization.RoleClaimType, user.Role.ToString()),
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

            return Results.Ok(new StaffLoginResponse(true, user.DisplayName, user.Role.ToString()));
        });

        group.MapPost("/logout", async (HttpContext httpContext) =>
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok();
        });

        group.MapGet("/me", (HttpContext httpContext) =>
        {
            if (httpContext.User.Identity?.IsAuthenticated != true)
            {
                return Results.Ok(new StaffLoginResponse(false, null, null));
            }

            var displayName = httpContext.User.Identity.Name ?? string.Empty;
            var role = httpContext.User.FindFirstValue(StaffAuthorization.RoleClaimType);
            return Results.Ok(new StaffLoginResponse(true, displayName, role));
        });
    }
}

public sealed record StaffLoginRequest(string? Username, string? Password);

public sealed record StaffLoginResponse(bool Success, string? DisplayName, string? Role);
