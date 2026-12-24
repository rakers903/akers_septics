using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AkersSeptics.Web.Client.Estimator;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AkersSeptics.Tests.Estimator;

/// <summary>
/// Covers Features/05-repair-estimator-rules-engine/02-estimator-flow-ui.md
/// acceptance criteria at the UI/flow level: repair-type selection, one
/// question per screen, and "I don't know" widening the live range (rather
/// than forcing a guess) by driving a stub `/api/estimator/calculate`
/// endpoint whose math mirrors the real `EstimatorEngine` rules.
/// </summary>
public class EstimatorFlowTests : BunitContext
{
    /// <summary>
    /// Stands in for the real `/api/estimator/calculate` endpoint. Mirrors
    /// a SprayHead-shaped rule (base 150-350, minimum spread 150) with a
    /// "duration.unknown" modifier (+75 high) so the widening behavior can
    /// be asserted without a database.
    /// </summary>
    private sealed class FakeEstimatorApiHandler : HttpMessageHandler
    {
        public List<string> RequestedTriggeredFactorSets { get; } = [];

        public string? LastLeadRequestPath { get; private set; }

        public object? NextLeadResponse { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.TrimStart('/') == "api/estimator/leads")
            {
                LastLeadRequestPath = request.RequestUri.AbsolutePath.TrimStart('/');
                var leadResponse = NextLeadResponse ?? new
                {
                    success = true,
                    estimateId = Guid.NewGuid(),
                    confirmationMessage = "We received your request and will confirm by text shortly.",
                    validationErrors = Array.Empty<string>(),
                };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(leadResponse) };
            }

            var body = request.Content is null ? "{}" : await request.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var triggersProp = root.EnumerateObject()
                .FirstOrDefault(p => string.Equals(p.Name, "TriggeredFactors", StringComparison.OrdinalIgnoreCase));
            var triggers = triggersProp.Value.ValueKind == JsonValueKind.Array
                ? triggersProp.Value.EnumerateArray().Select(e => e.GetString()!).ToList()
                : [];
            RequestedTriggeredFactorSets.Add(string.Join(',', triggers));

            decimal low = 150m, high = 350m;
            var applied = new List<object>();
            if (triggers.Contains("duration.unknown"))
            {
                high += 75m;
                applied.Add(new { ModifierId = Guid.NewGuid(), Trigger = "duration.unknown", LowDelta = 0m, HighDelta = 75m, Reason = "We don't know how long this has been broken." });
            }

            var response = new
            {
                Success = true,
                Low = low,
                High = high,
                EstimateRuleId = Guid.NewGuid(),
                RuleVersion = 1,
                AppliedModifiers = applied,
                InServiceArea = true,
                Error = (string?)null,
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(response),
            };
        }
    }

    private FakeEstimatorApiHandler RegisterHttpClient()
    {
        var handler = new FakeEstimatorApiHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        Services.AddSingleton(client);
        return handler;
    }

    [Fact]
    public void FirstStep_RendersAllRepairTypeOptions()
    {
        RegisterHttpClient();

        var cut = Render<EstimatorFlow>();

        Assert.NotNull(cut.Find("#repair-type-SprayHead"));
        Assert.NotNull(cut.Find("#repair-type-Aerator"));
        Assert.NotNull(cut.Find("#repair-type-Pump"));
        Assert.NotNull(cut.Find("#repair-type-FloatSwitch"));
        Assert.NotNull(cut.Find("#repair-type-Alarm"));
        Assert.NotNull(cut.Find("#repair-type-CrackedPipe"));
        Assert.NotNull(cut.Find("#repair-type-Other"));
    }

    [Fact]
    public void NextButton_DisabledUntilRepairTypeSelected()
    {
        RegisterHttpClient();

        var cut = Render<EstimatorFlow>();

        Assert.True(cut.Find("button.btn-primary").HasAttribute("disabled"));

        cut.Find("#repair-type-SprayHead").Change(true);

        Assert.False(cut.Find("button.btn-primary").HasAttribute("disabled"));
    }

    [Fact]
    public async Task OneQuestionPerScreen_AdvancesThroughSystemBasicsStep()
    {
        RegisterHttpClient();

        var cut = Render<EstimatorFlow>();
        cut.Find("#repair-type-SprayHead").Change(true);
        await cut.Find("button.btn-primary").ClickAsync(new());

        Assert.NotNull(cut.Find("#system-basics-yes"));
        Assert.NotNull(cut.Find("#system-basics-no"));
        Assert.NotNull(cut.Find("#system-basics-unknown"));
        // Only one question is shown per screen.
        Assert.Empty(cut.FindAll("#symptom-yes"));
    }

    [Fact]
    public async Task EveryQuestion_OffersIDontKnowOption()
    {
        RegisterHttpClient();

        var cut = Render<EstimatorFlow>();
        cut.Find("#repair-type-SprayHead").Change(true);
        await cut.Find("button.btn-primary").ClickAsync(new());

        Assert.NotNull(cut.Find("#system-basics-unknown"));
    }

    [Fact]
    public async Task DurationUnknown_WidensLiveRangeComparedToKnownDuration()
    {
        var handler = RegisterHttpClient();

        var cut = Render<EstimatorFlow>();
        cut.Find("#repair-type-SprayHead").Change(true);
        await cut.Find("button.btn-primary").ClickAsync(new());

        // System basics -> symptom (SprayHead has a symptom question).
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new());
        // Symptom -> access.
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new());
        // Access -> duration.
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new());

        // Pick a known duration band first — range should be the base 150-350.
        cut.Find("#duration-under-a-week").Change(true);
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new());
        Assert.Contains("$150", cut.Markup);
        Assert.Contains("$350", cut.Markup);

        // Go back and answer "I don't know" instead — the high end should widen.
        cut.Find("button.btn-outline").Click();
        cut.Find("#duration-unknown").Change(true);
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new());

        Assert.Contains("$425", cut.Markup);
        Assert.Contains(handler.RequestedTriggeredFactorSets, s => s.Contains("duration.unknown"));
    }

    [Fact]
    public async Task ResultScreen_ShowsRangeBarHighLowFactorsAndDisclaimer()
    {
        RegisterHttpClient();

        var cut = Render<EstimatorFlow>();
        cut.Find("#repair-type-SprayHead").Change(true);
        await cut.Find("button.btn-primary").ClickAsync(new());
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // system basics -> symptom
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // symptom -> access
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // access -> duration

        cut.Find("#duration-unknown").Change(true);
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // duration -> zip

        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // zip -> photo
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Skip").Click(); // photo -> done

        Assert.Contains("estimator-flow__range-bar", cut.Markup);
        Assert.Contains("What could push your price toward the high end", cut.Markup);
        Assert.Contains("What could keep it near the low end", cut.Markup);
        Assert.Contains("We don't know how long this has been broken.", cut.Markup);
        Assert.Contains("A technician confirms the actual price on-site", cut.Markup);
    }

    /// <summary>Drives the flow all the way to the done screen so action-button tests do not need to repeat the step sequence.</summary>
    private static async Task<IRenderedComponent<EstimatorFlow>> RenderToDoneScreenAsync(BunitContext context)
    {
        var cut = context.Render<EstimatorFlow>();
        cut.Find("#repair-type-SprayHead").Change(true);
        await cut.Find("button.btn-primary").ClickAsync(new());
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // system basics -> symptom
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // symptom -> access
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // access -> duration
        cut.Find("#duration-under-a-week").Change(true);
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // duration -> zip
        await cut.FindAll("button.btn-primary")[^1].ClickAsync(new()); // zip -> photo
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Skip").Click(); // photo -> done
        return cut;
    }

    [Fact]
    public async Task ResultScreen_ShowsBookCallAndTextMeActions()
    {
        RegisterHttpClient();

        var cut = await RenderToDoneScreenAsync(this);

        var bookLink = cut.Find("a.btn-primary");
        Assert.Equal("Book this visit", bookLink.TextContent.Trim());
        Assert.Equal("/schedule", bookLink.GetAttribute("href"));

        var callLink = cut.FindAll("a").First(a => a.TextContent.Trim() == "Call us");
        Assert.StartsWith("tel:", callLink.GetAttribute("href"));

        Assert.Contains("Text me this estimate", cut.Markup);
    }

    [Fact]
    public async Task TextMeThisEstimate_TogglesInlineContactForm()
    {
        RegisterHttpClient();

        var cut = await RenderToDoneScreenAsync(this);

        Assert.Empty(cut.FindAll("#estimator-lead-name"));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Text me this estimate").Click();

        Assert.NotNull(cut.Find("#estimator-lead-name"));
        Assert.NotNull(cut.Find("#estimator-lead-phone"));
        Assert.NotNull(cut.Find("#estimator-lead-sms-consent"));
    }

    [Fact]
    public async Task TextMeThisEstimate_Submit_PostsToEstimatorLeadsEndpointAndShowsConfirmation()
    {
        var handler = RegisterHttpClient();
        handler.NextLeadResponse = new { success = true, estimateId = Guid.NewGuid(), confirmationMessage = "We received your request and will confirm by text shortly.", validationErrors = Array.Empty<string>() };

        var cut = await RenderToDoneScreenAsync(this);
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Text me this estimate").Click();

        cut.Find("#estimator-lead-name").Input("Jane Homeowner");
        cut.Find("#estimator-lead-phone").Input("5551234567");
        cut.Find("#estimator-lead-sms-consent").Change(true);
        await cut.Find(".estimator-flow__text-me-form button.btn-primary").ClickAsync(new());

        Assert.Contains("api/estimator/leads", handler.LastLeadRequestPath);
        Assert.Contains("We received your request and will confirm by text shortly.", cut.Markup);
    }
}
