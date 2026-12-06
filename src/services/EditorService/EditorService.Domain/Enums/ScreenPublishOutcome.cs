using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Enums
{
        /// <summary>
        /// What happened when a published game was sent to one screen.
        /// The editor turns each value into a Danish message for the employee.
        /// </summary>
        public enum ScreenPublishOutcome
        {
                /// <summary>The screen received the game and shows it now.</summary>
                Delivered,

                /// <summary>The screen is busy (a visitor is playing). The game waits in a queue
                /// and is shown when the current round is over.</summary>
                Queued,

                /// <summary>The screen is turned off or has no network. The employee can try again later.</summary>
                Offline,

                /// <summary>The screen is not approved, or has been revoked, in ScreenManager.</summary>
                NotApproved,

                /// <summary>The screen does not exist anymore.</summary>
                NotFound,

                /// <summary>Something else went wrong, e.g. ScreenManager did not answer. The employee can try again.</summary>
                Failed
        }
}
