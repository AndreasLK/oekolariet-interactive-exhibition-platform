namespace ScreenServer.Domain.Entities;

/// <summary>
/// Represents the persisted Screen Manager enrollment identity and bearer secret for this edge node.
/// </summary>
/// <param name="ScreenId">Unique server-assigned screen identifier.</param>
/// <param name="NodeId">Stable node identifier used during enrollment.</param>
/// <param name="Secret">One-time bearer secret used to construct <c>scr_&lt;id&gt;.&lt;secret&gt;</c> tokens.</param>
/// <param name="RegistrationStatus">Last observed registration status (<c>Pending</c>, <c>Approved</c>, or <c>Revoked</c>).</param>
public sealed record ScreenManagerIdentity(
        Guid ScreenId,
        string NodeId,
        string Secret,
        string RegistrationStatus);

