namespace Seats.Api.Infrastructure.Persistence;

public sealed class Event
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public int Capacity { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Registration> Registrations { get; set; } = [];
}

public sealed class Registration
{
    public long Id { get; set; }
    public Guid EventId { get; set; }
    public string Name { get; set; } = "";
    public string EmailNormalized { get; set; } = "";
    public string OwnerSessionHash { get; set; } = "";
    public string Status { get; set; } = Statuses.Waitlisted;
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

public static class Statuses
{
    public const string Confirmed = "CONFIRMED";
    public const string Waitlisted = "WAITLISTED";
    public const string Cancelled = "CANCELLED";
}
