using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace AkersSeptics.Web.Client.Staff;

public partial class StaffInbox : IAsyncDisposable
{
    private List<TextThreadResponse> _threads = [];
    private List<TextMessageResponse> _messages = [];
    private List<CannedReplyResponse> _cannedReplies = [];
    private SystemRecordSummary? _systemRecord;
    private Guid? _selectedThreadId;
    private string _selectedCannedReplyId = string.Empty;
    private readonly ReplyModel _replyModel = new();
    private bool _sending;
    private bool _notAuthenticated;
    private HubConnection? _hubConnection;

    protected override async Task OnInitializedAsync()
    {
        await LoadThreadsAsync();
        if (!_notAuthenticated)
        {
            await LoadCannedRepliesAsync();

            // This page prerenders once on the server (InteractiveWebAssembly
            // render mode) before the WASM runtime starts in the browser.
            // A SignalR hub connection only makes sense once there's a real
            // browser to host it, so skip it during that server-side pass —
            // OperatingSystem.IsBrowser() is false during prerender and true
            // once the WASM runtime takes over client-side.
            if (OperatingSystem.IsBrowser())
            {
                await ConnectHubAsync();
            }
        }
    }

    private async Task LoadThreadsAsync()
    {
        var response = await Http.GetAsync("api/texting/threads");
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _notAuthenticated = true;
            return;
        }

        _threads = await response.Content.ReadFromJsonAsync<List<TextThreadResponse>>() ?? [];
    }

    private async Task LoadCannedRepliesAsync()
    {
        _cannedReplies = await Http.GetFromJsonAsync<List<CannedReplyResponse>>("api/texting/canned-replies") ?? [];
    }

    private async Task ConnectHubAsync()
    {
        _hubConnection = new HubConnectionBuilder()
            .WithUrl(Nav.ToAbsoluteUri("/hubs/texting").ToString())
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<Guid, Guid>("MessageReceived", (threadId, _) =>
        {
            InvokeAsync(async () =>
            {
                await LoadThreadsAsync();
                if (_selectedThreadId == threadId)
                {
                    await LoadMessagesAsync(threadId);
                }
                StateHasChanged();
            });
        });

        _hubConnection.On<Guid>("ThreadUpdated", _ =>
        {
            InvokeAsync(async () =>
            {
                await LoadThreadsAsync();
                StateHasChanged();
            });
        });

        await _hubConnection.StartAsync();
    }

    private async Task SelectThreadAsync(Guid threadId)
    {
        _selectedThreadId = threadId;
        await LoadMessagesAsync(threadId);
        await LoadSystemRecordAsync(threadId);
    }

    private async Task LoadSystemRecordAsync(Guid threadId)
    {
        _systemRecord = await Http.GetFromJsonAsync<SystemRecordSummary>($"api/texting/threads/{threadId}/system-record");
    }

    private async Task LoadMessagesAsync(Guid threadId)
    {
        _messages = await Http.GetFromJsonAsync<List<TextMessageResponse>>($"api/texting/threads/{threadId}/messages") ?? [];
    }

    private async Task SendReplyAsync()
    {
        if (_selectedThreadId is not { } threadId || string.IsNullOrWhiteSpace(_replyModel.Body))
        {
            return;
        }

        _sending = true;
        try
        {
            await Http.PostAsJsonAsync($"api/texting/threads/{threadId}/reply", new SendReplyRequest(_replyModel.Body.Trim(), null));
            _replyModel.Body = string.Empty;
            await LoadMessagesAsync(threadId);
        }
        finally
        {
            _sending = false;
        }
    }

    private void UseCannedReplyAsync()
    {
        if (Guid.TryParse(_selectedCannedReplyId, out var id))
        {
            var reply = _cannedReplies.FirstOrDefault(r => r.Id == id);
            if (reply is not null)
            {
                _replyModel.Body = reply.Body;
            }
        }
    }

    private async Task AssignToMeAsync()
    {
        if (_selectedThreadId is { } threadId)
        {
            await Http.PostAsync($"api/texting/threads/{threadId}/assign", null);
            await LoadThreadsAsync();
        }
    }

    private async Task ResolveAsync()
    {
        if (_selectedThreadId is { } threadId)
        {
            await Http.PostAsync($"api/texting/threads/{threadId}/resolve", null);
            await LoadThreadsAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.DisposeAsync();
        }
    }

    private sealed class ReplyModel
    {
        public string Body { get; set; } = string.Empty;
    }

    private sealed record TextThreadResponse(Guid Id, string CustomerPhone, string? CustomerName, string Status, string? AssignedToDisplayName, DateTimeOffset LastMessageAt);

    private sealed record TextMessageResponse(Guid Id, Guid ThreadId, string Direction, string Body, string? CannedReplyName, DateTimeOffset CreatedAt);

    private sealed record SendReplyRequest(string? Body, string? CannedReplyName);

    private sealed record CannedReplyResponse(Guid Id, string Name, string Body);

    private sealed record SystemRecordSummary(List<SystemRecordLead> Leads, List<SystemRecordAppointment> Appointments);

    private sealed record SystemRecordLead(Guid Id, string Name, string ServiceType, string Status, DateTimeOffset CreatedAt, string? Message);

    private sealed record SystemRecordAppointment(
        Guid Id,
        string ServiceType,
        string Status,
        string Address,
        DateTimeOffset WindowStart,
        DateTimeOffset WindowEnd,
        string? LidOrPanelLocation,
        string? GateCode,
        bool? HasPets,
        string? ParkingNotes);
}
