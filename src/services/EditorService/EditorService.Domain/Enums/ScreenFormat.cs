using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Enums
{
        /// <summary>
        /// The shape of the screen a game is made for. Positions are in percent and sizes follow the shorter side,
        /// so the game fits any screen of this shape. A screen with another shape shows the game with black edges.
        /// </summary>
        public enum ScreenFormat
        {
                /// <summary>Wide, lying screen (16:9). The default, like most TVs and monitors.</summary>
                Landscape16x9,

                /// <summary>Tall, standing screen (9:16), e.g. a screen mounted on its side.</summary>
                Portrait9x16,

                /// <summary>Almost square, lying screen (4:3), like older screens and many tablets.</summary>
                Standard4x3,

                /// <summary>Square screen (1:1).</summary>
                Square1x1
        }
}
