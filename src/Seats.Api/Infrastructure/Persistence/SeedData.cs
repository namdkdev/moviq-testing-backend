using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace Seats.Api.Infrastructure.Persistence;

public static class SeedData
{
    public static async Task RunAsync(SeatsDbContext db, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(9286743)", ct);
        var firstId = Guid.Parse("cf57cfbc-f887-4713-a5ba-e493a96939b1");
        if (await db.Events.AnyAsync(e => e.Id == firstId, ct)) { await tx.CommitAsync(ct); return; }
        var now = DateTime.UtcNow;
        var events = new[]
        {
            new Event { Id = firstId, Title = "Designing beyond the screen", Capacity = 32, StartsAt = now.Date.AddDays(3).AddHours(10), CreatedAt = now },
            new Event { Id = Guid.Parse("cf57cfbc-f887-4713-a5ba-e493a96939b2"), Title = "The builders’ breakfast", Capacity = 4, StartsAt = now.Date.AddDays(6).AddHours(8), CreatedAt = now },
            new Event { Id = Guid.Parse("cf57cfbc-f887-4713-a5ba-e493a96939b3"), Title = "An evening of good ideas", Capacity = 18, StartsAt = now.Date.AddDays(10).AddHours(18), CreatedAt = now }
        };
        db.Events.AddRange(events);
        await db.SaveChangesAsync(ct);
        var names = new[] { "Alex Morgan", "Jamie Chen", "Sam Rivera", "Taylor Kim", "Casey Nguyen", "Jordan Lee", "Riley Park", "Avery Tran", "Quinn Blake", "Robin Le", "Emery Do", "Charlie Ho" };
        var counts = new[] { 12, 6, 5 };
        for (var i = 0; i < events.Length; i++)
        {
            var id = events[i].Id;
            await db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE id = {id} FOR UPDATE").ToListAsync(ct);
            for (var j = 0; j < counts[i]; j++)
            {
                db.Registrations.Add(new Registration
                {
                    EventId = id,
                    Name = names[j % names.Length],
                    EmailNormalized = $"guest{j + 1}@example.com",
                    OwnerSessionHash = Convert.ToHexStringLower(SHA256.HashData(RandomNumberGenerator.GetBytes(32))),
                    Status = j < events[i].Capacity ? Statuses.Confirmed : Statuses.Waitlisted,
                    CreatedAt = now
                });
                await db.SaveChangesAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
    }
}
