using BankAssist.Application.Common;
using BankAssist.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BankAssist.Api.Infrastructure;

/// <summary>Turns exceptions into ProblemDetails. Unexpected ones are logged in full but described only in general terms.</summary>
internal sealed class GlobalExceptionHandler(IProblemDetailsService problems, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // The caller went away. There is nobody to answer and nothing is wrong.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return true;

        var (status, title, detail) = exception switch
        {
            InvalidInputException => (400, "One or more fields are invalid.", null),
            BadHttpRequestException e => (e.StatusCode, "The request could not be read.", null),
            AuthenticationFailedException => (401, "Authentication failed.", exception.Message),
            NotFoundException => (404, "Not found.", exception.Message),
            ConflictException => (409, "Conflict.", exception.Message),
            DomainRuleException => (422, "This action is not allowed.", exception.Message),
            DbUpdateConcurrencyException => (409, "Conflict.", "Someone else changed this record. Reload and try again."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                => (409, "Conflict.", "This record already exists."),
            ExternalServiceException => (502, "A service we depend on failed.", exception.Message),
            _ => (500, "Something went wrong.", (string?)"The error has been logged. Please try again.")
        };
        if (status == 500) logger.LogError(exception, "Unhandled exception");

        ProblemDetails details = exception is InvalidInputException invalid ? new ValidationProblemDetails(invalid.Errors) : new ProblemDetails();
        details.Status = status;
        details.Title = title;
        details.Detail = detail;

        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = details });
    }
}
