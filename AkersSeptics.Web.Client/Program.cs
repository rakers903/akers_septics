using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Used by interactive components (e.g. ContactForm) to call same-origin
// server endpoints such as /api/leads. No CRM/SMS/payment credentials are
// ever reachable from this project — see AkersSeptics.Web.Client.csproj
// (no reference to Core/Integrations/Data/Jobs).
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
});

await builder.Build().RunAsync();
