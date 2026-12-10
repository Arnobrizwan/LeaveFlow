using LeaveFlow.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LeaveFlow.Api.Endpoints;

/// <summary>Turns broken business rules into ProblemDetails: 403 for permission, 409 for state clashes, 400 otherwise.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException ex) return false;
        http.Response.StatusCode = ex.Code switch
        {
            ErrorCodes.NotAllowed => StatusCodes.Status403Forbidden,
            ErrorCodes.Overlap or ErrorCodes.InvalidTransition or ErrorCodes.AlreadyStarted => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };
        var details = new ProblemDetails { Status = http.Response.StatusCode, Title = ex.Message, Type = ex.Code };
        details.Extensions["code"] = ex.Code;
        return await problems.TryWriteAsync(new() { HttpContext = http, ProblemDetails = details });
    }
}
