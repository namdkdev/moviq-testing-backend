using Npgsql;

namespace Seats.Api.Infrastructure.Http;

public sealed class ApiException(int status, string code, string message, Dictionary<string, string[]>? fields = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public Dictionary<string, string[]>? Fields { get; } = fields;
    public static ApiException NotFound() => new(404, "NOT_FOUND", "The event or registration could not be found.");
    public static ApiException Validation(string field, string message) => new(400, "VALIDATION_ERROR", "Please check the highlighted fields.", new() { [field] = [message] });
}

public static class PgErrors
{
    public static NpgsqlException? FindNpgsql(Exception exception) => exception as NpgsqlException ?? (exception.InnerException is { } inner ? FindNpgsql(inner) : null);
    public static PostgresException? Find(Exception exception) => exception as PostgresException ?? (exception.InnerException is { } inner ? Find(inner) : null);
}
