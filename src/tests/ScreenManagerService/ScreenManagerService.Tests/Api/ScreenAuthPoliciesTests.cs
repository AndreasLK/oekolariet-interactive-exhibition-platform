using System.Security.Claims;
using ScreenManagerService.Api.Authentication;

namespace ScreenManagerService.Tests.Api;

/// <summary>
/// Unit tests verifying <see cref="ScreenAuthPolicies"/> role and permission boundaries.
/// </summary>
public sealed class ScreenAuthPoliciesTests
{
        private const string AUTHENTICATION_TYPE = "TestJwt";

        /// <summary>
        /// Verifies that an <c>Administrator</c> role satisfies both admin and publish policies.
        /// </summary>
        [Fact]
        public void AdministratorRole_SatisfiesAdminAndPublish()
        {
                ClaimsPrincipal user = CreatePrincipal(
                        claims: [new Claim(type: ScreenAuthPolicies.ROLE_CLAIM_TYPE, value: ScreenAuthPolicies.ROLE_ADMINISTRATOR)]);

                Assert.True(condition: ScreenAuthPolicies.IsAdmin(user: user));
                Assert.True(condition: ScreenAuthPolicies.CanPublish(user: user));
        }

        /// <summary>
        /// Verifies that a legacy WS-Federation <see cref="ClaimTypes.Role"/> claim with value <c>Admin</c> satisfies admin and publish policies.
        /// </summary>
        [Fact]
        public void LegacyWsFedAdminRoleClaim_SatisfiesAdminAndPublish()
        {
                ClaimsPrincipal user = CreatePrincipal(
                        claims: [new Claim(type: ClaimTypes.Role, value: ScreenAuthPolicies.ROLE_LEGACY_ADMIN)]);

                Assert.True(condition: ScreenAuthPolicies.IsAdmin(user: user));
                Assert.True(condition: ScreenAuthPolicies.CanPublish(user: user));
        }

        /// <summary>
        /// Verifies that a Staff user with <c>PublishGame</c> and <c>DeleteGame</c> can publish but is not an admin.
        /// </summary>
        [Fact]
        public void StaffWithPublishAndDeleteGame_CanPublishButIsNotAdmin()
        {
                ClaimsPrincipal user = CreatePrincipal(
                        claims:
                        [
                                new Claim(type: ScreenAuthPolicies.PERMISSION_CLAIM_TYPE, value: ScreenAuthPolicies.PERMISSION_PUBLISH_GAME),
                                new Claim(type: ScreenAuthPolicies.PERMISSION_CLAIM_TYPE, value: "DeleteGame")
                        ]);

                Assert.False(condition: ScreenAuthPolicies.IsAdmin(user: user));
                Assert.True(condition: ScreenAuthPolicies.CanPublish(user: user));
        }

        /// <summary>
        /// Verifies that LimitedStaff without <c>PublishGame</c> or admin claims is rejected by both policies.
        /// </summary>
        [Fact]
        public void LimitedStaff_SatisfiesNeitherAdminNorPublish()
        {
                ClaimsPrincipal user = CreatePrincipal(
                        claims:
                        [
                                new Claim(type: ScreenAuthPolicies.PERMISSION_CLAIM_TYPE, value: "CreateGame"),
                                new Claim(type: ScreenAuthPolicies.PERMISSION_CLAIM_TYPE, value: "EditOwnDraft")
                        ]);

                Assert.False(condition: ScreenAuthPolicies.IsAdmin(user: user));
                Assert.False(condition: ScreenAuthPolicies.CanPublish(user: user));
        }

        private static ClaimsPrincipal CreatePrincipal(IEnumerable<Claim> claims)
        {
                // Match AuthService's MapInboundClaims=false token claim types ("name" and "role").
                ClaimsIdentity identity = new(
                        claims: claims,
                        authenticationType: AUTHENTICATION_TYPE,
                        nameType: ScreenAuthPolicies.NAME_CLAIM_TYPE,
                        roleType: ScreenAuthPolicies.ROLE_CLAIM_TYPE);

                return new ClaimsPrincipal(identity: identity);
        }
}

