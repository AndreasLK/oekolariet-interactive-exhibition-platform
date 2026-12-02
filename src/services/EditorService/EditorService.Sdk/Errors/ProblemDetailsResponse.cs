using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Errors
{
        /// <summary>
        /// The error body the API sends with 400, 404, 409 and 423 (RFC 9457).
        /// </summary>
        /// <param name="Title">A short heading, e.g. "Spillet er låst".</param>
        /// <param name="Detail">The message from the domain, e.g. who holds the lock.</param>
        /// <param name="Status">The HTTP status code.</param>
        public sealed record ProblemDetailsResponse(string? Title, string? Detail, int? Status);
}
