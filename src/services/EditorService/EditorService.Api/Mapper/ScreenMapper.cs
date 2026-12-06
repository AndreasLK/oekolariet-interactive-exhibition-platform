using EditorService.Facade.DTOs.Screens;
using EditorService.Sdk.Screens.Responses;

namespace EditorService.Api.Mapper
{
        /// <summary>
        /// Translates screens between the Facade (inside) and the Sdk (outside).
        /// </summary>
        public static class ScreenMapper
        {
                /// <summary>Turns a screen from the application layer into a response for the editor.</summary>
                /// <param name="dto">The screen from the application layer.</param>
                /// <returns>The response.</returns>
                public static ScreenResponse ToResponse(ScreenDto dto)
                {
                        return new ScreenResponse(
                                Id: dto.Id,
                                Name: dto.Name,
                                Location: dto.Location,
                                IsOnline: dto.IsOnline,
                                CanAcceptChanges: dto.CanAcceptChanges,
                                ResolutionWidth: dto.ResolutionWidth,
                                ResolutionHeight: dto.ResolutionHeight);
                }
        }
}
