using System.Net.Http.Json;
using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// Zoho adapter for <see cref="ICrmClient"/>, implemented the same way as
/// <see cref="AkersSeptics.Integrations.Markate.MarkateCrmClient"/> so it is
/// a drop-in replacement behind the same interface — no caller changes
/// required either way (see docs/zoho-discovery-spike.md).
///
/// Mapping: customers/leads -> Zoho CRM (Contacts/Leads modules); jobs and
/// availability -> Zoho FSM (Field Service Management), which is the Zoho
/// product that actually covers scheduling/dispatch (Zoho CRM alone does
/// not); contracts -> Zoho Books (invoices/estimates), handled via the FSM
/// placeholder below until the Books object is confirmed. Every call fails
/// soft (returns <see cref="CrmWriteResult.Failed"/> rather than throwing
/// for HTTP-layer errors) so the outbox can retry instead of losing the write.
/// </summary>
public class ZohoCrmClient : ICrmClient
{
    // Zoho CRM's REST API requires exact PascalCase/underscore field names
    // (e.g. "Last_Name", "Mailing_Street") as documented per module. The
    // default System.Text.Json options used by PostAsJsonAsync when none are
    // supplied apply JsonSerializerDefaults.Web (camelCase), which silently
    // renames every anonymous-object property and causes Zoho to reject the
    // write with MANDATORY_NOT_FOUND even though the payload "looks" correct
    // in C#. Passing these explicit options (no naming policy) preserves the
    // literal property names declared below.
    private static readonly JsonSerializerOptions ZohoJsonOptions = new();

    /// <summary>
    /// Business's real local timezone (Central). Root cause of a second,
    /// distinct real-booking bug (2026-12-24, see
    /// Features/docs/zoho-timezone-bug-PAUSED.md): <see cref="GetAvailabilityAsync"/>
    /// previously tagged the `date_time_range.start`/`.end` request fields
    /// with a literal 'Z' (UTC) suffix to satisfy Zoho's ISO8601 validation,
    /// even though `from`/`to` represent the business's own local calendar
    /// days. Zoho's FSM schedules/resources are configured in the org's real
    /// local timezone, so a UTC-mislabeled search window caused Zoho to
    /// return/echo real time slots whose wall-clock numbers were actually
    /// Central-local hours mistagged as +00:00 — that bad offset then
    /// propagated untouched through slot selection all the way to
    /// `Scheduled_Start_Date_Time`, producing a shifted-by-6-hours (and,
    /// depending on the hour, a day-earlier) appointment in Zoho — e.g. a
    /// customer picking "3-4 am" (really a UTC-mistagged 3 AM Central slot)
    /// landed as "9-10 PM the previous day" once Zoho correctly converted
    /// the UTC-tagged instant back to its own Central display timezone. Same
    /// IANA id used in <c>SchedulingFlow.razor.cs</c>'s own
    /// <c>BusinessTimeZone</c> fix, for cross-platform CST/CDT-safe
    /// resolution via <see cref="TimeZoneInfo.GetUtcOffset(DateTime)"/>.
    /// </summary>
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    private readonly HttpClient _httpClient;
    private readonly ZohoOptions _options;
    private readonly ILogger<ZohoCrmClient> _logger;

    public ZohoCrmClient(HttpClient httpClient, IOptions<ZohoOptions> options, ILogger<ZohoCrmClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(_options.CrmBaseUrl);
        }

        // Authorization header is attached per-request by ZohoAuthHandler
        // (wired via AddHttpMessageHandler in ServiceCollectionExtensions),
        // which asks IZohoTokenProvider for a current token rather than
        // this constructor setting a static header that would go stale
        // after the token's ~1 hour lifetime.
    }

    public Task<CrmWriteResult> UpsertCustomerAsync(CrmCustomer customer, CancellationToken cancellationToken = default) =>
        PostAsync(
            "Contacts",
            new
            {
                data = new[]
                {
                    new
                    {
                        Last_Name = customer.Name,
                        Phone = customer.Phone,
                        Email = customer.Email,
                        Mailing_Street = customer.ServiceAddress,
                    },
                },
            },
            cancellationToken);

    public Task<CrmWriteResult> CreateLeadAsync(CrmLead lead, CancellationToken cancellationToken = default) =>
        PostAsync(
            "Leads",
            new
            {
                data = new[]
                {
                    new
                    {
                        Last_Name = lead.Name,
                        Phone = lead.Phone,
                        Email = lead.Email,
                        Lead_Source = lead.Source,
                        Description = lead.Notes,
                    },
                },
            },
            cancellationToken);

    /// <summary>
    /// Orchestrates the real 4-call chain Zoho FSM requires to book a
    /// Service Appointment (zoho-credential-retrofit-roadmap.md Step 2,
    /// "Paused here" plan, executed): Create Contact -> Get Contact (to
    /// read back its real Service_Address/Billing_Address record ids) ->
    /// Create Work Order (carrying the mandatory Service_Line_Items) ->
    /// Create Service Appointment (referencing that Work Order's line item
    /// via $Service_Line_Items — the field confirmed missing/mandatory by
    /// the real sandbox's MANDATORY_NOT_FOUND error). Any step failing
    /// returns CrmWriteResult.Failed (never throws) so the outbox retries
    /// the whole chain.
    ///
    /// Known idempotency limitation (accepted for now, per the plan): a
    /// naive outbox retry re-runs all 4 calls and will create duplicate
    /// Contacts/Work Orders on each attempt. Caching intermediate ids (e.g.
    /// on Appointment) to resume from the last successful step is a
    /// possible future improvement, not implemented here.
    /// </summary>
    public async Task<CrmWriteResult> CreateOrUpdateJobAsync(CrmJob job, CancellationToken cancellationToken = default)
    {
        var serviceId = job.ServiceType switch
        {
            "MaintenanceContractMeeting" => _options.FsmMaintenanceServiceId,
            "RepairDiagnostic" => _options.FsmRepairDiagnosticServiceId,
            _ => string.Empty,
        };

        if (string.IsNullOrEmpty(serviceId))
        {
            return CrmWriteResult.Failed(
                $"No Zoho FSM Service_And_Parts id configured for job service type '{job.ServiceType}' " +
                "(see ZohoOptions.FsmMaintenanceServiceId/FsmRepairDiagnosticServiceId).");
        }

        try
        {
            var (contactId, contactError) = await CreateContactAsync(job, cancellationToken);
            if (contactError is not null)
            {
                return CrmWriteResult.Failed(contactError);
            }

            var (serviceAddressId, billingAddressId, addressError) = await GetContactAddressesAsync(contactId!, cancellationToken);
            if (addressError is not null)
            {
                return CrmWriteResult.Failed(addressError);
            }

            var (workOrderLineItemId, workOrderError) = await CreateWorkOrderAsync(
                job, contactId!, serviceAddressId!, billingAddressId!, serviceId, cancellationToken);
            if (workOrderError is not null)
            {
                return CrmWriteResult.Failed(workOrderError);
            }

            // Final call: Zoho FSM's real "Create a Service Appointment"
            // response shape is a flat data[].id (see PostFsmAsync), unlike
            // the nested data.<Module>[0].id shape Contacts/Work_Orders use.
            var appointmentEntry = new Dictionary<string, object?>
            {
                ["Summary"] = string.IsNullOrWhiteSpace(job.Description) ? job.ServiceType : job.Description,
                ["Scheduled_Start_Date_Time"] = job.WindowStart,
                ["Scheduled_End_Date_Time"] = job.WindowEnd,
                ["$Service_Line_Items"] = new[] { workOrderLineItemId },
            };
            if (!string.IsNullOrEmpty(_options.FsmTerritoryId))
            {
                appointmentEntry["Territory"] = _options.FsmTerritoryId;
            }

            return await PostFsmAsync(
                "Service_Appointments",
                new { data = new[] { appointmentEntry } },
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho FSM Contact->Work Order->Service Appointment chain failed");
            return CrmWriteResult.Failed(ex.Message);
        }
    }

    public Task<CrmWriteResult> CreateOrUpdateContractAsync(CrmContract contract, CancellationToken cancellationToken = default) =>
        // Routed through Zoho's FSM "Contracts" placeholder for now; see
        // ZohoBooksPaymentProvider for the payment side of this flow.
        // Production wiring should confirm whether Books "estimates" or
        // "invoices" is the right object for a maintenance contract.
        PostFsmAsync(
            "Contracts",
            new
            {
                customerId = contract.CustomerId,
                planCatalogId = contract.PlanCatalogId,
                priceCents = contract.PriceCents,
                paymentReference = contract.PaymentReference,
                status = contract.Status,
            },
            cancellationToken);

    /// <summary>
    /// Logs a text message as a Note on the customer's Zoho CRM record —
    /// history/reporting copy only (Features/06.02; the live working thread
    /// is the staff Blazor inbox, not Zoho). Zoho's "Search Records" API
    /// (<c>GET Contacts/search?phone=...</c>, falling back to
    /// <c>GET Leads/search?phone=...</c>) is used to resolve a phone number
    /// to a record id, then <c>POST &lt;Module&gt;/{id}/Notes</c> attaches the
    /// note. This exact shape is unconfirmed against a live sandbox (unlike
    /// Contacts/Leads/FSM above) — same caveat as <see cref="CreateOrUpdateContractAsync"/>.
    /// Fails soft (never throws) if no matching record is found, since an
    /// unmatched inbound number from a brand-new customer is an expected,
    /// non-error case, not a write failure to retry.
    /// </summary>
    public async Task<CrmWriteResult> LogTextMessageAsync(CrmTextMessageLog log, CancellationToken cancellationToken = default)
    {
        try
        {
            var match = await SearchByPhoneAsync("Contacts", log.CustomerPhone, cancellationToken)
                ?? await SearchByPhoneAsync("Leads", log.CustomerPhone, cancellationToken);

            if (match is null)
            {
                return CrmWriteResult.Ok(string.Empty);
            }

            var (module, recordId) = match.Value;
            var note = new
            {
                data = new[]
                {
                    new
                    {
                        Note_Title = $"Text message ({log.Direction})",
                        Note_Content = $"[{log.SentAt:yyyy-MM-dd HH:mm} UTC] {log.Direction}: {log.Body}",
                        Parent_Id = recordId,
                        se_module = module,
                    },
                },
            };

            return await PostAsync("Notes", note, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho CRM text-message logging failed for {Phone}", log.CustomerPhone);
            return CrmWriteResult.Failed(ex.Message);
        }
    }

    /// <summary>
    /// Resolves a phone number to a record id within <paramref name="module"/>
    /// ("Contacts" or "Leads"), or null if no match is found. Treats a 204 (no
    /// content — Zoho's documented "no records found" response for search
    /// endpoints), an empty body, or an unparseable body all as "no match"
    /// rather than throwing, since "this phone number isn't in Zoho yet" is
    /// an expected outcome for a first-time texter, not a write failure that
    /// should retry.
    /// </summary>
    private async Task<(string Module, string RecordId)?> SearchByPhoneAsync(string module, string phone, CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetAsync($"{module}/search?phone={Uri.EscapeDataString(phone)}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var id = ExtractCreatedId(doc.RootElement, module);
            return string.IsNullOrEmpty(id) ? null : (module, id);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Zoho CRM {Module} phone search returned an unparseable body; treating as no match", module);
            return null;
        }
    }

    public async Task<IReadOnlyList<CrmAvailabilitySlot>> GetAvailabilityAsync(
        string serviceAreaZip,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        // The confirmed, real endpoint is Zoho FSM's "Fetch Available Time
        // Slots" API (POST fsm/v1/Service_Resources/Available_TimeSlots),
        // not the originally-guessed GET .../availability path, which does
        // not exist. That real API has no notion of a ZIP code at all — it
        // scopes availability by a Service Territory ID instead, so
        // serviceAreaZip can't be forwarded as a filter today. Until the
        // sandbox org's territory-to-ZIP mapping is confirmed (see
        // zoho-credential-retrofit-roadmap.md Step 2), this requires
        // FsmTerritoryId to be configured as well as the availability flag,
        // and effectively returns availability for that one configured
        // territory regardless of which ZIP was requested.
        if (!_options.FsmAvailabilityApiAvailable || string.IsNullOrEmpty(_options.FsmTerritoryId))
        {
            return [];
        }

        try
        {
            // Zoho requires the end date/time to fall within 48 hours of the
            // start, so a multi-day `from`/`to` range (the Schedule page
            // requests up to 14 days) must be split into 48-hour chunks and
            // the results concatenated.
            var slots = new List<CrmAvailabilitySlot>();
            var chunkStart = from.ToDateTime(TimeOnly.MinValue);
            var rangeEnd = to.ToDateTime(TimeOnly.MinValue);

            while (chunkStart < rangeEnd)
            {
                var chunkEnd = chunkStart.AddHours(48) < rangeEnd ? chunkStart.AddHours(48) : rangeEnd;

                // Zoho's "Fetch Available Time Slots" API validates this
                // against ISO8601 and rejects a bare "yyyy-MM-ddTHH:mm:ss"
                // (no offset/zone designator) with INVALID_DATA "Start Date
                // should be in ISO8601 format" — confirmed against the real
                // sandbox (zoho-credential-retrofit-roadmap.md Step 2). The
                // *previous* fix appended a literal "Z" (UTC) suffix to
                // satisfy that validation, which was itself a second,
                // distinct timezone bug: `chunkStart`/`chunkEnd` are the
                // business's own local calendar-day boundaries (from the
                // Schedule page's `from`/`to` DateOnly range), not UTC
                // instants, and Zoho's FSM schedules/resources are
                // configured in the org's real local timezone (Central).
                // Tagging them as UTC caused Zoho to search/return slots
                // whose wall-clock hours were really Central but mislabeled
                // +00:00, which then rode untouched all the way to
                // Scheduled_Start_Date_Time (Features/docs/
                // zoho-timezone-bug-PAUSED.md's "3-4 am -> Dec 23 9-10 PM"
                // repro). Tagging with the business's actual UTC offset
                // (same BusinessTimeZone/GetUtcOffset pattern already used
                // in SchedulingFlow.razor.cs's fallback-picker fix) makes
                // the search window — and therefore every slot Zoho returns
                // — carry the correct offset end to end.
                var startOffset = BusinessTimeZone.GetUtcOffset(chunkStart);
                var endOffset = BusinessTimeZone.GetUtcOffset(chunkEnd);

                var response = await _httpClient.PostAsJsonAsync(
                    $"{_options.FsmBaseUrl}Service_Resources/Available_TimeSlots",
                    new
                    {
                        date_time_range = new
                        {
                            start = new DateTimeOffset(chunkStart, startOffset).ToString("yyyy-MM-dd'T'HH:mm:sszzz"),
                            end = new DateTimeOffset(chunkEnd, endOffset).ToString("yyyy-MM-dd'T'HH:mm:sszzz"),
                        },
                        territory = new { id = _options.FsmTerritoryId },
                    },
                    ZohoJsonOptions,
                    cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogWarning(
                        "Zoho FSM availability lookup returned {StatusCode} for ZIP {Zip}: {Detail}",
                        (int)response.StatusCode,
                        serviceAreaZip,
                        detail);
                    return [];
                }

                var result = await response.Content.ReadFromJsonAsync<ZohoAvailabilityResponse>(cancellationToken: cancellationToken);
                if (result?.Data is not null)
                {
                    slots.AddRange(result.Data
                        .SelectMany(entry => entry.Service_Resources?.TimeSlots ?? [])
                        .Select(slot => new CrmAvailabilitySlot(slot.StartTime, slot.EndTime, null)));
                }

                chunkStart = chunkEnd;
            }

            // Multiple technicians can share an identical open window — the
            // Schedule page's picker only needs distinct bookable windows,
            // not a per-technician breakdown.
            return slots
                .DistinctBy(s => (s.WindowStart, s.WindowEnd))
                .OrderBy(s => s.WindowStart)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho FSM availability lookup failed for ZIP {Zip}", serviceAreaZip);
            return [];
        }
    }

    /// <summary>
    /// Step 1 of <see cref="CreateOrUpdateJobAsync"/>: POST fsm/v1/Contacts.
    /// Response shape per the real API docs is nested under the module name
    /// (data.Contacts[0].id), unlike Service_Appointments' flat data[].id.
    /// </summary>
    private async Task<(string? ContactId, string? Error)> CreateContactAsync(CrmJob job, CancellationToken cancellationToken)
    {
        var contactPayload = new
        {
            data = new[]
            {
                new
                {
                    Last_Name = string.IsNullOrWhiteSpace(job.Name) ? job.CustomerId : job.Name,
                    Email = job.Email,
                    Phone = job.Phone,
                    Service_Address = new
                    {
                        Address_Name = "Service Address",
                        Street_1 = job.Address,
                        Zip_Code = job.ServiceAreaZip,
                        // Confirmed against Zoho's published "Create a Contact"
                        // API docs (fetched 2026-12-24): the sample input's
                        // Service_Address.Territory is a plain string ID, not
                        // an {"id": "..."} object. Did not block Contact
                        // creation in the real sandbox (already confirmed
                        // working), but corrected here for consistency with
                        // the documented shape and to avoid a latent bug.
                        Territory = string.IsNullOrEmpty(_options.FsmTerritoryId) ? null : _options.FsmTerritoryId,
                    },
                    Billing_Address = "$SUBLOOKUP_Service_Address",
                },
            },
        };

        var response = await _httpClient.PostAsJsonAsync($"{_options.FsmBaseUrl}Contacts", contactPayload, ZohoJsonOptions, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return (null, $"Zoho FSM Contact creation returned {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var contactId = ExtractCreatedId(doc.RootElement, "Contacts");
        if (string.IsNullOrEmpty(contactId))
        {
            _logger.LogWarning(
                "Zoho FSM Contact creation returned {StatusCode} but no id could be parsed from the body: {Body}",
                (int)response.StatusCode,
                body);
            return (null, "Zoho FSM Contact creation did not return an id.");
        }

        return (contactId, null);
    }

    /// <summary>
    /// Step 2 of <see cref="CreateOrUpdateJobAsync"/>: GET fsm/v1/Contacts/{id}
    /// to read back the Contact's real address-record ids (distinct from the
    /// inline address fields used at create time) — these are what the Work
    /// Order's Service_Address/Billing_Address inputs require.
    /// </summary>
    private async Task<(string? ServiceAddressId, string? BillingAddressId, string? Error)> GetContactAddressesAsync(
        string contactId, CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetAsync($"{_options.FsmBaseUrl}Contacts/{contactId}", cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return (null, null, $"Zoho FSM Contact lookup returned {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var root = UnwrapSingleRecord(doc.RootElement);
        var serviceAddressId = TryGetId(root, "Service_Address");
        var billingAddressId = TryGetId(root, "Billing_Address");

        if (string.IsNullOrEmpty(serviceAddressId) || string.IsNullOrEmpty(billingAddressId))
        {
            _logger.LogWarning(
                "Zoho FSM Contact lookup returned {StatusCode} but Service_Address/Billing_Address ids could not be parsed from the body: {Body}",
                (int)response.StatusCode,
                body);
            return (null, null, "Zoho FSM Contact lookup did not return Service_Address/Billing_Address ids.");
        }

        return (serviceAddressId, billingAddressId, null);
    }

    /// <summary>
    /// Zoho FSM's "get a single record" endpoints have been observed in the
    /// real sandbox to wrap the record in a <c>data</c> property that may
    /// itself be either a plain object (<c>{"data":{...}}</c>) or a
    /// single-element array (<c>{"data":[{...}]}</c>, confirmed for the
    /// Contact lookup — the same `GET`-single-record shape used elsewhere in
    /// Zoho's platform). This normalizes either shape down to the record
    /// object itself so downstream field reads don't need to care which one
    /// a given endpoint uses.
    /// </summary>
    private static JsonElement UnwrapSingleRecord(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data))
        {
            return root;
        }

        if (data.ValueKind == JsonValueKind.Array)
        {
            return data.GetArrayLength() > 0 ? data[0] : data;
        }

        return data;
    }

    /// <summary>
    /// Step 3 of <see cref="CreateOrUpdateJobAsync"/>: POST fsm/v1/Work_Orders,
    /// carrying the mandatory Service_Line_Items. Returns the created line
    /// item's id, which the final Service Appointment call references via
    /// $Service_Line_Items.
    /// </summary>
    private async Task<(string? LineItemId, string? Error)> CreateWorkOrderAsync(
        CrmJob job, string contactId, string serviceAddressId, string billingAddressId, string serviceId, CancellationToken cancellationToken)
    {
        var workOrderPayload = new
        {
            data = new[]
            {
                new
                {
                    Summary = string.IsNullOrWhiteSpace(job.Description) ? job.ServiceType : job.Description,
                    Type = "Service",
                    // Confirmed against Zoho's published "Create a Work Order"
                    // API docs (fetched 2026-12-24): the sample input sends
                    // Contact, Territory, and each line item's Service as
                    // plain string IDs, NOT {"id": "..."} objects — only
                    // Service_Address/Billing_Address are object-wrapped.
                    // The prior object-wrapped Contact/Territory/Service
                    // values caused Zoho to reject the write with
                    // INVALID_DATA "Error while populating missing fields
                    // for line Item" / "Unable to Update Grand Total" (it
                    // couldn't resolve the Service reference to auto-populate
                    // the line item's price).
                    Contact = contactId,
                    Service_Address = new { id = serviceAddressId },
                    Billing_Address = new { id = billingAddressId },
                    Territory = string.IsNullOrEmpty(_options.FsmTerritoryId) ? null : _options.FsmTerritoryId,
                    Company = (object?)null,
                    Service_Line_Items = new[]
                    {
                        new { Service = serviceId, Quantity = 1, Sequence = 1 },
                    },
                },
            },
        };

        var response = await _httpClient.PostAsJsonAsync($"{_options.FsmBaseUrl}Work_Orders", workOrderPayload, ZohoJsonOptions, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return (null, $"Zoho FSM Work Order creation returned {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var lineItemId = ExtractWorkOrderLineItemId(doc.RootElement);
        if (!string.IsNullOrEmpty(lineItemId))
        {
            return (lineItemId, null);
        }

        // Fall back to a GET if the create response didn't inline the
        // Service_Line_Items (some Zoho create APIs only echo back the
        // record id, not every nested related list) — same pattern used
        // for Contact's Service_Address/Billing_Address ids.
        var workOrderId = ExtractCreatedId(doc.RootElement, "Work_Orders");
        if (string.IsNullOrEmpty(workOrderId))
        {
            _logger.LogWarning(
                "Zoho FSM Work Order creation returned {StatusCode} but no id/Service_Line_Items could be parsed from the body: {Body}",
                (int)response.StatusCode,
                body);
            return (null, "Zoho FSM Work Order creation did not return an id or Service_Line_Items.");
        }

        var getResponse = await _httpClient.GetAsync($"{_options.FsmBaseUrl}Work_Orders/{workOrderId}", cancellationToken);
        var getBody = await getResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!getResponse.IsSuccessStatusCode)
        {
            return (null, $"Zoho FSM Work Order lookup (for Service_Line_Items) returned {(int)getResponse.StatusCode}: {getBody}");
        }

        using var getDoc = JsonDocument.Parse(getBody);
        var root = UnwrapSingleRecord(getDoc.RootElement);
        var followUpLineItemId = root.TryGetProperty("Service_Line_Items", out var followUpItems) &&
                                  followUpItems.ValueKind == JsonValueKind.Array &&
                                  followUpItems.GetArrayLength() > 0 &&
                                  followUpItems[0].TryGetProperty("id", out var followUpIdEl) &&
                                  followUpIdEl.ValueKind == JsonValueKind.String
            ? followUpIdEl.GetString()
            : null;

        if (string.IsNullOrEmpty(followUpLineItemId))
        {
            _logger.LogWarning(
                "Zoho FSM Work Order lookup returned {StatusCode} but no Service_Line_Items id could be parsed from the body: {Body}",
                (int)getResponse.StatusCode,
                getBody);
            return (null, "Zoho FSM Work Order lookup did not return a Service_Line_Items id.");
        }

        return (followUpLineItemId, null);
    }

    /// <summary>
    /// Extracts the created record's id from a Zoho FSM create response.
    /// Confirmed against the real sandbox that different FSM modules use
    /// genuinely different shapes for the *same* "create a record" action:
    /// <list type="bullet">
    /// <item><description>Contacts (confirmed 2026-12-24 via real sandbox
    /// log): <c>{"data":{"&lt;moduleName&gt;":[{"id":"...", ...}]}}</c> —
    /// <c>data</c> is an *object* keyed by the module name, not an array.</description></item>
    /// <item><description>Service_Appointments (confirmed earlier): <c>{"data":[{"id":"...", ...}]}</c>
    /// — <c>data</c> is a flat array.</description></item>
    /// <item><description>Not yet observed for real, but some Zoho APIs use
    /// <c>{"data":[{"details":{"id":"...", ...}}]}</c> (v2 CRM-style "Insert
    /// Records") — kept as a fallback in case Work_Orders or another module
    /// turns out to use it.</description></item>
    /// </list>
    /// <paramref name="moduleName"/> is tried first (matching the confirmed
    /// Contacts shape); the other two shapes are tried regardless so this
    /// works even if a module's shape changes or wasn't predicted correctly.
    /// </summary>
    private static string? ExtractCreatedId(JsonElement root, string moduleName)
    {
        if (!root.TryGetProperty("data", out var data))
        {
            return null;
        }

        // Shape 1 (confirmed, Contacts): data.<moduleName>[0].id.
        if (data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty(moduleName, out var moduleArray) &&
            moduleArray.ValueKind == JsonValueKind.Array &&
            moduleArray.GetArrayLength() > 0 &&
            moduleArray[0].TryGetProperty("id", out var moduleIdEl) &&
            moduleIdEl.ValueKind == JsonValueKind.String)
        {
            return moduleIdEl.GetString();
        }

        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
        {
            return null;
        }

        var entry = data[0];

        // Shape 2 (confirmed, Service_Appointments): data[0].id.
        if (entry.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
        {
            return idEl.GetString();
        }

        // Shape 3 (unconfirmed fallback): data[0].details.id.
        if (entry.TryGetProperty("details", out var details) &&
            details.TryGetProperty("id", out var detailsIdEl) &&
            detailsIdEl.ValueKind == JsonValueKind.String)
        {
            return detailsIdEl.GetString();
        }

        return null;
    }

    /// <summary>
    /// Work Order creation's response record carries its own
    /// Service_Line_Items array nested inside it. Mirrors
    /// <see cref="ExtractCreatedId"/>'s three possible shapes (module-wrapped
    /// object, flat array, and details-nested array) so this keeps working
    /// regardless of which one Work_Orders actually uses in the real
    /// sandbox.
    /// </summary>
    private static string? ExtractWorkOrderLineItemId(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data))
        {
            return null;
        }

        JsonElement created;
        if (data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("Work_Orders", out var moduleArray) &&
            moduleArray.ValueKind == JsonValueKind.Array &&
            moduleArray.GetArrayLength() > 0)
        {
            created = moduleArray[0];
        }
        else if (data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
        {
            var entry = data[0];
            // Unwrap the v2 CRM-style {"details": {...}} nesting (see
            // ExtractCreatedId) if present, so Service_Line_Items is read
            // from the actual record regardless of which response shape
            // this module uses.
            created = entry.TryGetProperty("details", out var details) ? details : entry;
        }
        else
        {
            return null;
        }

        return created.TryGetProperty("Service_Line_Items", out var lineItems) &&
               lineItems.ValueKind == JsonValueKind.Array &&
               lineItems.GetArrayLength() > 0 &&
               lineItems[0].TryGetProperty("id", out var idEl) &&
               idEl.ValueKind == JsonValueKind.String
            ? idEl.GetString()
            : null;
    }

    /// <summary>Reads <c>parent.&lt;propertyName&gt;.id</c>.</summary>
    private static string? TryGetId(JsonElement parent, string propertyName)
    {
        return parent.TryGetProperty(propertyName, out var obj) &&
               obj.TryGetProperty("id", out var idEl) &&
               idEl.ValueKind == JsonValueKind.String
            ? idEl.GetString()
            : null;
    }

    private async Task<CrmWriteResult> PostAsync<TBody>(string path, TBody body, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(path, body, ZohoJsonOptions, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return CrmWriteResult.Failed($"Zoho CRM returned {(int)response.StatusCode}: {detail}");
            }

            var result = await response.Content.ReadFromJsonAsync<ZohoWriteResponse>(cancellationToken: cancellationToken);
            var id = result?.Data?.FirstOrDefault()?.Details?.Id ?? string.Empty;
            return CrmWriteResult.Ok(id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho CRM write to {Path} failed", path);
            return CrmWriteResult.Failed(ex.Message);
        }
    }

    private async Task<CrmWriteResult> PostFsmAsync<TBody>(string path, TBody body, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"{_options.FsmBaseUrl}{path}", body, ZohoJsonOptions, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return CrmWriteResult.Failed($"Zoho FSM returned {(int)response.StatusCode}: {detail}");
            }

            // Zoho FSM's real "Create a Service Appointment" response shape
            // (confirmed via the FSM REST API docs) is
            // {"data":[{"id":"...", "TabName":"ServiceAppointments", ...}]},
            // i.e. a flat "id" per data entry — not the nested
            // data[].details.id shape CRM's Contacts/Leads modules use, and
            // not the originally-guessed flat {"Id":"..."} top-level shape
            // either. The "Contracts" path remains an unconfirmed FSM
            // placeholder (see CreateOrUpdateContractAsync) and may not
            // actually match this shape until Step 4 resolves its real
            // target object.
            var result = await response.Content.ReadFromJsonAsync<ZohoFsmWriteResponse>(cancellationToken: cancellationToken);
            var id = result?.Data?.FirstOrDefault()?.Id ?? string.Empty;
            return CrmWriteResult.Ok(id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho FSM write to {Path} failed", path);
            return CrmWriteResult.Failed(ex.Message);
        }
    }

    private sealed record ZohoWriteResponse(List<ZohoWriteDataEntry>? Data);

    private sealed record ZohoWriteDataEntry(ZohoWriteDetails? Details);

    private sealed record ZohoWriteDetails(string Id);

    private sealed record ZohoFsmWriteResponse(List<ZohoFsmWriteDataEntry>? Data);

    private sealed record ZohoFsmWriteDataEntry(string Id);

    private sealed record ZohoAvailabilityResponse(List<ZohoAvailabilityEntry>? Data);

    private sealed record ZohoAvailabilityEntry(ZohoAvailabilityServiceResource? Service_Resources);

    private sealed record ZohoAvailabilityServiceResource(List<ZohoAvailabilityTimeSlot>? Time_Slots)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public List<ZohoAvailabilityTimeSlot> TimeSlots => Time_Slots ?? [];
    }

    private sealed record ZohoAvailabilityTimeSlot(DateTimeOffset start_time, DateTimeOffset end_time)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTimeOffset StartTime => start_time;

        [System.Text.Json.Serialization.JsonIgnore]
        public DateTimeOffset EndTime => end_time;
    }
}

