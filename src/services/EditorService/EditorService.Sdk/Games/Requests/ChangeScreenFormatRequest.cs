using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Games.Requests
{
        /// <summary>
        /// The new shape of the screen the game is made for.
        /// </summary>
        /// <param name="ScreenFormat">One of the values in ScreenFormats, e.g. "Portrait9x16".</param>
        public sealed record ChangeScreenFormatRequest(string ScreenFormat);
}
