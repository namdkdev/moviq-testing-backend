using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Seats.Api.Infrastructure.Http;
using Seats.Api.Infrastructure.Persistence;
using Seats.Api.Infrastructure.Security;
using Seats.Api.Modules;
using Seats.Api.Modules.Events;
using Seats.Api.Modules.Registrations;

if (args.Contains("--healthcheck"))
{
    try
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var response = await client.GetAsync("http://127.0.0.1:8080/api/health/ready");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch { Environment.ExitCode = 1; }
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 16 * 1024);
var connection = builder.Configuration.GetConnectionString("Seats")
    ?? throw new InvalidOperationException("Configure ConnectionStrings__Seats with a PostgreSQL connection string.");
builder.Services.AddDbContext<SeatsDbContext>(o => o.UseNpgsql(connection));
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
var origin = builder.Configuration["AppOrigin"] ?? "http://localhost:3000";
if (!Uri.TryCreate(origin, UriKind.Absolute, out var publicUri) || publicUri.Scheme is not ("http" or "https") || publicUri.AbsolutePath != "/")
    throw new InvalidOperationException("AppOrigin must be an absolute HTTP(S) origin without a path.");
builder.Configuration["AppOrigin"] = publicUri.GetLeftPart(UriPartial.Authority);
var app = builder.Build();

if (args.Contains("--setup") || args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SeatsDbContext>();
    await db.Database.MigrateAsync();
    if (args.Contains("--setup")) await SeedData.RunAsync(db);
    return;
}

app.Use(async (context, next) =>
{
    var timer = Stopwatch.StartNew();
    try
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers.CacheControl = "private, no-store";
        if (context.Request.ContentLength > 16 * 1024) throw new BadHttpRequestException("Body too large", 413);
        if (HttpMethods.IsPost(context.Request.Method))
        {
            if (!string.Equals(context.Request.Headers.Origin.ToString(), builder.Configuration["AppOrigin"], StringComparison.OrdinalIgnoreCase))
                throw new ApiException(403, "INVALID_ORIGIN", "This request must come from the Seats application.");
            if (!context.Request.HasJsonContentType()) throw new ApiException(400, "VALIDATION_ERROR", "Send a JSON request body.");
        }
        await next(context);
    }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (Exception ex)
    {
        if (context.Response.HasStarted) throw;
        var pg = PgErrors.Find(ex);
        var error = ex switch
        {
            ApiException domain => domain,
            BadHttpRequestException bad => new ApiException(bad.StatusCode, bad.StatusCode == 413 ? "PAYLOAD_TOO_LARGE" : "INVALID_JSON", bad.StatusCode == 413 ? "The request is too large." : "The request body or parameters are invalid."),
            _ when pg?.SqlState == "23505" && pg.ConstraintName == "registrations_one_active_email" => new ApiException(409, "EMAIL_ALREADY_REGISTERED", "This email already has an active registration."),
            _ when pg?.SqlState is "55P03" or "57014" or "40P01" or "40001" => new ApiException(503, "DB_BUSY", "The event is busy. Please try again in a moment."),
            _ when PgErrors.FindNpgsql(ex)?.IsTransient == true || ex is TimeoutException => new ApiException(503, "TEMPORARILY_UNAVAILABLE", "The service is temporarily unavailable. Please try again."),
            _ => new ApiException(500, "INTERNAL_ERROR", "Something went wrong. Please try again.")
        };
        if (error.Status >= 500) app.Logger.LogError("Request failed. TraceId={TraceId} ErrorType={ErrorType} SqlState={SqlState}", context.TraceIdentifier, ex.GetType().Name, pg?.SqlState);
        context.Response.StatusCode = error.Status;
        if (error.Status == 503) context.Response.Headers.RetryAfter = "1";
        await context.Response.WriteAsJsonAsync(new ErrorResponse(new(error.Code, error.Message, error.Fields), context.TraceIdentifier));
    }
    finally { app.Logger.LogInformation("HTTP {Method} {Status} {ElapsedMs}ms TraceId={TraceId}", context.Request.Method, context.Response.StatusCode, timer.ElapsedMilliseconds, context.TraceIdentifier); }
});

app.MapOpenApi();
app.MapGet("/api/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/api/health/ready", async (SeatsDbContext db, CancellationToken ct) =>
{
    try { await db.Events.AsNoTracking().AnyAsync(ct); return Results.Ok(new { status = "ready" }); }
    catch (Exception) { return Results.Json(new { status = "unavailable" }, statusCode: 503); }
});

app.MapGet("/api/events", async (HttpContext ctx, EventService service, int? limit, string? cursor, CancellationToken ct) =>
{
    AnonymousSession.Hash(ctx, create: true);
    return Results.Ok(await service.ListAsync(limit ?? 20, cursor, ct));
}).Produces<EventListDto>();
app.MapPost("/api/events", async (CreateEventRequest request, EventService service, CancellationToken ct) =>
{
    var e = await service.CreateAsync(request, ct);
    return Results.Created($"/api/events/{e.Id}", new EventResponse(e));
}).Produces<EventResponse>(201).Produces<ErrorResponse>(400);
app.MapGet("/api/events/{eventId}", async (string eventId, HttpContext ctx, EventService service, CancellationToken ct) =>
    Results.Ok(await service.DetailAsync(ParseEventId(eventId), AnonymousSession.Hash(ctx, create: true), ct)))
    .Produces<EventDetailDto>().Produces<ErrorResponse>(404);
app.MapPost("/api/events/{eventId}/registrations", async (string eventId, SignupRequest request, HttpContext ctx, RegistrationService service, CancellationToken ct) =>
{
    var (registration, created) = await service.SignupAsync(ParseEventId(eventId), request, AnonymousSession.Hash(ctx, create: true), ct);
    return Results.Json(new RegistrationResponse(registration), statusCode: created ? 201 : 200);
}).Produces<RegistrationResponse>(201).Produces<RegistrationResponse>().Produces<ErrorResponse>(409);
app.MapPost("/api/events/{eventId}/registrations/{registrationId}/cancel", async (string eventId, string registrationId, HttpContext ctx, RegistrationService service, CancellationToken ct) =>
{
    if (!long.TryParse(registrationId, out var id) || id <= 0) throw ApiException.Validation("registrationId", "The registration ID is invalid.");
    var owner = AnonymousSession.Hash(ctx);
    if (owner.Length == 0) throw ApiException.NotFound();
    return Results.Ok(new RegistrationResponse(await service.CancelAsync(ParseEventId(eventId), id, owner, ct)));
}).Produces<RegistrationResponse>().Produces<ErrorResponse>(404);

await app.RunAsync();

static Guid ParseEventId(string value) => Guid.TryParse(value, out var id) ? id : throw ApiException.Validation("eventId", "The event ID is invalid.");
public partial class Program;
