using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Seats.Api.Infrastructure.Http;
using Seats.Api.Infrastructure.Persistence;

namespace Seats.Api.Modules.Events;

public sealed class EventService(SeatsDbContext db)
{
    public async Task<EventSummaryDto> CreateAsync(CreateEventRequest request, CancellationToken ct)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length is < 1 or > 150) throw ApiException.Validation("title", "Use between 1 and 150 characters.");
        if (request.Capacity is < 1 or > 10000) throw ApiException.Validation("capacity", "Capacity must be a whole number from 1 to 10,000.");
        if (request.StartsAt is null || !Regex.IsMatch(request.StartsAt, @"T.+(?:Z|[+-]d{2}:d{2})$", RegexOptions.IgnoreCase)
            || !DateTimeOffset.TryParse(request.StartsAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startsAt))
            throw ApiException.Validation("startsAt", "Provide a valid date and time with a timezone.");
        var now = await DatabaseTimeAsync(ct);
        if (startsAt.UtcDateTime <= now) throw ApiException.Validation("startsAt", "Choose a time in the future.");
        var e = new Event { Id = Guid.NewGuid(), Title = title, Capacity = request.Capacity, StartsAt = startsAt.UtcDateTime, CreatedAt = now };
        db.Events.Add(e);
        await db.SaveChangesAsync(ct);
        return new(e.Id, e.Title, e.StartsAt, e.Capacity, e.Capacity);
    }

    public async Task<EventListDto> ListAsync(int limit, string? cursor, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw ApiException.Validation("limit", "Limit must be between 1 and 100.");
        var query = db.Events.AsNoTracking().Where(e => e.StartsAt > DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try
            {
                var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|');
                if (parts.Length != 2) throw new FormatException();
                var time = DateTime.Parse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();
                var id = Guid.Parse(parts[1]);
                query = query.Where(e => e.StartsAt > time || (e.StartsAt == time && e.Id.CompareTo(id) > 0));
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            { throw ApiException.Validation("cursor", "The pagination cursor is invalid."); }
        }
        var rows = await query.OrderBy(e => e.StartsAt).ThenBy(e => e.Id).Take(limit + 1)
            .Select(e => new EventSummaryDto(e.Id, e.Title, e.StartsAt, e.Capacity, e.Capacity - e.Registrations.Count(r => r.Status == Statuses.Confirmed))).ToListAsync(ct);
        string? next = null;
        if (rows.Count > limit)
        {
            rows.RemoveAt(rows.Count - 1);
            var last = rows[^1];
            next = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{last.StartsAt:O}|{last.Id}"));
        }
        return new(rows, next);
    }

    public async Task<EventDetailDto> DetailAsync(Guid id, string ownerHash, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var e = await db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw ApiException.NotFound();
        var now = await DatabaseTimeAsync(ct);
        var rows = await db.Registrations.AsNoTracking().Where(r => r.EventId == id && r.Status != Statuses.Cancelled).OrderBy(r => r.Id)
            .Select(r => new { r.Id, r.Name, r.Status, IsMine = r.OwnerSessionHash == ownerHash }).ToListAsync(ct);
        var attendees = rows.Where(r => r.Status == Statuses.Confirmed).Select(r => new AttendeeDto(r.Id.ToString(CultureInfo.InvariantCulture), r.Name)).ToList();
        var waitlist = rows.Where(r => r.Status == Statuses.Waitlisted).Select((r, index) => new WaitlistDto(r.Id.ToString(CultureInfo.InvariantCulture), r.Name, index + 1)).ToList();
        var mine = rows.Where(r => r.IsMine).Select(r => new MyRegistrationDto(r.Id.ToString(CultureInfo.InvariantCulture), r.Status, e.StartsAt > now)).ToList();
        await tx.CommitAsync(ct);
        return new(new(e.Id, e.Title, e.StartsAt, e.Capacity, e.Capacity - attendees.Count, e.StartsAt > now), attendees, waitlist, mine, now);
    }

    public Task<DateTime> DatabaseTimeAsync(CancellationToken ct) => db.Database.SqlQuery<DateTime>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
}
