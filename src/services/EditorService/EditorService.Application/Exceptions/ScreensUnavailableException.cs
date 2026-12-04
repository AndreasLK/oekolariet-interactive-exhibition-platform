using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Exceptions
{
        /// <summary>
        /// Thrown when the list of exhibition screens cannot be fetched right now,
        /// e.g. because the screen service is down or too slow. Mapped to 503.
        /// </summary>
        public sealed class ScreensUnavailableException : Exception
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="ScreensUnavailableException"/> class.
                /// </summary>
                /// <param name="innerException">The original error. Kept so the real cause shows up in the logs.</param>
                public ScreensUnavailableException(Exception innerException)
                        : base(message: "The exhibition screens could not be fetched right now.", innerException: innerException)
                {
                }
        }
}
