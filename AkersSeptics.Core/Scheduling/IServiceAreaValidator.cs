namespace AkersSeptics.Core.Scheduling;

/// <summary>
/// Validates that a ZIP code falls inside the company's current service
/// area, per Features/04-online-scheduling.md's "address autocomplete with
/// service-area validation" step. The real top 3-5 county/city list ships
/// with Features/09-seo-repair-location-pages-v1.md; until then this reads
/// an owner-editable ZIP allowlist from configuration.
/// </summary>
public interface IServiceAreaValidator
{
    bool IsInServiceArea(string zip);
}

/// <summary>Configuration-bound ZIP allowlist (`ServiceArea:Zips` section). An empty list fails open (allows everything) so scheduling isn't blocked before the list is populated.</summary>
public class ServiceAreaOptions
{
    public const string SectionName = "ServiceArea";

    public string[] Zips { get; set; } = [];
}

public class ServiceAreaValidator : IServiceAreaValidator
{
    private readonly HashSet<string> _zips;

    public ServiceAreaValidator(Microsoft.Extensions.Options.IOptions<ServiceAreaOptions> options)
    {
        _zips = new HashSet<string>(options.Value.Zips ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public bool IsInServiceArea(string zip)
    {
        if (_zips.Count == 0)
        {
            return true;
        }

        var normalized = (zip ?? string.Empty).Trim();
        return _zips.Contains(normalized);
    }
}
