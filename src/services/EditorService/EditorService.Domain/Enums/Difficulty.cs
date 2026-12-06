using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Enums
{
        /// <summary>
        /// How hard a game is for the visitors, judged from how close their average score is to the max score.
        /// </summary>
        public enum Difficulty
        {
                /// <summary>Too few plays, or the game has no items, so it cannot be judged yet.</summary>
                NotEnoughData,

                /// <summary>The average score is far below the max score.</summary>
                TooHard,

                /// <summary>The average score is in the middle. This is what the game should aim for.</summary>
                Fitting,

                /// <summary>The average score is close to the max score.</summary>
                TooEasy
        }
}
