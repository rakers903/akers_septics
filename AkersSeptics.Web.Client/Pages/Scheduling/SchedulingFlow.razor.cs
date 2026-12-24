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
    private DateTime? _selectedDate;
    private string? _availabilityError;
    private string? _holdError;
    private bool _submitting;
    private BookingApiResponse? _bookingResult;

    /// <summary>Earliest/latest pickable dates for the "pick a date" step — mirrors the 14-day lead-time window the availability API has always supported.</summary>
    private static DateTime MinSelectableDate => DateTime.Today.AddDays(1);
    private static DateTime MaxSelectableDate => DateTime.Today.AddDays(14);

    private const string ConsentText = BusinessInfo.SmsConsentText;

    private void GoToAddress() => _step = Step.Address;

    private void GoToAccess() => _step = Step.Access;

    private async Task GoToTimeAsync()
    {
        _step = Step.Time;
        await ConnectHubAsync();
    }

    /// <summary>
    /// Fired when the customer picks/changes the date on the Time step.
    /// Per the real scheduling flow: date first, then (and only then) the
    /// real Zoho time slots available for that single day — no generic
    /// Morning/Afternoon/Evening fallback and no second "time slots" screen.
    /// </summary>
    private async Task OnDateSelectedAsync(ChangeEventArgs e)
    {
        if (e.Value is string s && DateTime.TryParse(s, out var picked))
        {
            _selectedDate = picked;
            _holdId = null;
            _selectedSlot = null;
            _holdError = null;
            await LoadAvailabilityAsync(DateOnly.FromDateTime(picked));
        }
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

    /// <summary>
    /// Loads real Zoho time slots for a single customer-picked day. Wrapped
    /// in try/catch (not just try/finally): previously an HTTP failure here
    /// threw past this method uncaught, which Blazor WebAssembly surfaces as
    /// an unrecoverable "An unhandled error has occurred" overlay demanding
    /// a page reload — exactly the regression reported after slots started
    /// actually loading. Any failure now degrades to a visible, in-page
    /// error with a Retry action instead of crashing the whole app.
    /// </summary>
    private async Task LoadAvailabilityAsync(DateOnly day)
    {
        _loadingAvailability = true;
        _availabilityError = null;
        _availableSlots = [];
        try
        {
            var to = day.AddDays(1);
            var response = await Http.GetFromJsonAsync<List<AvailabilitySlotResponse>>(
                $"api/scheduling/availability?zip={Uri.EscapeDataString(_model.ServiceAreaZip)}&from={day:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
            _availableSlots = response ?? [];
        }
        catch (Exception)
        {
            _availabilityError = "We couldn't load times for that day. Please try again or pick a different date.";
        }
        finally
        {
            _loadingAvailability = false;
        }
    }

    private Task RetryLoadAvailabilityAsync() =>
        _selectedDate is { } date ? LoadAvailabilityAsync(DateOnly.FromDateTime(date)) : Task.CompletedTask;

    private bool IsSelected((DateTimeOffset Start, DateTimeOffset End) slot) =>
        _selectedSlot is { } s && s.Start == slot.Start && s.End == slot.End;

    private bool IsSelected(AvailabilitySlotResponse slot) => IsSelected((slot.WindowStart, slot.WindowEnd));

    private bool IsHeldByOther(AvailabilitySlotResponse slot) =>
        !IsSelected(slot) && _heldByOthers.Contains((slot.WindowStart, slot.WindowEnd));

    /// <summary>
    /// Holds the clicked slot. Wrapped in try/catch (same reasoning as
    /// <see cref="LoadAvailabilityAsync"/>): an unprotected network failure
    /// here previously meant clicking a slot could throw past this method
    /// uncaught and crash the whole WASM app with Blazor's unrecoverable
    /// "reload" error overlay — now it degrades to the existing in-page
    /// <see cref="_holdError"/> message instead.
    /// </summary>
    private async Task HoldSlotAsync(AvailabilitySlotResponse slot)
    {
        _holdError = null;

        try
        {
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
        catch (Exception)
        {
            _holdError = "We couldn't hold that time. Please try again.";
            _holdId = null;
            _selectedSlot = null;
        }
    }

    private async Task SubmitBookingAsync()
    {
        // No fallback window exists anymore — the customer must have
        // selected a real Zoho slot (see Step.Time) before reaching this
        // step, and the Next button there is disabled until a slot is held.
        if (_selectedSlot is not { } slot)
        {
            _holdError = "Please go back and pick a time.";
            return;
        }

        _submitting = true;
        try
        {
            var response = await Http.PostAsJsonAsync("api/scheduling/bookings", new BookingApiRequest(
                _holdId,
                _model.ServiceType,
                _model.IsEmergency,
                _model.Description,
                _model.Address,
                _model.ServiceAreaZip,
                new AccessQuestionsModel(_model.LidOrPanelLocation, _model.GateCode, _model.HasPets, _model.ParkingNotes),
                slot.Start,
                slot.End,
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
        catch (Exception)
        {
            _bookingResult = new BookingApiResponse(false, null, string.Empty, ["Something went wrong submitting your booking. Please try again."]);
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
