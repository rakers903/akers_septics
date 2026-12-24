using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Integrations.Payments;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Integrations.Alerting;
using AkersSeptics.Integrations.Markate;
using AkersSeptics.Integrations.Sms;
using AkersSeptics.Integrations.Zoho;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AkersSeptics.Integrations;

/// <summary>
/// Wires the CRM/payment/SMS adapters behind <see cref="ICrmClient"/>,
/// <see cref="ISmsProvider"/>, <see cref="IPaymentProvider"/>. Call from
/// <c>Program.cs</c>. Credentials are bound from configuration (user-secrets
/// in dev, a vault/App Service config in production) — never hardcoded.
///
/// Which CRM/payment vendor backs <see cref="ICrmClient"/> and
/// <see cref="IPaymentProvider"/> is chosen by the <c>CrmProvider</c>
/// configuration value ("Markate" or "Zoho"), per the Markate-vs-Zoho
/// decision in docs/zoho-discovery-spike.md. Texting stays on Twilio behind
/// <see cref="ISmsProvider"/> regardless of CRM choice, since neither
/// Markate's nor Zoho's texting API status is confirmed.
/// </summary>
public static class ServiceCollectionExtensions
{
    public const string CrmProviderSectionKey = "CrmProvider";

    public static IServiceCollection AddMarkateIntegrations(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MarkateOptions>(configuration.GetSection(MarkateOptions.SectionName));
        services.Configure<ZohoOptions>(configuration.GetSection(ZohoOptions.SectionName));
        services.Configure<TwilioOptions>(configuration.GetSection(TwilioOptions.SectionName));

        var provider = configuration[CrmProviderSectionKey] ?? "Zoho";
        if (!string.Equals(provider, "Markate", StringComparison.OrdinalIgnoreCase))
        {
            // Named (not typed) HttpClient registration, so IZohoTokenProvider
            // can be a true singleton below — a typed-client registration
            // would force it onto IHttpClientFactory's own (shorter) handler
            // lifetime instead.
            services.AddHttpClient(ZohoTokenProvider.HttpClientName);

            // Singleton so every Zoho HttpClient (CRM/FSM, Books) shares one
            // cached access token and one in-flight refresh, rather than
            // each adapter refreshing independently.
            services.AddSingleton<IZohoTokenProvider, ZohoTokenProvider>();

            // Transient: DelegatingHandlers are owned/disposed per HttpClient
            // handler pipeline by IHttpClientFactory, so they must not be
            // singletons.
            services.AddTransient<ZohoAuthHandler>();

            services.AddHttpClient<ICrmClient, ZohoCrmClient>()
                .AddHttpMessageHandler<ZohoAuthHandler>();
            services.AddHttpClient<IPaymentProvider, ZohoBooksPaymentProvider>()
                .AddHttpMessageHandler<ZohoAuthHandler>();
        }
        else
        {
            services.AddHttpClient<ICrmClient, MarkateCrmClient>();
            services.AddHttpClient<IPaymentProvider, MarkatePaymentProvider>();
        }

        // Neither Markate's nor Zoho's texting API availability is
        // confirmed (project_start.md Section 9); Twilio is the default
        // fallback behind the same ISmsProvider interface so swapping
        // requires no caller changes.
        services.AddHttpClient<ISmsProvider, TwilioSmsProvider>();

        services.AddSingleton<IAlertNotifier, LoggingAlertNotifier>();

        return services;
    }
}
