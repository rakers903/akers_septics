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
    public void TimeStep_RendersDatePickerAndPromptsForDateBeforeLoadingTimes()
    {
        // Regression coverage for the "always let them pick a date and
        // time" redesign: the Time step no longer has a generic
        // Morning/Afternoon/Evening fallback — it shows a date input first,
        // and only requests/shows real time slots once a date is picked.
        var cut = Render<SchedulingFlow>();
        cut.Find("button.btn-primary").Click(); // -> address
        cut.Find("#address").Input("123 Main St");
        cut.Find("#zip").Input("20175");
        cut.FindAll("button.btn-primary")[^1].Click(); // -> access
        cut.FindAll("button.btn-primary")[^1].Click(); // -> time

        var dateInput = cut.Find("#schedule-date");
        Assert.NotNull(dateInput);
        Assert.Contains("Pick a date above to see available times.", cut.Markup);
        Assert.Empty(cut.FindAll("#fallback-date"));
        Assert.Empty(cut.FindAll("#fallback-time"));
    }

    [Fact]
    public void TimeStep_NextDisabledUntilARealSlotIsHeld()
    {
        var cut = Render<SchedulingFlow>();
        cut.Find("button.btn-primary").Click(); // -> address
        cut.Find("#address").Input("123 Main St");
        cut.Find("#zip").Input("20175");
        cut.FindAll("button.btn-primary")[^1].Click(); // -> access
        cut.FindAll("button.btn-primary")[^1].Click(); // -> time

        var nextButtons = cut.FindAll("button.btn-primary");
        Assert.True(nextButtons[^1].HasAttribute("disabled"));
    }
}
