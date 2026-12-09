using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Exceptions
{
        /// <summary>
        /// Thrown when HighscoreService cannot be reached right now,
        /// e.g. because it is down, too slow or refuses the call. Mapped to 503.
        /// </summary>
        public sealed class HighscoresUnavailableException : Exception
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="HighscoresUnavailableException"/> class.
                /// </summary>
                /// <param name="innerException">The original error. Kept so the real cause shows up in the logs.</param>
                public HighscoresUnavailableException(Exception innerException)
                        : base(message: "HighscoreService could not be reached right now.", innerException: innerException)
                {
                }
        }
}
