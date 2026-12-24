using System.Net;
using System.Text.Json;
using AkersSeptics.Web.Client.Leads;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AkersSeptics.Tests.Leads;

/// <summary>
/// Covers Feature 03 acceptance criterion: bUnit component tests for the
/// contact form — required fields, the service-type dropdown (repairs +
/// maintenance-contract inquiry only, no pumping/inspection options), the
/// SMS consent checkbox/language, and the submit flow.
/// </summary>
public class ContactFormTests : BunitContext
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly object _responseBody;

        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }

        public StubHandler(HttpStatusCode statusCode, object responseBody)
        {
            _statusCode = statusCode;
            _responseBody = responseBody;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastRequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(JsonSerializer.Serialize(_responseBody)),
            };
        }
    }

    private StubHandler RegisterHttpClient(HttpStatusCode statusCode, object responseBody)
    {
        var handler = new StubHandler(statusCode, responseBody);
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        Services.AddSingleton(client);
        return handler;
    }

    [Fact]
    public void RendersNamePhoneEmailMessageAndServiceTypeFields()
    {
        RegisterHttpClient(HttpStatusCode.OK, new { success = true, confirmationMessage = "", validationErrors = Array.Empty<string>() });

        var cut = Render<ContactForm>();

        Assert.NotNull(cut.Find("#contact-name"));
        Assert.NotNull(cut.Find("#contact-phone"));
        Assert.NotNull(cut.Find("#contact-email"));
        Assert.NotNull(cut.Find("#contact-message"));
        Assert.NotNull(cut.Find("#contact-service-type"));
    }

    [Fact]
    public void ServiceTypeDropdown_OnlyOffersRepairAndMaintenanceContractInquiry()
    {
        RegisterHttpClient(HttpStatusCode.OK, new { success = true, confirmationMessage = "", validationErrors = Array.Empty<string>() });

        var cut = Render<ContactForm>();

        var options = cut.FindAll("#contact-service-type option");
        Assert.Equal(2, options.Count);
        var values = options.Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains("Repair", values);
        Assert.Contains("MaintenanceContractInquiry", values);
    }

    [Fact]
    public void RendersSmsConsentCheckboxWithComplianceLanguage()
    {
        RegisterHttpClient(HttpStatusCode.OK, new { success = true, confirmationMessage = "", validationErrors = Array.Empty<string>() });

        var cut = Render<ContactForm>();

        var checkbox = cut.Find("input[type=checkbox]");
        Assert.NotNull(checkbox);
        Assert.Contains("msg and data rates may apply", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("STOP", cut.Markup);
        Assert.Contains("HELP", cut.Markup);
    }

    [Fact]
    public void RendersHoneypotFieldHiddenFromSightedUsers()
    {
        RegisterHttpClient(HttpStatusCode.OK, new { success = true, confirmationMessage = "", validationErrors = Array.Empty<string>() });

        var cut = Render<ContactForm>();

        var honeypot = cut.Find("#contact-website");
        Assert.Equal("-1", honeypot.GetAttribute("tabindex"));
    }

    [Fact]
    public async Task ValidSubmit_ShowsConfirmationMessage()
    {
        RegisterHttpClient(HttpStatusCode.OK, new
        {
            success = true,
            confirmationMessage = "We received your request and will confirm by text shortly.",
            validationErrors = Array.Empty<string>(),
        });

        var cut = Render<ContactForm>();

        cut.Find("#contact-name").Change("Jane Homeowner");
        cut.Find("#contact-phone").Change("5551234567");
        await cut.Find("form").SubmitAsync();

        Assert.Contains("We received your request and will confirm by text shortly.", cut.Markup);
    }

    [Fact]
    public async Task Submit_PostsToApiLeadsEndpoint()
    {
        var handler = RegisterHttpClient(HttpStatusCode.OK, new { success = true, confirmationMessage = "ok", validationErrors = Array.Empty<string>() });

        var cut = Render<ContactForm>();

        cut.Find("#contact-name").Change("Jane Homeowner");
        cut.Find("#contact-phone").Change("5551234567");
        await cut.Find("form").SubmitAsync();

        Assert.NotNull(handler.LastRequest);
        Assert.Equal("api/leads", handler.LastRequest!.RequestUri!.AbsolutePath.TrimStart('/'));
        Assert.Contains("Jane Homeowner", handler.LastRequestBody);
    }
}
