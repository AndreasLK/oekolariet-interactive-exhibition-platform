using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.DTOs.Screens
{
        /// <summary>
        /// One exhibition screen the game can be published to.
        /// </summary>
        public sealed record ScreenDto
        {
                /// <summary>Gets the unique identifier of the screen.</summary>
                public required Guid Id { get; init; }

                /// <summary>Gets the name of the screen, e.g. "Kælderen – affaldssortering".</summary>
                public required string Name { get; init; }

                /// <summary>Gets where the screen is, e.g. "Økolariet, kælderen", or null.</summary>
                public string? Location { get; init; }

                /// <summary>Gets a value indicating whether the screen is online right now.</summary>
                public required bool IsOnline { get; init; }

                /// <summary>Gets a value indicating whether the screen is idle. False while a visitor is playing.</summary>
                public required bool CanAcceptChanges { get; init; }

                /// <summary>Gets the width of the screen in pixels, or null if unknown.</summary>
                public int? ResolutionWidth { get; init; }

                /// <summary>Gets the height of the screen in pixels, or null if unknown.</summary>
                public int? ResolutionHeight { get; init; }
        }
}
