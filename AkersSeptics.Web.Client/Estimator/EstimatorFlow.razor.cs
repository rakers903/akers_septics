using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace AkersSeptics.Web.Client.Estimator;

public partial class EstimatorFlow
{
    private enum Step { RepairType, SystemBasics, Symptom, Access, Duration, Zip, Photo, Done }

    private enum TriState { Unanswered, Yes, No, DontKnow }

    private Step _step = Step.RepairType;
    private readonly Dictionary<string, object?> _answers = new();
    private readonly HashSet<string> _triggeredFactors = [];

    private string? _repairType;
    private TriState _systemBasicsAnswer;
    private TriState _symptomAnswer;
    private TriState _accessAnswer;
    private string _durationBand = "";
    private bool _durationUnknown;
    private string _zip = "";
    private string? _photoFileName;

    private bool _calculating;
    private EstimatorCalculateResponse? _liveEstimate;
    private string? _zipMessage;

    // "Text me this estimate" inline contact capture
    // (Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md).
    private bool _showTextMeForm;
    private string _leadName = "";
    private string _leadPhone = "";
    private bool _leadSmsConsentGiven;
    private bool _submittingLead;
    private EstimateLeadApiResponse? _leadResult;

    private const string ConsentText = BusinessInfo.SmsConsentText;

    /// <summary>
    /// Per-repair-type question metadata mirroring the modifier triggers
    /// seeded in <c>EstimateRuleSeeder</c> (Features/05 sub-feature 01). A
    /// null symptom/access question means that repair type has no such
    /// modifier configured yet and the step is skipped.
    /// </summary>
    private sealed record RepairTypeConfig(
        string Value,
        string Label,
        string? SymptomQuestion,
        string? SymptomTrigger,
        string? AccessQuestion,
        string? AccessTrigger);

    private static readonly List<RepairTypeConfig> RepairTypeConfigs =
    [
        new("SprayHead", "Spray head", "Does more than one spray head need replacing?", "symptom.multiple-heads",
            "Is the spray head buried or hard to reach?", "access.hard-to-reach"),
        new("Aerator", "Aerator", "Is the aerator not running at all?", "symptom.not-running",
            "Is the aerator hard to access?", "access.hard-to-reach"),
        new("Pump", "Pump", "Is the pump not running at all?", "symptom.not-running",
            "Is the pump buried or hard to reach?", "access.hard-to-reach"),
        new("FloatSwitch", "Float switch", "Does more than one float switch need replacing?", "symptom.multiple-switches",
            "Are the float switches hard to reach?", "access.hard-to-reach"),
        new("Alarm", "Alarm", "Could the alarm panel itself be the problem (not just the sensor)?", "symptom.panel-issue",
            null, null),
        new("CrackedPipe", "Cracked / broken pipe", "Is there more than one break or crack?", "symptom.multiple-breaks",
            "Is the pipe buried deep?", "access.buried-deep"),
        new("Other", "Other / not sure", null, null, null, null),
    ];

    private static readonly (string Value, string Label)[] DurationBands =
    [
        ("under-a-week", "Less than a week"),
        ("one-to-four-weeks", "1-4 weeks"),
        ("over-a-month", "Over a month"),
    ];

    private RepairTypeConfig? SelectedConfig =>
        RepairTypeConfigs.FirstOrDefault(c => c.Value == _repairType);

    private void SelectRepairType(string value)
    {
        _repairType = value;
        _answers["repairType"] = value;
    }

    private async Task GoToNextFromRepairTypeAsync()
    {
        if (string.IsNullOrEmpty(_repairType))
        {
            return;
        }

        _step = Step.SystemBasics;
        await RecalculateAsync();
    }

    private async Task GoToSymptomOrAccessAsync()
    {
        _answers["systemBasics"] = _systemBasicsAnswer.ToString();

        _step = SelectedConfig?.SymptomQuestion is not null ? Step.Symptom : Step.Access;
        if (_step == Step.Access && SelectedConfig?.AccessTrigger is null)
        {
            _step = Step.Duration;
        }

        await RecalculateAsync();
    }

    private async Task GoToAccessOrDurationAsync()
    {
        ApplyTriState("symptom", SelectedConfig?.SymptomTrigger, _symptomAnswer);
        _answers["symptom"] = _symptomAnswer.ToString();

        _step = SelectedConfig?.AccessTrigger is not null ? Step.Access : Step.Duration;
        await RecalculateAsync();
    }

    private async Task GoToDurationAsync()
    {
        ApplyTriState("access", SelectedConfig?.AccessTrigger, _accessAnswer);
        _answers["access"] = _accessAnswer.ToString();

        _step = Step.Duration;
        await RecalculateAsync();
    }

    private async Task GoToZipAsync()
    {
        _answers["durationBand"] = _durationUnknown ? null : _durationBand;
        _answers["durationUnknown"] = _durationUnknown;

        if (_durationUnknown)
        {
            _triggeredFactors.Add("duration.unknown");
        }
        else
        {
            _triggeredFactors.Remove("duration.unknown");
        }

        _step = Step.Zip;
        await RecalculateAsync();
    }

    private async Task GoToPhotoAsync()
    {
        _answers["zip"] = _zip;
        _zipMessage = null;

        _step = Step.Photo;
        await RecalculateAsync();
    }

    private void OnPhotoSelected(InputFileChangeEventArgs e)
    {
        // No upload wiring in this slice (Features/05 sub-feature 02 is
        // flow/UI only) — the file name is kept purely so the customer sees
        // confirmation that a photo was attached; Feature 05.04 wires the
        // actual upload/attachment to the saved lead.
        _photoFileName = e.File.Name;
        _answers["photoFileName"] = _photoFileName;
    }

    private void SkipPhoto()
    {
        _photoFileName = null;
        _answers["photoFileName"] = null;
        _step = Step.Done;
    }

    private void GoToDone() => _step = Step.Done;

    /// <summary>
    /// Marker position for the range bar's "most common outcome" indicator
    /// (Features/05 sub-feature 03). No real outcome-distribution data
    /// exists yet, so the midpoint of the computed range is used as a
    /// reasonable placeholder until the owner's monthly invoice review
    /// (project_start_revised.md Section 6) can refine it.
    /// </summary>
    private static decimal MidpointOf(EstimatorCalculateResponse result) => (result.Low + result.High) / 2m;

    private void ApplyTriState(string category, string? yesTrigger, TriState answer)
    {
        if (yesTrigger is null)
        {
            return;
        }

        _triggeredFactors.Remove(yesTrigger);
        _triggeredFactors.Remove($"{category}.unknown");

        switch (answer)
        {
            case TriState.Yes:
                _triggeredFactors.Add(yesTrigger);
                break;
            case TriState.DontKnow:
                // "I don't know" widens the range rather than forcing a
                // guess (Features/05 acceptance criterion) via the
                // category-level ".unknown" trigger convention.
                _triggeredFactors.Add($"{category}.unknown");
                break;
        }
    }

    private async Task RecalculateAsync()
    {
        if (string.IsNullOrEmpty(_repairType))
        {
            return;
        }

        _calculating = true;
        try
        {
            var response = await Http.PostAsJsonAsync("api/estimator/calculate", new EstimatorCalculateApiRequest(
                _repairType,
                _triggeredFactors.ToList(),
                JsonSerializer.Serialize(_answers),
                string.IsNullOrWhiteSpace(_zip) ? null : _zip));

            _liveEstimate = await response.Content.ReadFromJsonAsync<EstimatorCalculateResponse>();

            if (_step is Step.Zip or Step.Photo or Step.Done)
            {
                _zipMessage = _liveEstimate is { InServiceArea: false }
                    ? "That ZIP is outside our current service area — we may still be able to help, please call us."
                    : null;
            }
        }
        finally
        {
            _calculating = false;
        }
    }

    /// <summary>
    /// Posts the current estimate plus the contact info the customer just
    /// entered to <c>/api/estimator/leads</c>, which saves the estimate,
    /// creates a lead via the Feature 03 outbox pipeline, and (for this
    /// action) queues an SMS with the range
    /// (Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md).
    /// </summary>
    private async Task SendTextMeEstimateAsync()
    {
        if (_liveEstimate is not { Success: true } result)
        {
            return;
        }

        _submittingLead = true;
        try
        {
            var response = await Http.PostAsJsonAsync("api/estimator/leads", new EstimateLeadApiRequest(
                _repairType ?? "",
                JsonSerializer.Serialize(_answers),
                result.Low,
                result.High,
                result.EstimateRuleId,
                string.Join(',', result.AppliedModifiers.Select(m => m.ModifierId)),
                "TextMeThisEstimate",
                _leadName,
                _leadPhone,
                null,
                _leadSmsConsentGiven));

            _leadResult = await response.Content.ReadFromJsonAsync<EstimateLeadApiResponse>();
        }
        finally
        {
            _submittingLead = false;
        }
    }

    private sealed record EstimatorCalculateApiRequest(string RepairType, IReadOnlyList<string> TriggeredFactors, string AnswersJson, string? Zip);

    private sealed record AppliedModifierResponse(Guid ModifierId, string Trigger, decimal LowDelta, decimal HighDelta, string Reason);

    private sealed record EstimatorCalculateResponse(
        bool Success,
        decimal Low,
        decimal High,
        Guid EstimateRuleId,
        int RuleVersion,
        IReadOnlyList<AppliedModifierResponse> AppliedModifiers,
        bool InServiceArea,
        string? Error);

    private sealed record EstimateLeadApiRequest(
        string RepairType,
        string? AnswersJson,
        decimal Low,
        decimal High,
        Guid EstimateRuleId,
        string? AppliedModifierIds,
        string Action,
        string? Name,
        string? Phone,
        string? Email,
        bool SmsConsentGiven);

    private sealed record EstimateLeadApiResponse(bool Success, Guid? EstimateId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors);
}

