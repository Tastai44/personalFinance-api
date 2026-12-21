using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;

namespace PersonalFinance.API.Infrastructure;

/// <summary>
/// Converts exceptions to ProblemDetails.
/// Expected failures (AppException) keep their status and message.
/// Simultaneous edits of the same data give a 409.
/// Anything else is a bug: the full exception is logged, and the client gets a generic
/// 500, because stack traces, SQL and connection details must never leak.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problem;

        if (exception is AppException appException)
        {
            logger.LogInformation(
                "Request {Method} {Path} rejected with {StatusCode}: {Reason}",
                httpContext.Request.Method,
                httpContext.Request.Path,
                appException.StatusCode,
                appException.Message);

            problem = new ProblemDetails
            {
                Status = appException.StatusCode,
                Title = appException.Title,
                Detail = appException.Message
            };
        }
        else if (exception is DbUpdateConcurrencyException
            || exception is DbUpdateException update && update.IsForeignKeyViolation())
        {
            // Someone edited or deleted the same data between our read and our save.
            logger.LogInformation(
                "Request {Method} {Path} lost a race with another change",
                httpContext.Request.Method,
                httpContext.Request.Path);

            problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "The data was changed by another request. Reload it and try again."
            };
        }
        else if (exception is BadHttpRequestException badRequest)
        {
            // Raised by the web server itself, for example 413 when the body is too large.
            problem = new ProblemDetails
            {
                Status = badRequest.StatusCode,
                Title = "The request could not be read."
            };
        }
        else if (exception.IsInvalidText())
        {
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = "Text cannot contain NUL characters."
            };
        }
        else
        {
            logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);

            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = "Please try again later. If the problem persists, report the traceId."
            };
        }

        httpContext.Response.StatusCode = problem.Status.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });
    }
}
