using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Errors
{
        /// <summary>
        /// Thrown when the Editor API answers with an error, e.g. 409 when the lock is wrong.
        /// The UI catches it and shows the message to the employee.
        /// </summary>
        public sealed class EditorApiException : Exception
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="EditorApiException"/> class.
                /// </summary>
                /// <param name="statusCode">The HTTP status code from the API.</param>
                /// <param name="title">The short heading from the API.</param>
                /// <param name="message">The message to show the employee.</param>
                public EditorApiException(int statusCode, string title, string message)
                        : base(message: message)
                {
                        this.StatusCode = statusCode;
                        this.Title = title;
                }

                /// <summary>Gets the HTTP status code, e.g. 409.</summary>
                public int StatusCode { get; }

                /// <summary>Gets the short heading, e.g. "Spillet er låst".</summary>
                public string Title { get; }
        }
}
