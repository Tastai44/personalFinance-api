namespace PersonalFinance.API.Exceptions;

/// <summary>
/// Base class for EXPECTED failures (wrong password, duplicate email, not found).
/// GlobalExceptionHandler converts these to the matching HTTP status and shows the
/// message to the client, so messages here must never contain sensitive details.
/// </summary>
public abstract class AppException(int statusCode, string title, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class BadRequestException(string message)
    : AppException(StatusCodes.Status400BadRequest, "Bad Request", message);

public sealed class UnauthorizedException(string message)
    : AppException(StatusCodes.Status401Unauthorized, "Unauthorized", message);

public sealed class ForbiddenException(string message)
    : AppException(StatusCodes.Status403Forbidden, "Forbidden", message);

public sealed class NotFoundException(string message)
    : AppException(StatusCodes.Status404NotFound, "Not Found", message);

public sealed class ConflictException(string message)
    : AppException(StatusCodes.Status409Conflict, "Conflict", message);
