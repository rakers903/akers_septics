using System.Threading.RateLimiting;
using AkersSeptics.Core.Estimator;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Scheduling;
using AkersSeptics.Core.Staffing;
using AkersSeptics.Core.Texting;
using AkersSeptics.Core.Webhooks;
using AkersSeptics.Data;
using AkersSeptics.Integrations;
using AkersSeptics.Jobs;
using AkersSeptics.Web.Components;
using AkersSeptics.Web.Estimator;
using AkersSeptics.Web.Leads;
using AkersSeptics.Web.Scheduling;
using AkersSeptics.Web.Texting;
using AkersSeptics.Web.Webhooks;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

// InteractiveWebAssembly pages (Contact/Estimator/Schedule/Staff inbox/login)
// prerender once on the server before the WASM runtime takes over in the
// browser. That prerender pass runs with *this* project's DI container, not
// AkersSeptics.Web.Client's — so it needs its own HttpClient with a
// BaseAddress, or any relative Http.GetAsync("api/...") call during
// prerendering throws "An invalid request URI was provided." regardless of
// which host/port the browser used to reach the site. The staff-only
// endpoints also require the browser's auth cookie to be forwarded on this
// internal server-side call, or the prerender pass hits the request
// anonymously, gets redirected to /staff/login, and the WASM code throws
// trying to JSON-parse the returned login-page HTML.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(sp =>
{
    var navigationManager = sp.GetRequiredService<NavigationManager>();
    var httpClient = new HttpClient { BaseAddress = new Uri(navigationManager.BaseUri) };

    var cookieHeader = sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.Headers.Cookie;
    if (!string.IsNullOrEmpty(cookieHeader))
    {
        httpClient.DefaultRequestHeaders.Add("Cookie", cookieHeader.ToString());
    }

    return httpClient;
});

// Website database (not the system of record — see AppDbContext summary).
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("AppDb")));

builder.Services.AddScoped<IWebhookEventStore, EfWebhookEventStore>();

// Markate/Twilio adapters behind ICrmClient/ISmsProvider/IPaymentProvider,
// and the outbox retry/backoff/manual-review worker (Feature 02).
builder.Services.AddMarkateIntegrations(builder.Configuration);
builder.Services.AddOutboxProcessing();

// Lead capture + consent (Feature 03): writes land locally first, the
// Markate write is queued through the same outbox used by Feature 02.
builder.Services.AddScoped<ILeadStore, EfLeadStore>();
builder.Services.AddScoped<IConsentStore, EfConsentStore>();
builder.Services.AddScoped<LeadSubmissionService>();

// Online scheduling (Feature 04): slot holds over SignalR, service-area
// validation, and bookings that land locally first with the Markate job
// write queued through the outbox, same reliability pattern as Feature 03.
builder.Services.AddSignalR();
builder.Services.Configure<ServiceAreaOptions>(builder.Configuration.GetSection(ServiceAreaOptions.SectionName));
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
builder.Services.AddScoped<IAppointmentStore, EfAppointmentStore>();
builder.Services.AddScoped<ISlotHoldStore, EfSlotHoldStore>();
builder.Services.AddSingleton<IServiceAreaValidator, ServiceAreaValidator>();
builder.Services.AddSingleton<ISlotHoldNotifier, SignalRSlotHoldNotifier>();
builder.Services.AddScoped<SchedulingService>();

// Repair estimator rules engine (Feature 05.01): owner-editable base
// ranges/modifiers per repair type, read with no live Markate dependency —
// repairs are priced the same regardless of contract/customer status.
builder.Services.AddScoped<IEstimateRuleStore, EfEstimateRuleStore>();
builder.Services.AddScoped<IEstimateStore, EfEstimateStore>();
builder.Services.AddScoped<EstimatorEngine>();

// Estimate lead/outbox integration (Feature 05.04): saves the completed
// estimate and turns it into a lead (reusing Feature 03's validation,
// consent, and outbox pipeline) once the customer shares contact info.
builder.Services.AddScoped<EstimateLeadService>();

// Two-way texting staff inbox (Feature 06.02): cookie-authenticated staff
// sessions, role-based authorization policies, SignalR live updates, and
// the texting service itself (message log + outbound-send/Zoho-log outbox
// writes, mirroring SchedulingService's reliability pattern).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/staff/login";
        options.AccessDeniedPath = "/staff/login";
        options.Cookie.Name = "AkersSepticsStaffAuth";
    });
builder.Services.AddAuthorization(options => options.AddStaffAuthorizationPolicies());
builder.Services.AddScoped<IStaffUserStore, EfStaffUserStore>();
builder.Services.AddScoped<ITextingStore, EfTextingStore>();
builder.Services.AddScoped<ICannedReplyStore, EfCannedReplyStore>();
builder.Services.AddScoped<ISystemRecordLookup, EfSystemRecordLookup>();
builder.Services.AddSingleton<ITextMessageNotifier, SignalRTextMessageNotifier>();
builder.Services.AddScoped<TextingService>();

// Basic bot protection on the lead-capture endpoint: 5 submissions per
// minute per client IP, per Features/03's "rate limiting / bot protection" criterion.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("leads", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});

var app = builder.Build();

// Apply any pending EF Core migrations on startup so the schema always
// matches the compiled model (avoids drift like missing tables after a
// new migration is added but not yet run against this environment's DB).
using (var migrationScope = app.Services.CreateScope())
{
    var dbContext = migrationScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
    await EstimateRuleSeeder.SeedAsync(dbContext);
    await CannedReplySeeder.SeedAsync(dbContext);

    var staffUserStore = migrationScope.ServiceProvider.GetRequiredService<IStaffUserStore>();
    await StaffUserSeeder.SeedAsync(staffUserStore, app.Configuration);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapWebhookEndpoints();
app.MapLeadEndpoints();
app.MapSchedulingEndpoints();
app.MapEstimatorEndpoints();
app.MapEstimateLeadEndpoints();
app.MapStaffAuthEndpoints();
app.MapTextingEndpoints();
app.MapHub<SchedulingHub>("/hubs/scheduling");
app.MapHub<TextingHub>("/hubs/texting");

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(AkersSeptics.Web.Client._Imports).Assembly);

app.Run();
