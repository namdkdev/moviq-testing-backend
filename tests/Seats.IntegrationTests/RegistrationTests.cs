using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Seats.IntegrationTests;

[Collection("postgres")]
public sealed class RegistrationTests(PostgresFixture fixture)
{
    private static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }
    private async Task<Guid> Event(int capacity = 1)
    {
        using var host = fixture.Factory.Browser();
        var body = await Json(await host.PostAsJsonAsync("/api/events", new { title = "Integration gathering", startsAt = DateTime.UtcNow.AddDays(2).ToString("O"), capacity }), HttpStatusCode.Created);
        return body.GetProperty("event").GetProperty("id").GetGuid();
    }
    private static async Task<JsonElement> Signup(HttpClient browser, Guid id, string email, HttpStatusCode status = HttpStatusCode.Created)
    {
        var data = await Json(await browser.PostAsJsonAsync($"/api/events/{id}/registrations", new { name = email.Split('@')[0], email }), status);
        return data.TryGetProperty("registration", out var registration) ? registration : data.GetProperty("error");
    }
    private static Task<HttpResponseMessage> Cancel(HttpClient browser, Guid id, string registrationId) => browser.PostAsJsonAsync($"/api/events/{id}/registrations/{registrationId}/cancel", new { });
    private static async Task<JsonElement> Detail(HttpClient browser, Guid id) => await Json(await browser.GetAsync($"/api/events/{id}"));
    private async Task Execute(string sql)
    {
        await using var conn = new NpgsqlConnection(fixture.Connection); await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn); await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Signup_waitlist_cancel_and_fifo_promotion_work_together()
    {
        var id = await Event();
        using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); using var c = fixture.Factory.Browser();
        var ra = await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com"); var rc = await Signup(c, id, "c@example.com");
        Assert.Equal("CONFIRMED", ra.GetProperty("status").GetString());
        Assert.Equal(1, rb.GetProperty("waitlistPosition").GetInt32()); Assert.Equal(2, rc.GetProperty("waitlistPosition").GetInt32());
        await Json(await Cancel(a, id, ra.GetProperty("id").GetString()!));
        var detail = await Detail(b, id);
        Assert.Equal(rb.GetProperty("id").GetString(), detail.GetProperty("attendees")[0].GetProperty("id").GetString());
        Assert.Equal(rc.GetProperty("id").GetString(), detail.GetProperty("waitlist")[0].GetProperty("id").GetString());
        Assert.Equal(1, detail.GetProperty("waitlist")[0].GetProperty("position").GetInt32());
        Assert.Equal(0, detail.GetProperty("event").GetProperty("seatsLeft").GetInt32());
        Assert.DoesNotContain("email", detail.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ownerSessionHash", detail.GetRawText());
    }

    [Fact]
    public async Task Cancelling_waitlisted_and_retrying_cancel_never_promotes_extra_people()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); using var c = fixture.Factory.Browser();
        await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com"); await Signup(c, id, "c@example.com");
        await Json(await Cancel(b, id, rb.GetProperty("id").GetString()!)); await Json(await Cancel(b, id, rb.GetProperty("id").GetString()!));
        var detail = await Detail(a, id); Assert.Single(detail.GetProperty("attendees").EnumerateArray()); Assert.Single(detail.GetProperty("waitlist").EnumerateArray());
        Assert.Equal(1, detail.GetProperty("waitlist")[0].GetProperty("position").GetInt32());
    }

    [Fact]
    public async Task Repeated_email_is_idempotent_for_owner_and_rejected_for_another_browser()
    {
        var id = await Event(); using var owner = fixture.Factory.Browser(); using var stranger = fixture.Factory.Browser();
        var first = await Signup(owner, id, " Alice@Example.com ");
        var retry = await Signup(owner, id, "alice@example.com", HttpStatusCode.OK);
        Assert.Equal(first.GetProperty("id").GetString(), retry.GetProperty("id").GetString());
        await Signup(stranger, id, "ALICE@example.com", HttpStatusCode.Conflict);
        await Json(await Cancel(stranger, id, first.GetProperty("id").GetString()!), HttpStatusCode.NotFound);
        using var noCookie = fixture.Factory.Browser();
        await Json(await Cancel(noCookie, id, first.GetProperty("id").GetString()!), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Rejoining_after_cancellation_goes_to_end_of_waitlist()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); using var c = fixture.Factory.Browser();
        await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com"); await Signup(c, id, "c@example.com");
        await Json(await Cancel(b, id, rb.GetProperty("id").GetString()!)); var rejoined = await Signup(b, id, "b@example.com");
        Assert.Equal(2, rejoined.GetProperty("waitlistPosition").GetInt32()); Assert.NotEqual(rb.GetProperty("id").GetString(), rejoined.GetProperty("id").GetString());
    }

    [Fact]
    public async Task Concurrent_signups_across_two_api_instances_cannot_overbook()
    {
        var id = await Event(3); await using var secondApi = new ApiFactory(fixture.Connection);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 30).Select(async i =>
        {
            using var browser = (i % 2 == 0 ? fixture.Factory : secondApi).Browser();
            await gate.Task; return await Signup(browser, id, $"person{i}@example.com");
        }).ToArray();
        gate.SetResult(); var rows = await Task.WhenAll(tasks);
        Assert.Equal(3, rows.Count(r => r.GetProperty("status").GetString() == "CONFIRMED"));
        using var reader = fixture.Factory.Browser(); var detail = await Detail(reader, id);
        Assert.Equal(27, detail.GetProperty("waitlist").GetArrayLength()); Assert.Equal(0, detail.GetProperty("event").GetProperty("seatsLeft").GetInt32());
        var positions = detail.GetProperty("waitlist").EnumerateArray().Select(r => r.GetProperty("position").GetInt32());
        Assert.Equal(Enumerable.Range(1, 27), positions);
    }

    [Fact]
    public async Task Concurrent_cancels_only_promote_one_attendee()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); using var c = fixture.Factory.Browser();
        var ra = await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com"); await Signup(c, id, "c@example.com");
        var responses = await Task.WhenAll(Cancel(a, id, ra.GetProperty("id").GetString()!), Cancel(a, id, ra.GetProperty("id").GetString()!));
        foreach (var response in responses) await Json(response);
        var detail = await Detail(b, id); Assert.Single(detail.GetProperty("attendees").EnumerateArray()); Assert.Single(detail.GetProperty("waitlist").EnumerateArray());
        Assert.Equal(rb.GetProperty("id").GetString(), detail.GetProperty("attendees")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task New_signup_cannot_jump_a_waitlisted_attendee_during_cancellation()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); using var c = fixture.Factory.Browser();
        var ra = await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com");
        var cancel = Cancel(a, id, ra.GetProperty("id").GetString()!); var signup = Signup(c, id, "c@example.com");
        await Json(await cancel); await signup; var detail = await Detail(b, id);
        Assert.Equal(rb.GetProperty("id").GetString(), detail.GetProperty("attendees")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Locked_event_does_not_block_different_event()
    {
        var aId = await Event(); var bId = await Event();
        await using var conn = new NpgsqlConnection(fixture.Connection); await conn.OpenAsync(); await using var tx = await conn.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM events WHERE id = @id FOR UPDATE", conn, tx); command.Parameters.AddWithValue("id", aId); await command.ExecuteNonQueryAsync();
        using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser();
        var aRequest = Signup(a, aId, "a@example.com");
        var bResult = await Signup(b, bId, "b@example.com").WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal("CONFIRMED", bResult.GetProperty("status").GetString()); Assert.False(aRequest.IsCompleted);
        await tx.RollbackAsync(); await aRequest;
    }

    [Fact]
    public async Task Failed_promotion_rolls_back_cancellation()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser();
        var ra = await Signup(a, id, "a@example.com"); var rb = await Signup(b, id, "b@example.com");
        var waitlistId = long.Parse(rb.GetProperty("id").GetString()!);
        await Execute($"CREATE FUNCTION test_reject_promotion() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Injected promotion failure'; END $$; CREATE TRIGGER test_promotion_failure BEFORE UPDATE ON registrations FOR EACH ROW WHEN (NEW.id = {waitlistId} AND NEW.status = 'CONFIRMED') EXECUTE FUNCTION test_reject_promotion();");
        try
        {
            await Json(await Cancel(a, id, ra.GetProperty("id").GetString()!), HttpStatusCode.InternalServerError);
            var detail = await Detail(a, id); Assert.Equal(ra.GetProperty("id").GetString(), detail.GetProperty("attendees")[0].GetProperty("id").GetString()); Assert.Single(detail.GetProperty("waitlist").EnumerateArray());
        }
        finally { await Execute("DROP TRIGGER test_promotion_failure ON registrations; DROP FUNCTION test_reject_promotion();"); }
    }

    [Fact]
    public async Task Event_closing_is_enforced_but_existing_retries_remain_safe()
    {
        var id = await Event(); using var a = fixture.Factory.Browser(); using var b = fixture.Factory.Browser(); var ra = await Signup(a, id, "a@example.com");
        await Execute($"UPDATE events SET starts_at = clock_timestamp() - interval '1 second' WHERE id = '{id}'");
        await Signup(b, id, "b@example.com", HttpStatusCode.Conflict); await Signup(a, id, "a@example.com", HttpStatusCode.OK);
        await Json(await Cancel(a, id, ra.GetProperty("id").GetString()!), HttpStatusCode.Conflict);
        Assert.False((await Detail(a, id)).GetProperty("event").GetProperty("registrationOpen").GetBoolean());
    }

    [Fact]
    public async Task Lock_timeout_returns_retryable_error_without_writing()
    {
        var id = await Event(); await using var conn = new NpgsqlConnection(fixture.Connection); await conn.OpenAsync(); await using var tx = await conn.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM events WHERE id = @id FOR UPDATE", conn, tx); command.Parameters.AddWithValue("id", id); await command.ExecuteNonQueryAsync();
        using var browser = fixture.Factory.Browser(); var response = await browser.PostAsJsonAsync($"/api/events/{id}/registrations", new { name = "Busy", email = "busy@example.com" });
        var error = await Json(response, HttpStatusCode.ServiceUnavailable); Assert.Equal("DB_BUSY", error.GetProperty("error").GetProperty("code").GetString()); Assert.Equal("1", response.Headers.RetryAfter?.ToString());
        await tx.RollbackAsync(); Assert.Empty((await Detail(browser, id)).GetProperty("attendees").EnumerateArray());
    }

    [Fact]
    public async Task Validation_origin_and_pagination_are_enforced()
    {
        using var client = fixture.Factory.Browser();
        await Json(await client.PostAsJsonAsync("/api/events", new { title = " ", startsAt = "2030-01-01T09:00:00Z", capacity = 0 }), HttpStatusCode.BadRequest);
        await Json(await client.PostAsJsonAsync("/api/events", new { title = "Bad timezone", startsAt = "2030-01-01T09:00:00", capacity = 1 }), HttpStatusCode.BadRequest);
        await Json(await client.GetAsync("/api/events/not-an-id"), HttpStatusCode.BadRequest);
        await Json(await client.GetAsync("/api/events?cursor=invalid"), HttpStatusCode.BadRequest);
        await Json(await client.GetAsync("/api/events?limit=101"), HttpStatusCode.BadRequest);
        await Json(await client.PostAsync("/api/events", new StringContent("{", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
        await Json(await client.PostAsync("/api/events", new StringContent(new string('a', 17000), Encoding.UTF8, "application/json")), HttpStatusCode.RequestEntityTooLarge);
        using var foreign = fixture.Factory.Browser(); foreign.DefaultRequestHeaders.Remove("Origin"); foreign.DefaultRequestHeaders.Add("Origin", "https://evil.example");
        await Json(await foreign.PostAsJsonAsync("/api/events", new { }), HttpStatusCode.Forbidden);
        await Event(); await Event(); var first = await Json(await client.GetAsync("/api/events?limit=1"));
        var next = first.GetProperty("nextCursor").GetString(); Assert.NotNull(next);
        var second = await Json(await client.GetAsync($"/api/events?limit=1&cursor={Uri.EscapeDataString(next)}"));
        Assert.NotEqual(first.GetProperty("events")[0].GetProperty("id").GetString(), second.GetProperty("events")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Wrapped_database_connection_failures_return_503_without_internal_details()
    {
        await using var unavailable = new ApiFactory("Host=127.0.0.1;Port=1;Database=unavailable;Username=unused;Password=unused;Timeout=1");
        using var client = unavailable.Browser();
        var error = await Json(await client.GetAsync("/api/events"), HttpStatusCode.ServiceUnavailable);
        Assert.Equal("TEMPORARILY_UNAVAILABLE", error.GetProperty("error").GetProperty("code").GetString());
        Assert.DoesNotContain("Password", error.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Npgsql", error.GetRawText());
    }
}
