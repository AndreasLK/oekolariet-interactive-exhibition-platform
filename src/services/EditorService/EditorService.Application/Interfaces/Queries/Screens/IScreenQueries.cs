using EditorService.Facade.DTOs.Screens;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.Queries.Screens
{
        /// <summary>
        /// Reads the exhibition screens. Infrastructure gets them from ScreenManager.
        /// </summary>
        public interface IScreenQueries
        {
                /// <summary>
                /// Gets the approved screens the game can be published to.
                /// </summary>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>The screens, with whether each is online and idle.</returns>
                public Task<IReadOnlyList<ScreenDto>> GetApprovedScreensAsync(CancellationToken cancellationToken);
        }
}
