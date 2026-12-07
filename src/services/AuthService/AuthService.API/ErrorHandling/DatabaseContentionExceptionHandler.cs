using AuthService.Application.Sessions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.ErrorHandling;

public sealed class DatabaseContentionExceptionHandler
        : IExceptionHandler
{
        private const int SQLITE_BUSY = 5;
        private const int SQLITE_LOCKED = 6;


        public async ValueTask<bool> TryHandleAsync(
                HttpContext httpContext,
                Exception exception,
                CancellationToken cancellationToken)
        {
                if (!IsContentionException(exception))
                {
                        return false;
                }

                // Temporary contention must not expose internal database details.
                ProblemDetails problem = new()
                {
                        Status = StatusCodes.Status503ServiceUnavailable,
                        Title = "Service temporarily unavailable.",
                        Detail = "A concurrent operation prevented completion."
                };

                httpContext.Response.StatusCode =
                        StatusCodes.Status503ServiceUnavailable;

                httpContext.Response.Headers.CacheControl = "no-store";

                await httpContext.Response.WriteAsJsonAsync(
                        value: problem,
                        options: null,
                        contentType: "application/problem+json",
                        cancellationToken: cancellationToken);

                return true;
        }


        private static bool IsContentionException(Exception exception)
        {
                return exception switch
                {
                        SqliteException sqlite =>
                                IsDatabaseLocked(sqlite),

                        DbUpdateException
                        {
                                InnerException: SqliteException sqlite
                        } => IsDatabaseLocked(sqlite),

                        AuthSessionConcurrencyException => true,

                        _ => false
                };
        }


        private static bool IsDatabaseLocked(SqliteException exception)
        {
                return exception.SqliteErrorCode
                        is SQLITE_BUSY or SQLITE_LOCKED;
        }
}
