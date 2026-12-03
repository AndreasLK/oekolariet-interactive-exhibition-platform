using EditorService.Domain.Common;
using EditorService.Domain.Exceptions;
using EditorService.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Entities.SortingGames
{
        /// <summary>
        /// Represents a target in a sorting game that items are sorted into, e.g. a bin.
        /// A category receiver is shown on the screen with a color, an image, or both.
        /// Part of the <see cref="SortingGameEntity"/> aggregate and only changed through it.
        /// </summary>
        public sealed class CategoryReceiverEntity
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="CategoryReceiverEntity"/> class for EF Core.
                /// Use <see cref="Create"/> to make a new category receiver.
                /// </summary>
                private CategoryReceiverEntity()
                {
                }

                /// <summary>Gets the unique identifier of the category receiver.</summary>
                public Guid Id { get; private set; }

                /// <summary>Gets the name of the category receiver, e.g. "Plastic".</summary>
                public string Name { get; private set; } = string.Empty;

                /// <summary>Gets the color of the category receiver, e.g. "#1D9E75", or <see langword="null"/> if it uses an image.</summary>
                public string? Color { get; private set; }

                /// <summary>Gets the identifier of the image in Content Service, or <see langword="null"/> if it uses a color.</summary>
                public Guid? ImageId { get; private set; }

                /// <summary>Gets the position of the middle of the category receiver on the screen.</summary>
                public Position Position { get; private set; } = null!;

                /// <summary>Gets the size of the category receiver.</summary>
                public Scale Scale { get; private set; } = null!;

                /// <summary>
                /// Creates a new category receiver after checking all values.
                /// </summary>
                /// <param name="name">The name of the category receiver.</param>
                /// <param name="color">The color of the category receiver, or <see langword="null"/>.</param>
                /// <param name="imageId">The identifier of the image in Content Service, or <see langword="null"/>.</param>
                /// <returns>A new <see cref="CategoryReceiverEntity"/>.</returns>
                internal static CategoryReceiverEntity Create(string name, string? color, Guid? imageId)
                {
                        CategoryReceiverEntity category = new()
                        {
                                Id = Guid.NewGuid(),
                                Name = ValidateName(value: name, maxLength: DomainConstants.MAX_CATEGORY_RECEIVER_NAME_LENGTH, fieldName: "Category receiver name"),

                                // A new category receiver starts in the middle of the screen at normal size.
                                // The employee moves and resizes it on the editor screen afterwards.
                                Position = new Position(x: DomainConstants.DEFAULT_RECEIVER_POSITION_PERCENT, y: DomainConstants.DEFAULT_RECEIVER_POSITION_PERCENT),
                                Scale = Scale.Normal
                        };

                        category.UpdateAppearance(color: color, imageId: imageId);
                        return category;
                }

                /// <summary>
                /// Changes the name of the category receiver.
                /// </summary>
                /// <param name="name">The new name.</param>
                internal void UpdateName(string name)
                {
                        this.Name = ValidateName(value: name, maxLength: DomainConstants.MAX_CATEGORY_RECEIVER_NAME_LENGTH, fieldName: "Category receiver name");
                }

                /// <summary>
                /// Changes how the category receiver looks: a color, an image, both, or none.
                /// Without a color or an image, the game shows a default container.
                /// </summary>
                /// <param name="color">The new color, or <see langword="null"/>.</param>
                /// <param name="imageId">The new image identifier in Content Service, or <see langword="null"/>.</param>
                internal void UpdateAppearance(string? color, Guid? imageId)
                {
                        // 1. Color is optional.
                        if (string.IsNullOrWhiteSpace(value: color))
                        {
                                // No color was given, so the category receiver has no color.
                                this.Color = null;
                        }
                        else
                        {
                                // A color was given, so check that it is not too long.
                                this.Color = ValidateName(value: color, maxLength: DomainConstants.MAX_COLOR_LENGTH, fieldName: "Category receiver color");
                        }

                        // 2. Image is optional.
                        if (imageId is null || imageId == Guid.Empty)
                        {
                                // No image was given, so the category receiver has no image.
                                this.ImageId = null;
                        }
                        else
                        {
                                // An image was given, so save it.
                                this.ImageId = imageId;
                        }
                }

                /// <summary>
                /// Moves the category receiver to a new place on the screen.
                /// </summary>
                /// <param name="position">The new position of the middle of the category receiver.</param>
                internal void MoveTo(Position position)
                {
                        // Position checks itself, so we only need to check that it is there.
                        if (position is null)
                        {
                                throw new DomainValidationException(message: "Category receiver position is required.");
                        }

                        this.Position = position;
                }

                /// <summary>
                /// Changes the size of the category receiver.
                /// </summary>
                /// <param name="scale">The new size. Scale checks itself.</param>
                internal void Resize(Scale scale)
                {
                        if (scale is null)
                        {
                                throw new DomainValidationException(message: "Category receiver size is required.");
                        }

                        this.Scale = scale;
                }
                /// <summary>
                /// Checks that a text is not empty and not too long, and returns it without spaces at the ends.
                /// </summary>
                /// <param name="value">The text to check.</param>
                /// <param name="maxLength">The maximum number of characters allowed.</param>
                /// <param name="fieldName">The name of the field, used in the error message.</param>
                /// <returns>The trimmed text.</returns>

                private static string ValidateName(string value, int maxLength, string fieldName)
                {
                        if (string.IsNullOrWhiteSpace(value: value))
                        {
                                throw new DomainValidationException(message: $"{fieldName} cannot be null or whitespace.");
                        }

                        string trimmed = value.Trim();
                        if (trimmed.Length > maxLength)
                        {
                                throw new DomainValidationException(message: $"{fieldName} cannot exceed {maxLength} characters.");
                        }

                        return trimmed;
                }
        }
}

