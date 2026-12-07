using EditorService.Domain.Enums;

namespace EditorService.Domain.Tests.Enums
{
        public class ScreenFormatExtensionsTests
        {
                [Theory]
                [InlineData(ScreenFormat.Landscape16x9, 16, 9)]
                [InlineData(ScreenFormat.Portrait9x16, 9, 16)]
                [InlineData(ScreenFormat.Standard4x3, 4, 3)]
                [InlineData(ScreenFormat.Square1x1, 1, 1)]
                public void ToAspectRatio_KnownFormat_ReturnsWidthAndHeight(ScreenFormat format, int expectedWidth, int expectedHeight)
                {
                        // Act
                        (int width, int height) = format.ToAspectRatio();

                        // Assert
                        Assert.Equal(expected: expectedWidth, actual: width);
                        Assert.Equal(expected: expectedHeight, actual: height);
                }

                [Fact]
                public void ToAspectRatio_UnknownFormat_Throws()
                {
                        // Arrange
                        ScreenFormat unknown = (ScreenFormat)99;

                        // Act and Assert
                        Assert.Throws<ArgumentOutOfRangeException>(testCode: () => unknown.ToAspectRatio());
                }
        }
}
