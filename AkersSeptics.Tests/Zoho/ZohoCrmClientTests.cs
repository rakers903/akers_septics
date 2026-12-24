using System.Net;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Integrations.Zoho;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Tests.Zoho;

/// <summary>
/// Covers <see cref="ZohoCrmClient.GetAvailabilityAsync"/> and
/// <see cref="ZohoCrmClient.CreateOrUpdateJobAsync"/> against the real,
/// documented Zoho FSM request/response shapes captured in
/// zoho-credential-retrofit-roadmap.md Step 2 — not the original guessed
/// placeholder paths/fields.
/// </summary>
public class ZohoCrmClientTests
{
    private static ZohoCrmClient CreateClient(FakeHttpMessageHandler handler, ZohoOptions? options = null)
    {
        options ??= new ZohoOptions
        {
            FsmAvailabilityApiAvailable = true,
            FsmTerritoryId = "territory-1",
        };

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(options.CrmBaseUrl) };
        return new ZohoCrmClient(httpClient, Options.Create(options), NullLogger<ZohoCrmClient>.Instance);
    }

    [Fact]
    public async Task GetAvailabilityAsync_FlagDisabled_ReturnsEmptyWithoutCallingHttp()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var client = CreateClient(handler, new ZohoOptions { FsmAvailabilityApiAvailable = false, FsmTerritoryId = "territory-1" });

        var slots = await client.GetAvailabilityAsync("12345", DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today).AddDays(1));

        Assert.Empty(slots);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GetAvailabilityAsync_NoTerritoryConfigured_ReturnsEmptyWithoutCallingHttp()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var client = CreateClient(handler, new ZohoOptions { FsmAvailabilityApiAvailable = true, FsmTerritoryId = "" });

        var slots = await client.GetAvailabilityAsync("12345", DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today).AddDays(1));

        Assert.Empty(slots);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GetAvailabilityAsync_Enabled_ParsesRealFsmResponseShape()
    {
        const string responseBody = """
        {
            "data": [
                {
                    "Service_Resources": {
                        "Type": "Agent",
                        "Time_Slots": [
                            { "start_time": "2026-01-01T09:00:00+00:00", "end_time": "2026-01-01T10:30:00+00:00" },
                            { "start_time": "2026-01-01T10:30:00+00:00", "end_time": "2026-01-01T12:00:00+00:00" }
                        ],
                        "id": "res-1",
                        "Name": "Tech One"
                    }
                },
                {
                    "Service_Resources": {
                        "Type": "Agent",
                        "Time_Slots": [
                            { "start_time": "2026-01-01T09:00:00+00:00", "end_time": "2026-01-01T10:30:00+00:00" }
                        ],
                        "id": "res-2",
                        "Name": "Tech Two"
                    }
                }
            ],
            "info": { "count": 2 }
        }
        """;
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, responseBody);
        var client = CreateClient(handler);

        var slots = await client.GetAvailabilityAsync("12345", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        // The duplicate 9:00-10:30 window from two different technicians
        // collapses into a single bookable slot for the picker.
        Assert.Equal(2, slots.Count);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task GetAvailabilityAsync_RangeOverTwoDays_SplitsIntoFortyEightHourChunks()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data":[]}""");
        var client = CreateClient(handler);

        await client.GetAvailabilityAsync("12345", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 15));

        // 14-day range / 48h chunks => 7 requests.
        Assert.Equal(7, handler.CallCount);
    }

    [Fact]
    public async Task GetAvailabilityAsync_RequestUsesFsmTerritoryIdAndDateTimeRange()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        var handler = new FakeHttpMessageHandler(request =>
        {
            capturedRequest = request;
            capturedBody = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[]}"""),
            };
        });
        var client = CreateClient(handler);

        await client.GetAvailabilityAsync("12345", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.NotNull(capturedRequest);
        Assert.Equal("https://www.zohoapis.com/fsm/v1/Service_Resources/Available_TimeSlots", capturedRequest!.RequestUri!.ToString());
        Assert.Contains("\"territory\"", capturedBody);
        Assert.Contains("territory-1", capturedBody);
    }

    [Fact]
    public async Task GetAvailabilityAsync_RequestUsesBusinessTimeZoneOffsetNotLiteralUtc()
    {
        // Regression test for the second real-booking timezone bug
        // (Features/docs/zoho-timezone-bug-PAUSED.md, "3-4 am -> Dec 23
        // 9-10 PM" repro): the previous implementation appended a literal
        // "Z" (UTC) suffix to the request's date_time_range, mislabeling
        // the business's own local calendar-day boundaries as UTC instants.
        // Zoho's FSM org is configured in the business's real local
        // timezone (Central, UTC-6 in winter), so the request must carry
        // that real offset instead of "Z"/"+00:00".
        string? capturedBody = null;
        var handler = new FakeHttpMessageHandler(request =>
        {
            capturedBody = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[]}"""),
            };
        });
        var client = CreateClient(handler);

        await client.GetAvailabilityAsync("12345", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.NotNull(capturedBody);
        // Central is UTC-6 in January (CST, outside DST).
        Assert.Contains("2026-01-01T00:00:00-06:00", capturedBody);
        Assert.DoesNotContain("Z\"", capturedBody);
        Assert.DoesNotContain("+00:00", capturedBody);
    }

    [Fact]
    public async Task GetAvailabilityAsync_HttpFailure_FailsSoftReturnsEmpty()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.InternalServerError, "boom");
        var client = CreateClient(handler);

        var slots = await client.GetAvailabilityAsync("12345", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.Empty(slots);
    }

    private static CrmJob BuildMaintenanceJob() => new(
        MarkateJobId: null,
        CustomerId: "cust-1",
        ServiceType: "MaintenanceContractMeeting",
        Description: "Septic maintenance contract meeting",
        WindowStart: new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        WindowEnd: new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero),
        Status: "Requested",
        Name: "Jane Homeowner",
        Phone: "5551234567",
        Email: "jane@example.com",
        Address: "123 Main St",
        ServiceAreaZip: "12345");

    private static ZohoOptions MaintenanceOptions() => new()
    {
        FsmTerritoryId = "territory-1",
        FsmMaintenanceServiceId = "svc-maintenance-1",
    };

    [Fact]
    public async Task CreateOrUpdateJobAsync_NoServiceIdConfigured_FailsSoftWithoutCallingHttp()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var client = CreateClient(handler, new ZohoOptions { FsmTerritoryId = "territory-1" });

        var result = await client.CreateOrUpdateJobAsync(BuildMaintenanceJob());

        Assert.False(result.Success);
        Assert.Contains("FsmMaintenanceServiceId", result.Error);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task CreateOrUpdateJobAsync_OrchestratesContactWorkOrderAndServiceAppointment()
    {
        var requests = new List<(HttpMethod Method, string Url, string? Body)>();
        var handler = new FakeHttpMessageHandler(request =>
        {
            var body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            requests.Add((request.Method, request.RequestUri!.ToString(), body));

            // Confirmed against the real sandbox (2026-12-24): Contacts'
            // create response is module-wrapped — data.Contacts[0].id, with
            // data an *object* keyed by module name, not an array.
            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Contacts"))
            {
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        """{"result":"success","code":"SUCCESS","data":{"Contacts":[{"id":"contact-1","TabName":"Contacts"}]},"status":"success"}"""),
                };
            }

            // Confirmed against the real sandbox (2026-12-24): the Contact
            // lookup GET also wraps "data" in a single-element array, not a
            // plain object — the same array-wrapping bug pattern as the
            // Contact create response, just at this later step.
            if (request.Method == HttpMethod.Get && request.RequestUri!.ToString().Contains("Contacts/contact-1"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"data":[{"Service_Address":{"id":"svc-addr-1"},"Billing_Address":{"id":"bill-addr-1"}}]}"""),
                };
            }

            // Work_Orders is assumed to mirror the same module-wrapped shape
            // as Contacts, pending a real-sandbox confirmation of its own.
            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Work_Orders"))
            {
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        """{"data":{"Work_Orders":[{"id":"wo-1","Service_Line_Items":[{"id":"line-1"}]}]}}"""),
                };
            }

            // Service_Appointments is confirmed flat (data[0].id).
            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Service_Appointments"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"sa-123","TabName":"ServiceAppointments"}]}"""),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var client = CreateClient(handler, MaintenanceOptions());

        var result = await client.CreateOrUpdateJobAsync(BuildMaintenanceJob());

        Assert.True(result.Success);
        Assert.Equal("sa-123", result.RemoteId);
        Assert.Equal(4, requests.Count);
        Assert.Contains(requests, r => r.Method == HttpMethod.Post && r.Url.EndsWith("Contacts"));
        Assert.Contains(requests, r => r.Method == HttpMethod.Get && r.Url.Contains("Contacts/contact-1"));
        Assert.Contains(requests, r => r.Method == HttpMethod.Post && r.Url.EndsWith("Work_Orders"));

        var workOrderRequest = requests.First(r => r.Url.EndsWith("Work_Orders"));
        // Per Zoho's published "Create a Work Order" docs, Contact and each
        // line item's Service are plain string IDs, not {"id": "..."}
        // objects — only Service_Address/Billing_Address are object-wrapped.
        Assert.Contains("\"Contact\":\"contact-1\"", workOrderRequest.Body);
        Assert.Contains("\"id\":\"svc-addr-1\"", workOrderRequest.Body);
        Assert.Contains("\"id\":\"bill-addr-1\"", workOrderRequest.Body);
        Assert.Contains("\"Service\":\"svc-maintenance-1\"", workOrderRequest.Body);

        var appointmentRequest = requests.First(r => r.Url.EndsWith("Service_Appointments"));
        Assert.Contains("\"$Service_Line_Items\"", appointmentRequest.Body);
        Assert.Contains("line-1", appointmentRequest.Body);
    }

    [Fact]
    public async Task CreateOrUpdateJobAsync_ContactCreateResponseNestsIdUnderDetails_StillParsesId()
    {
        var requests = new List<(HttpMethod Method, string Url)>();
        var handler = new FakeHttpMessageHandler(request =>
        {
            requests.Add((request.Method, request.RequestUri!.ToString()));

            // Zoho's v2 CRM-style "Insert Records" response shape: the id is
            // nested under data[0].details.id rather than directly on
            // data[0].id.
            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Contacts"))
            {
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        """{"data":[{"code":"SUCCESS","details":{"id":"contact-1"}}]}"""),
                };
            }

            if (request.Method == HttpMethod.Get && request.RequestUri!.ToString().Contains("Contacts/contact-1"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"data":{"Service_Address":{"id":"svc-addr-1"},"Billing_Address":{"id":"bill-addr-1"}}}"""),
                };
            }

            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Work_Orders"))
            {
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        """{"data":[{"code":"SUCCESS","details":{"id":"wo-1","Service_Line_Items":[{"id":"line-1"}]}}]}"""),
                };
            }

            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Service_Appointments"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"sa-123"}]}"""),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var client = CreateClient(handler, MaintenanceOptions());

        var result = await client.CreateOrUpdateJobAsync(BuildMaintenanceJob());

        Assert.True(result.Success);
        Assert.Equal("sa-123", result.RemoteId);
        Assert.Contains(requests, r => r.Method == HttpMethod.Get && r.Url.Contains("Contacts/contact-1"));
    }

    [Fact]
    public async Task CreateOrUpdateJobAsync_WorkOrderCreateOmitsLineItems_FallsBackToGetLookup()
    {
        var requests = new List<(HttpMethod Method, string Url)>();
        var handler = new FakeHttpMessageHandler(request =>
        {
            requests.Add((request.Method, request.RequestUri!.ToString()));

            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Contacts"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"contact-1"}]}"""),
                };
            }

            if (request.Method == HttpMethod.Get && request.RequestUri!.ToString().Contains("Contacts/contact-1"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"data":{"Service_Address":{"id":"svc-addr-1"},"Billing_Address":{"id":"bill-addr-1"}}}"""),
                };
            }

            // Create response omits Service_Line_Items (only echoes the id).
            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Work_Orders"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"wo-1"}]}"""),
                };
            }

            if (request.Method == HttpMethod.Get && request.RequestUri!.ToString().Contains("Work_Orders/wo-1"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":{"Service_Line_Items":[{"id":"line-1"}]}}"""),
                };
            }

            if (request.Method == HttpMethod.Post && request.RequestUri!.ToString().EndsWith("Service_Appointments"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"sa-123"}]}"""),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var client = CreateClient(handler, MaintenanceOptions());

        var result = await client.CreateOrUpdateJobAsync(BuildMaintenanceJob());

        Assert.True(result.Success);
        Assert.Equal("sa-123", result.RemoteId);
        Assert.Contains(requests, r => r.Method == HttpMethod.Get && r.Url.Contains("Work_Orders/wo-1"));
    }

    [Fact]
    public async Task CreateOrUpdateJobAsync_ContactCreationFails_FailsSoftWithoutThrowing()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.BadRequest, """{"code":"MANDATORY_NOT_FOUND"}""");
        var client = CreateClient(handler, MaintenanceOptions());

        var result = await client.CreateOrUpdateJobAsync(BuildMaintenanceJob());

        Assert.False(result.Success);
        Assert.Contains("Contact creation returned 400", result.Error);
        Assert.Equal(1, handler.CallCount);
    }
}
