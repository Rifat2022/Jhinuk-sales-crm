using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Domain.Common;

namespace Jhinuk.WebApi.Infrastructure;

/// <summary>
/// Maps exceptions to RFC 7807 problem details with a stable <c>code</c>. Stack traces are never returned;
/// unexpected errors are logged with the correlation id that is echoed to the client.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, code, title, detail, errors) = Map(exception);

        if (status >= 500) logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else logger.LogInformation("Request failed with {Status} {Code}: {Message}", status, code, exception.Message);

        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail, Instance = context.Request.Path };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = context.Items[CurrentUser.CorrelationHeader] as string ?? context.TraceIdentifier;
        if (errors is not null) problem.Extensions["errors"] = errors;

        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }

    private static (int Status, string Code, string Title, string Detail, IReadOnlyDictionary<string, string[]>? Errors) Map(Exception ex) => ex switch
    {
        RequestValidationException v => (400, "validation_failed", "Validation failed", "One or more fields are invalid.", v.Errors),
        DomainException d => (422, d.Code, "Business rule violated", d.Message, null),
        NotFoundException n => (404, "not_found", "Not found", n.Message, null),
        ConflictException c => (409, c.Code, "Conflict", c.Message, null),
        UnauthorizedException u => (401, u.Code, "Unauthorized", u.Message, null),
        ForbiddenAccessException f => (403, "forbidden", "Forbidden", f.Message, null),
        ServiceUnavailableException s => (503, s.Code, "Service unavailable", s.Message, null),
        DbUpdateConcurrencyException => (409, "concurrency_conflict", "Conflict",
            "This record was changed by someone else. Please reload and try again.", null),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } => (409, "duplicate",
            "Duplicate value", DuplicateMessage(pg), null),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CheckViolation } } => (409, "constraint_violation",
            "Conflict", "The change would violate a data rule.", null),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => (409, "in_use",
            "Conflict", "This record is referenced by other data and cannot be changed this way.", null),
        BadHttpRequestException b => (b.StatusCode, "bad_request", "Bad request", b.Message, null),
        OperationCanceledException => (499, "cancelled", "Request cancelled", "The request was cancelled.", null),
        _ => (500, "server_error", "Server error", "An unexpected error occurred. Please try again later.", null)
    };

    private static string DuplicateMessage(PostgresException pg)
    {
        var constraint = pg.ConstraintName ?? string.Empty;
        if (constraint.Contains("employee_code")) return "This employee code is already used by another user.";
        if (constraint.Contains("code")) return "This code is already in use.";
        if (constraint.Contains("email")) return "This email is already in use.";
        if (constraint.Contains("phone")) return "This mobile number is already in use.";
        return "A record with the same unique value already exists.";
    }
}

/// <summary>Accepts or creates a correlation id and returns it in the response headers.</summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CurrentUser.CorrelationHeader].FirstOrDefault();
        var id = incoming is { Length: > 0 and <= 64 } && incoming.All(c => char.IsLetterOrDigit(c) || c == '-') ? incoming : Guid.NewGuid().ToString("N");
        context.Items[CurrentUser.CorrelationHeader] = id;
        context.Response.Headers[CurrentUser.CorrelationHeader] = id;
        using (Serilog.Context.LogContext.PushProperty("CorrelationId", id))
            await next(context);
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        return next(context);
    }
}
