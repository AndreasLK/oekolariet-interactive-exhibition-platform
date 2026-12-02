namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>PATCH /api/v1/screens/{id}</c>.
/// </summary>
/// <remarks>
/// Unlike the internal <c>ScreenManagerService.Facade.Requests.UpdateScreenMetadataRequest</c> command, this SDK
/// model omits <c>ScreenId</c> because it is supplied in the <c>PATCH</c> route parameter.
/// <para>
/// Combined with <see cref="Common.SdkConstants.JSON_SERIALIZER_OPTIONS"/> (<c>WhenWritingNull</c>), <see langword="null"/>
/// properties are omitted from the wire payload so partial updates only transmit supplied fields.
/// What we gain (Pros): Clean PATCH payloads and no redundant route ID. What we lose (Cons): Explicit API-layer
/// mapping into the Facade command, and <see langword="null"/> cannot explicitly clear an existing field over JSON.
/// </para>
/// </remarks>
/// <param name="Name">Updated administrative display name, or <see langword="null"/> if not supplied.</param>
/// <param name="Location">Updated physical exhibition placement, or <see langword="null"/> if not supplied.</param>
/// <param name="ReachableBaseUrl">Updated direct HTTP(S) base URL for LAN forwarding, or <see langword="null"/> if not supplied.</param>
/// <param name="Specs">Updated hardware and runtime specifications, or <see langword="null"/> to leave specs unchanged.</param>
public sealed record UpdateScreenMetadataRequest(
        string? Name,
        string? Location,
        string? ReachableBaseUrl,
        ScreenSpecsContract? Specs);

