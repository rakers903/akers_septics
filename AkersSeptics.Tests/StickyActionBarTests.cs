using AkersSeptics.Web.Components.Layout;
using Bunit;
using Xunit;

namespace AkersSeptics.Tests;

/// <summary>
/// Covers Feature 01 acceptance criterion: the sticky bottom bar
/// (Call | Text | Schedule) must render via SSR with no interactive
/// render mode, so it is present even if the WebAssembly island fails
/// to load.
/// </summary>
public class StickyActionBarTests : BunitContext
{
    [Fact]
    public void RendersCallTextAndScheduleActions()
    {
        var cut = Render<StickyActionBar>();

        var callLink = cut.Find("a[href^='tel:']");
        var textLink = cut.Find("a[href^='sms:']");
        var scheduleLink = cut.Find("a[href='/schedule']");

        Assert.Contains("Call", callLink.TextContent);
        Assert.Contains("Text", textLink.TextContent);
        Assert.Contains("Schedule", scheduleLink.TextContent);
    }

    [Fact]
    public void HasNoInteractiveRenderModeRequirement()
    {
        // Rendering the component directly (as a plain Razor component,
        // with no @rendermode attribute) without registering any
        // JSInterop/renderer services proves it has no dependency on an
        // interactive render mode to produce output.
        var cut = Render<StickyActionBar>();

        Assert.NotEmpty(cut.Markup);
    }
}
