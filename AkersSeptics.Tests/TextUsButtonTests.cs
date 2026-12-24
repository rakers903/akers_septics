using AkersSeptics.Web.Client;
using AkersSeptics.Web.Components.Shared;
using Bunit;
using Xunit;

namespace AkersSeptics.Tests;

/// <summary>
/// Covers Feature 06.01 acceptance criterion: the "Text us" deep link opens
/// the native SMS app to the business number on mobile, and the business
/// number is sourced from the single shared <see cref="BusinessInfo"/>
/// constant (not duplicated per component).
/// </summary>
public class TextUsButtonTests : BunitContext
{
    [Fact]
    public void RendersSmsLinkToBusinessPhoneNumber()
    {
        var cut = Render<TextUsButton>(parameters => parameters.AddChildContent("Text Us"));

        var link = cut.Find("a");
        Assert.Equal($"sms:{BusinessInfo.PhoneNumber}", link.GetAttribute("href"));
        Assert.Contains("Text Us", link.TextContent);
    }

    [Fact]
    public void HasNoInteractiveRenderModeRequirement()
    {
        // Pure SSR component (no @rendermode) — must render without any
        // interactive renderer/JSInterop registered, per the sticky bar's
        // same guardrail (Feature 01), so the "Text us" CTA survives even
        // if the WASM island fails to load.
        var cut = Render<TextUsButton>(parameters => parameters.AddChildContent("Text Us"));

        Assert.NotEmpty(cut.Markup);
    }
}
