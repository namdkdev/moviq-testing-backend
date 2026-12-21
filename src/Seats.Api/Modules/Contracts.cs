using System.ComponentModel.DataAnnotations;

namespace Seats.Api.Modules;

public sealed record CreateEventRequest([property: Required, MaxLength(150)] string? Title, [property: Required] string? StartsAt, int Capacity);
public sealed record SignupRequest([property: Required, MaxLength(100)] string? Name, [property: Required, EmailAddress, MaxLength(254)] string? Email);
public sealed record EventSummaryDto(Guid Id, string Title, DateTime StartsAt, int Capacity, int SeatsLeft);
public sealed record EventListDto(IReadOnlyList<EventSummaryDto> Events, string? NextCursor);
public sealed record EventInfoDto(Guid Id, string Title, DateTime StartsAt, int Capacity, int SeatsLeft, bool RegistrationOpen);
public sealed record AttendeeDto(string Id, string Name);
public sealed record WaitlistDto(string Id, string Name, int Position);
public sealed record MyRegistrationDto(string Id, string Status, bool CanCancel);
public sealed record EventDetailDto(EventInfoDto Event, IReadOnlyList<AttendeeDto> Attendees, IReadOnlyList<WaitlistDto> Waitlist, IReadOnlyList<MyRegistrationDto> MyRegistrations, DateTime AsOf);
public sealed record RegistrationDto(string Id, string Status, int? WaitlistPosition);
public sealed record RegistrationResponse(RegistrationDto Registration);
public sealed record EventResponse(EventSummaryDto Event);
public sealed record ErrorBody(string Code, string Message, Dictionary<string, string[]>? Fields = null);
public sealed record ErrorResponse(ErrorBody Error, string TraceId);
