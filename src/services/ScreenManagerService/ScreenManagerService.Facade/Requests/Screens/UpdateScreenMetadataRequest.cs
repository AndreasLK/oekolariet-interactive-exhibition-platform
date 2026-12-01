using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to update editable administrative metadata and hardware specs for a registered screen.
/// </summary>
/// <remarks>
/// Unlike the SDK HTTP body (<c>UpdateScreenMetadataRequest</c> in <c>ScreenManagerService.Sdk</c>), this Facade command
/// carries <paramref name="ScreenId"/> bound from the <c>PATCH</c> route parameter.
/// <para>
/// Field semantics: Passing <see langword="null"/> or whitespace for <paramref name="Name"/>, <paramref name="Location"/>,
/// or <paramref name="ReachableBaseUrl"/> clears those fields to <see langword="null"/>, whereas passing <see langword="null"/>
/// for <paramref name="Specs"/> preserves existing hardware specifications.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the screen being updated.</param>
/// <param name="Name">Updated administrative display name, or <see langword="null"/> if not supplied.</param>
/// <param name="Location">Updated physical exhibition location, or <see langword="null"/> if not supplied.</param>
/// <param name="ReachableBaseUrl">Updated direct HTTP(S) base URL for LAN forwarding, or <see langword="null"/> if not supplied.</param>
/// <param name="Specs">Updated hardware and runtime specifications, or <see langword="null"/> to leave specs unchanged.</param>
public sealed record UpdateScreenMetadataRequest(
        Guid ScreenId,
        string? Name,
        string? Location,
        string? ReachableBaseUrl,
        ScreenSpecsDto? Specs);

