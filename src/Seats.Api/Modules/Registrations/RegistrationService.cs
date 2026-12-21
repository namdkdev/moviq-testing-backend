using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Seats.Api.Infrastructure.Http;
using Seats.Api.Infrastructure.Persistence;

namespace Seats.Api.Modules.Registrations;

public sealed class RegistrationService(SeatsDbContext db)
{
    private static readonly Meter Meter = new("Seats.Registrations");
    private static readonly Histogram<double> TransactionDuration = Meter.CreateHistogram<double>("seats.transaction.duration", "ms");
    private static readonly Histogram<double> LockWait = Meter.CreateHistogram<double>("seats.event_lock.wait", "ms");

    public async Task<(RegistrationDto Registration, bool Created)> SignupAsync(Guid eventId, SignupRequest request, string ownerHash, CancellationToken ct)
    {
        var name = request.Name?.Trim() ?? "";
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        if (name.Length is < 1 or > 100) throw ApiException.Validation("name", "Use between 1 and 100 characters.");
        if (email.Length is < 3 or > 254 || !new EmailAddressAttribute().IsValid(email)) throw ApiException.Validation("email", "Enter a valid email address.");
        return await WithEventLockAsync(eventId, async (e, now) =>
        {
            var existing = await db.Registrations.SingleOrDefaultAsync(r => r.EventId == eventId && r.EmailNormalized == email && r.Status != Statuses.Cancelled, ct);
            if (existing is not null)
            {
                if (existing.OwnerSessionHash != ownerHash) throw new ApiException(409, "EMAIL_ALREADY_REGISTERED", "This email already has an active registration for this event.");
                return (await ToDtoAsync(existing, ct), false);
            }
            EnsureOpen(e, now);
            var confirmed = await db.Registrations.CountAsync(r => r.EventId == eventId && r.Status == Statuses.Confirmed, ct);
            var row = new Registration
            {
                EventId = eventId,
                Name = name,
                EmailNormalized = email,
                OwnerSessionHash = ownerHash,
                CreatedAt = now,
                Status = confirmed < e.Capacity ? Statuses.Confirmed : Statuses.Waitlisted
            };
            db.Registrations.Add(row);
            await db.SaveChangesAsync(ct); // Identity is allocated only after the event lock.
            return (await ToDtoAsync(row, ct), true);
        }, ct);
    }

    public Task<RegistrationDto> CancelAsync(Guid eventId, long id, string ownerHash, CancellationToken ct) => WithEventLockAsync(eventId, async (e, now) =>
    {
        var row = await db.Registrations.SingleOrDefaultAsync(r => r.EventId == eventId && r.Id == id && r.OwnerSessionHash == ownerHash, ct) ?? throw ApiException.NotFound();
        if (row.Status == Statuses.Cancelled) return new RegistrationDto(row.Id.ToString(CultureInfo.InvariantCulture), Statuses.Cancelled, null);
        EnsureOpen(e, now);
        var wasConfirmed = row.Status == Statuses.Confirmed;
        row.Status = Statuses.Cancelled;
        row.CancelledAt = now;
        if (wasConfirmed)
        {
            var next = await db.Registrations.Where(r => r.EventId == eventId && r.Status == Statuses.Waitlisted).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);
            if (next is not null) next.Status = Statuses.Confirmed;
        }
        await db.SaveChangesAsync(ct);
        return new RegistrationDto(row.Id.ToString(CultureInfo.InvariantCulture), Statuses.Cancelled, null);
    }, ct);

    private async Task<T> WithEventLockAsync<T>(Guid eventId, Func<Event, DateTime, Task<T>> action, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '3s'; SET LOCAL statement_timeout = '5s'", ct);
                var lockStart = Stopwatch.GetTimestamp();
                // Separate statement: following reads must see the previous lock holder's commit.
                var events = await db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE id = {eventId} FOR UPDATE").ToListAsync(ct);
                LockWait.Record(Stopwatch.GetElapsedTime(lockStart).TotalMilliseconds);
                var e = events.SingleOrDefault() ?? throw ApiException.NotFound();
                var now = await db.Database.SqlQuery<DateTime>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
                var result = await action(e, now);
                await tx.CommitAsync(ct);
                return result;
            }
            catch (Exception ex) when (attempt < 2 && PgErrors.Find(ex)?.SqlState is "40P01" or "40001")
            {
                await Task.Delay(Random.Shared.Next(20, 70) * (attempt + 1), ct);
            }
            finally { TransactionDuration.Record(stopwatch.Elapsed.TotalMilliseconds); }
        }
    }

    private static void EnsureOpen(Event e, DateTime now)
    {
        if (e.StartsAt <= now) throw new ApiException(409, "EVENT_STARTED", "This event has started. Registrations and cancellations are closed.");
    }

    private async Task<RegistrationDto> ToDtoAsync(Registration row, CancellationToken ct)
    {
        int? position = row.Status == Statuses.Waitlisted
            ? await db.Registrations.CountAsync(r => r.EventId == row.EventId && r.Status == Statuses.Waitlisted && r.Id <= row.Id, ct) : null;
        return new(row.Id.ToString(CultureInfo.InvariantCulture), row.Status, position);
    }
}
