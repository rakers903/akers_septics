using AkersSeptics.Web.Client.Scheduling;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AkersSeptics.Tests.Scheduling;

/// <summary>
/// Covers Feature 04 acceptance criterion: bUnit component tests for the
/// scheduling flow — service type + emergency toggle, address step, and
/// access-questions step. The time/contact steps open a live SignalR
/// connection and HTTP calls on advance, so they are left to the
/// Playwright flow test per the feature's testing criterion.
/// </summary>
public class SchedulingFlowTests : BunitContext
{
    public SchedulingFlowTests()
    {
        var client = new HttpClient { BaseAddress = new Uri("http://localhost/") };
        Services.AddSingleton(client);
    }

    [Fact]
    public void RendersServiceTypeOptionsAndEmergencyToggle()
    {
        var cut = Render<SchedulingFlow>();

        Assert.NotNull(cut.Find("#service-type-repair"));
        Assert.NotNull(cut.Find("#service-type-contract"));
        Assert.NotNull(cut.Find("#is-emergency"));
    }

    [Fact]
    public void EmergencyToggle_ShowsCallUsInsteadOfNextButton()
    {
        var cut = Render<SchedulingFlow>();

        cut.Find("#is-emergency").Change(true);

        Assert.Contains("call us now", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(cut.FindAll("#description"));
    }

    [Fact]
    public void AddressStep_NextDisabledUntilAddressAndZipFilled()
    {
        var cut = Render<SchedulingFlow>();
        cut.Find("button.btn-primary").Click(); // advance from service type to address

        var addressInput = cut.Find("#address");
        var zipInput = cut.Find("#zip");
        Assert.NotNull(addressInput);
        Assert.NotNull(zipInput);

        var nextButtons = cut.FindAll("button.btn-primary");
        Assert.True(nextButtons[^1].HasAttribute("disabled"));

        addressInput.Input("123 Main St");
        zipInput.Input("20175");

        nextButtons = cut.FindAll("button.btn-primary");
        Assert.False(nextButtons[^1].HasAttribute("disabled"));
    }

    [Fact]
    public void AccessStep_RendersOptionalAccessQuestions()
    {
        var cut = Render<SchedulingFlow>();
        cut.Find("button.btn-primary").Click(); // -> address
        cut.Find("#address").Input("123 Main St");
        cut.Find("#zip").Input("20175");
        cut.FindAll("button.btn-primary")[^1].Click(); // -> access

        Assert.NotNull(cut.Find("#lid-location"));
        Assert.NotNull(cut.Find("#gate-code"));
        Assert.NotNull(cut.Find("#parking-notes"));
    }

    [Fact]
    public void TimeStep_NoAvailability_OffersPreferredDateAndTimeWindowPicker()
    {
        // No availability is returned because no HTTP handler is set up for
        // the HttpClient in these tests, which bUnit/HttpClient resolves as
        // a failed request — SchedulingFlow treats that the same as an
        // empty availability list and shows the fallback date+time picker.
        var cut = Render<SchedulingFlow>();
        cut.Find("button.btn-primary").Click(); // -> address
        cut.Find("#address").Input("123 Main St");
        cut.Find("#zip").Input("20175");
        cut.FindAll("button.btn-primary")[^1].Click(); // -> access
        cut.FindAll("button.btn-primary")[^1].Click(); // -> time (triggers availability load)

        var dateInput = cut.Find("#fallback-date");
        var timeSelect = cut.Find("#fallback-time");
        Assert.NotNull(dateInput);
        Assert.NotNull(timeSelect);

        var options = timeSelect.Children.Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains("Morning", options);
        Assert.Contains("Afternoon", options);
        Assert.Contains("Evening", options);
    }
}
