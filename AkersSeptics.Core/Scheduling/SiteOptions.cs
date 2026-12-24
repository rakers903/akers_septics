namespace AkersSeptics.Core.Scheduling;

/// <summary>
/// Public base URL of the website, used to build absolute reschedule/cancel
/// links and the `.ics` download link in confirmation texts
/// (Features/04-online-scheduling.md). Bound from the `Site:BaseUrl`
/// configuration section.
/// </summary>
public class SiteOptions
{
    public const string SectionName = "Site";

    public string BaseUrl { get; set; } = "https://akersseptics.com";
}
