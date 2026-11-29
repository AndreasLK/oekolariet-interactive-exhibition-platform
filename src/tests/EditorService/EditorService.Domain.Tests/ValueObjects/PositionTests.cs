using EditorService.Domain.Exceptions;
using EditorService.Domain.ValueObjects;


namespace EditorService.Domain.Tests.ValueObjects
{
        /// <summary>
        /// Tests the rules of a position on the game screen.
        /// </summary>
        public class PositionTests
        {
                /// <summary>A position inside the screen keeps its values. 0 and 100 are the edges and are allowed.</summary>
                [Theory]
                [InlineData(0, 0)]
                [InlineData(50, 25)]
                [InlineData(100, 100)]
                public void CreateWithValuesOnScreenKeepsValues(double x, double y)
                {
                        // Act
                        Position position = new(x: x, y: y);

                        // Assert
                        Assert.Equal(expected: x, actual: position.X);
                        Assert.Equal(expected: y, actual: position.Y);
                }

                /// <summary>A position outside the screen is rejected.</summary>
                [Theory]
                [InlineData(-1, 50)]
                [InlineData(101, 50)]
                [InlineData(50, -1)]
                [InlineData(50, 101)]
                public void CreateWithValuesOutsideScreenThrows(double x, double y)
                {
                        // Act and Assert
                        Assert.Throws<DomainValidationException>(testCode: () => new Position(x: x, y: y));
                }

                /// <summary>NaN is not a number, so it is rejected.</summary>
                [Fact]
                public void CreateWithNaNThrows()
                {
                        // Act and Assert
                        Assert.Throws<DomainValidationException>(testCode: () => new Position(x: double.NaN, y: 10));
                }

                /// <summary>Two positions with the same values are equal, because a value object has no identity.</summary>
                [Fact]
                public void PositionsWithSameValuesAreEqual()
                {
                        // Arrange
                        Position first = new(x: 10, y: 20);
                        Position second = new(x: 10, y: 20);

                        // Assert
                        Assert.Equal(expected: first, actual: second);
                }
        }
}
