using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace AkersSeptics.Web.Client.Scheduling;

public partial class SchedulingFlow : IAsyncDisposable
{
    private enum Step { ServiceType, Address, Access, Time, Contact, Confirmation }

    private Step _step = Step.ServiceType;
    private readonly SchedulingFlowModel _model = new();
    private readonly string _sessionId = Guid.NewGuid().ToString("N");

    private HubConnection? _hubConnection;
    private List<AvailabilitySlotResponse> _availableSlots = [];
    private readonly HashSet<(DateTimeOffset, DateTimeOffset)> _heldByOthers = [];
    private bool _loadingAvailability;
    private Guid? _holdId;
    private (DateTimeOffset Start, DateTimeOffset End)? _selectedSlot;
    private DateTime _fallbackDate = DateTime.Today.AddDays(1);
    private string _fallbackTimeWindow = "Morning";
    private string? _holdError;
    private bool _submitting;
    private BookingApiResponse? _bookingResult;

    /// <summary>
    /// Preferred time-of-day windows offered when Markate availability is
    /// empty (outage or unsupported endpoint) — gives the customer a way to
    /// pick an approximate time instead of only a date. The office confirms
    /// the exact window by text, per the feature's acceptance criteria.
    /// </summary>
    private static readonly Dictionary<string, (string Label, int StartHour, int EndHour)> FallbackTimeWindows = new()
    {
        ["Morning"] = ("Morning (8am - 12pm)", 8, 12),
        ["Afternoon"] = ("Afternoon (12pm - 4pm)", 12, 16),
        ["Evening"] = ("Evening (4pm - 7pm)", 16, 19),
    };

    private const string ConsentText = BusinessInfo.SmsConsentText;

    /// <summary>
    /// Business's local timezone (Central). Root cause of a real booking bug
    /// (2026-12-24): the fallback date/time picker (used whenever Zoho's
    /// real slot-picker API is unavailable, e.g. FsmAvailabilityApiAvailable
    /// is false) previously tagged the customer's chosen wall-clock hour
    /// with TimeSpan.Zero (literal UTC) instead of the business's actual
    /// offset. A customer picking "9 - 10 am" therefore sent 09:00 UTC to
    /// Zoho, which Zoho's org (Central time) correctly converted and
    /// displayed back as 3:00 AM — a 6-hour shift matching exactly what was
    /// observed. IANA ID (not "Central Standard Time") is used so this
    /// resolves identically across Windows/Linux and handles CST/CDT
    /// automatically via <see cref=\"TimeZoneInfo.GetUtcOffset\"/>.
    /// </summary>
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    private void GoToAddress() => _step = Step.Address;

    private void GoToAccess() => _step = Step.Access;

    private async Task GoToTimeAsync()
    {
        _step = Step.Time;
        await ConnectHubAsync();
        await LoadAvailabilityAsync();
    }

    private async Task ConnectHubAsync()
    {
        if (_hubConnection is not null)
        {
            return;
        }

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(Nav.ToAbsoluteUri("/hubs/scheduling").ToString())
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<DateTimeOffset, DateTimeOffset>("SlotHeld", (start, end) =>
        {
            _heldByOthers.Add((start, end));
            InvokeAsync(StateHasChanged);
        });

        _hubConnection.On<DateTimeOffset, DateTimeOffset>("SlotReleased", (start, end) =>
        {
            _heldByOthers.Remove((start, end));
            InvokeAsync(StateHasChanged);
        });

        await _hubConnection.StartAsync();
        await _hubConnection.InvokeAsync("JoinServiceArea", _model.ServiceAreaZip);
    }

    private async Task LoadAvailabilityAsync()
    {
        _loadingAvailability = true;
        try
        {
            var from = DateOnly.FromDateTime(DateTime.Today);
            var to = from.AddDays(14);
            var response = await Http.GetFromJsonAsync<List<AvailabilitySlotResponse>>(
                $"api/scheduling/availability?zip={Uri.EscapeDataString(_model.ServiceAreaZip)}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
            _availableSlots = response ?? [];
        }
        finally
        {
            _loadingAvailability = false;
        }
    }

    private bool IsSelected((DateTimeOffset Start, DateTimeOffset End) slot) =>
        _selectedSlot is { } s && s.Start == slot.Start && s.End == slot.End;

    private bool IsSelected(AvailabilitySlotResponse slot) => IsSelected((slot.WindowStart, slot.WindowEnd));

    private bool IsHeldByOther(AvailabilitySlotResponse slot) =>
        !IsSelected(slot) && _heldByOthers.Contains((slot.WindowStart, slot.WindowEnd));

    private async Task HoldSlotAsync(AvailabilitySlotResponse slot)
    {
        _holdError = null;

        if (_holdId is { } previousHold)
        {
            await Http.PostAsync($"api/scheduling/holds/{previousHold}/release", null);
        }

        var response = await Http.PostAsJsonAsync("api/scheduling/holds", new SlotHoldApiRequest(
            _model.ServiceAreaZip, slot.WindowStart, slot.WindowEnd, _sessionId));
        var result = await response.Content.ReadFromJsonAsync<SlotHoldApiResponse>();

        if (result is { Success: true })
        {
            _holdId = result.HoldId;
            _selectedSlot = (slot.WindowStart, slot.WindowEnd);
        }
        else
        {
            _holdError = result?.Error ?? "That time window was just taken. Please pick another.";
            _holdId = null;
            _selectedSlot = null;
        }
    }

    private async Task SubmitBookingAsync()
    {
        _submitting = true;
        try
        {
            var fallbackDateUnspecified = DateTime.SpecifyKind(_fallbackDate, DateTimeKind.Unspecified);
            var fallbackWindow = FallbackTimeWindows.TryGetValue(_fallbackTimeWindow, out var window)
                ? window
                : FallbackTimeWindows["Morning"];
            // Tag the customer's chosen wall-clock hour with the business's
            // actual local offset (not TimeSpan.Zero/UTC) — see
            // BusinessTimeZone's doc comment for the real bug this fixes.
            var fallbackStartLocal = fallbackDateUnspecified.AddHours(fallbackWindow.StartHour);
            var fallbackEndLocal = fallbackDateUnspecified.AddHours(fallbackWindow.EndHour);
            var windowStart = _selectedSlot?.Start ?? new DateTimeOffset(fallbackStartLocal, BusinessTimeZone.GetUtcOffset(fallbackStartLocal));
            var windowEnd = _selectedSlot?.End ?? new DateTimeOffset(fallbackEndLocal, BusinessTimeZone.GetUtcOffset(fallbackEndLocal));

            var response = await Http.PostAsJsonAsync("api/scheduling/bookings", new BookingApiRequest(
                _holdId,
                _model.ServiceType,
                _model.IsEmergency,
                _model.Description,
                _model.Address,
                _model.ServiceAreaZip,
                new AccessQuestionsModel(_model.LidOrPanelLocation, _model.GateCode, _model.HasPets, _model.ParkingNotes),
                windowStart,
                windowEnd,
                _model.Name,
                _model.Phone,
                _model.Email,
                _model.SmsConsentGiven));

            _bookingResult = await response.Content.ReadFromJsonAsync<BookingApiResponse>();
            if (_bookingResult?.Success == true)
            {
                _step = Step.Confirmation;
            }
        }
        finally
        {
            _submitting = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_holdId is { } holdId && _bookingResult?.Success != true)
        {
            try
            {
                await Http.PostAsync($"api/scheduling/holds/{holdId}/release", null);
            }
            catch
            {
                // best-effort release — the hold also expires on its own after ~10 minutes.
            }
        }

        if (_hubConnection is not null)
        {
            await _hubConnection.DisposeAsync();
        }
    }

    private sealed class SchedulingFlowModel
    {
        public string ServiceType { get; set; } = "RepairDiagnostic";
        public bool IsEmergency { get; set; }
        public string? Description { get; set; }
        public string Address { get; set; } = string.Empty;
        public string ServiceAreaZip { get; set; } = string.Empty;
        public string? LidOrPanelLocation { get; set; }
        public string? GateCode { get; set; }
        public bool? HasPets { get; set; }
        public string? ParkingNotes { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Email { get; set; }
        public bool SmsConsentGiven { get; set; }
    }

    private sealed record AccessQuestionsModel(string? LidOrPanelLocation, string? GateCode, bool? HasPets, string? ParkingNotes);

    private sealed record AvailabilitySlotResponse(DateTimeOffset WindowStart, DateTimeOffset WindowEnd);

    private sealed record SlotHoldApiRequest(string ServiceAreaZip, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, string SessionId);

    private sealed record SlotHoldApiResponse(bool Success, Guid? HoldId, DateTimeOffset? ExpiresAt, string? Error);

    private sealed record BookingApiRequest(
        Guid? HoldId,
        string ServiceType,
        bool IsEmergency,
        string? Description,
        string? Address,
        string? ServiceAreaZip,
        AccessQuestionsModel? AccessQuestions,
        DateTimeOffset WindowStart,
        DateTimeOffset WindowEnd,
        string? Name,
        string? Phone,
        string? Email,
        bool SmsConsentGiven);

    private sealed record BookingApiResponse(bool Success, Guid? AppointmentId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors);
}
