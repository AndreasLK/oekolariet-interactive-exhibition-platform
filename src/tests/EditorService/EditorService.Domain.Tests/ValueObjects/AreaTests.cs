using EditorService.Domain.Exceptions;
using EditorService.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Tests.ValueObjects
{
        /// <summary>
        /// Tests the rules of an area on the game screen where an item can appear.
        /// </summary>
        public class AreaTests
        {
                /// <summary>An area inside the screen keeps its values.</summary>
                [Fact]
                public void CreateWithValidValuesKeepsValues()
                {
                        // Act
                        Area area = new(x: 10, y: 20, width: 30, height: 40);

                        // Assert
                        Assert.Equal(expected: 10, actual: area.X);
                        Assert.Equal(expected: 20, actual: area.Y);
                        Assert.Equal(expected: 30, actual: area.Width);
                        Assert.Equal(expected: 40, actual: area.Height);
                }

                /// <summary>An area that ends exactly at the edge of the screen is allowed.</summary>
                [Fact]
                public void CreateThatEndsAtEdgeIsAllowed()
                {
                        // Act
                        Area area = new(x: 80, y: 90, width: 20, height: 10);

                        // Assert
                        Assert.Equal(expected: 100, actual: area.X + area.Width);
                        Assert.Equal(expected: 100, actual: area.Y + area.Height);
                }

                /// <summary>A corner outside the screen is rejected.</summary>
                [Theory]
                [InlineData(-1, 10)]    // X is left of the screen
                [InlineData(10, -1)]    // Y is above the screen
                public void CreateWithCornerOutsideScreenThrows(double x, double y)
                {
                        // Act: try to create the area, but do not run it yet.
                        Action createArea = () => new Area(x: x, y: y, width: 10, height: 10);

                        // Assert: creating the area must fail.
                        Assert.Throws<DomainValidationException>(testCode: createArea);
                }

                /// <summary>An area without a size is rejected.</summary>
                [Theory]
                [InlineData(0, 10)]             // Width is 0
                [InlineData(10, 0)]             // Height is 0
                [InlineData(-5, 10)]            // Width is negative
                [InlineData(double.NaN, 10)]    // Width is not a number
                public void CreateWithoutSizeThrows(double width, double height)
                {
                        // Act: try to create the area, but do not run it yet.
                        Action createArea = () => new Area(x: 10, y: 10, width: width, height: height);

                        // Assert: creating the area must fail.
                        Assert.Throws<DomainValidationException>(testCode: createArea);
                }

                /// <summary>An area that goes outside the screen is rejected, even if the corner is on the screen.</summary>
                [Theory]
                [InlineData(90, 10, 20, 10)]     // 90 + 20 = 110, too wide
                [InlineData(10, 90, 10, 20)]     // 90 + 20 = 110, too high
                [InlineData(100, 100, 20, 10)]   // Corner is on the edge, but the area goes outside
                public void CreateThatGoesOutsideScreenThrows(double x, double y, double width, double height)
                {
                        // Act: try to create the area, but do not run it yet.
                        Action createArea = () => new Area(x: x, y: y, width: width, height: height);

                        // Assert: creating the area must fail.
                        Assert.Throws<DomainValidationException>(testCode: createArea);
                }
        }
}
