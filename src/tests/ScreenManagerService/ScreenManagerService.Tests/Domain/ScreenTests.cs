using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Domain.ValueObjects;

namespace ScreenManagerService.Tests.Domain;

/// <summary>
/// Unit tests for <see cref="Screen"/>, <see cref="MacAddress"/>, and <see cref="ScreenCommand"/>.
/// </summary>
public sealed class ScreenTests
{
        [Theory]
        [InlineData("aa-bb-cc-dd-ee-ff", "AA:BB:CC:DD:EE:FF")]
        [InlineData("aabbccddeeff", "AA:BB:CC:DD:EE:FF")]
        [InlineData("AA:BB:CC:DD:EE:FF", "AA:BB:CC:DD:EE:FF")]
        public void MacAddress_Parse_NormalizesSupportedFormats(string raw, string expected)
        {
                MacAddress parsed = MacAddress.Parse(rawMac: raw);
                Assert.Equal(expected: expected, actual: parsed.Value);
        }

        [Theory]
        [InlineData("")]
        [InlineData("invalid-mac")]
        [InlineData("AA:BB:CC:DD:EE")]
        public void MacAddress_Parse_InvalidFormat_ThrowsDomainValidationException(string raw)
        {
                Assert.Throws<DomainValidationException>(testCode: () => MacAddress.Parse(rawMac: raw));
        }

        [Fact]
        public void ScreenEntity_LifecycleTransitions_UpdateStatusAndTimestamps()
        {
                DateTimeOffset created = new DateTimeOffset(year: 2026, month: 11, day: 28, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);
                string hash = new string(c: 'a', count: 64);

                Screen entity = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-lobby-1",
                        macAddress: "aa-bb-cc-dd-ee-01",
                        name: "Lobby",
                        location: "Floor 1",
                        localIpAddress: "192.168.1.50",
                        reachableBaseUrl: "http://192.168.1.50:8080",
                        specs: null,
                        secretHash: hash,
                        utcNow: created);

                Assert.Equal(expected: ScreenRegistrationStatus.Pending, actual: entity.RegistrationStatus);
                Assert.Equal(expected: ScreenPresenceStatus.Offline, actual: entity.ResolveEffectivePresence(utcNow: created, heartbeatTimeout: TimeSpan.FromSeconds(seconds: 30)));

                DateTimeOffset approvedAt = created.AddMinutes(minutes: 1);
                entity.Approve(utcNow: approvedAt);
                Assert.Equal(expected: ScreenRegistrationStatus.Approved, actual: entity.RegistrationStatus);
                Assert.Equal(expected: approvedAt, actual: entity.ApprovedAtUtc);

                string newHash = new string(c: 'b', count: 64);
                entity.RotateSecret(newSecretHash: newHash, utcNow: approvedAt.AddMinutes(minutes: 1));
                Assert.Equal(expected: newHash, actual: entity.SecretHash);

                DateTimeOffset revokedAt = approvedAt.AddMinutes(minutes: 2);
                entity.Revoke(utcNow: revokedAt);
                Assert.Equal(expected: ScreenRegistrationStatus.Revoked, actual: entity.RegistrationStatus);
                Assert.Equal(expected: revokedAt, actual: entity.RevokedAtUtc);
        }

        [Fact]
        public void ScreenCommandEntity_LifecycleAndExpiration_BehavesCorrectly()
        {
                DateTimeOffset created = new DateTimeOffset(year: 2026, month: 11, day: 28, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);
                ScreenCommand command = ScreenCommand.Create(
                        screenId: Guid.NewGuid(),
                        commandType: "UpdateUi",
                        httpMethod: "post",
                        targetPath: "/api/v1/ui/apply",
                        payloadJson: "{\"theme\":\"dark\"}",
                        headersJson: null,
                        ttlSeconds: 60,
                        utcNow: created);

                Assert.Equal(expected: ScreenCommandStatus.Pending, actual: command.Status);
                Assert.Equal(expected: "POST", actual: command.HttpMethod);
                Assert.False(condition: command.IsExpired(utcNow: created.AddSeconds(seconds: 59)));
                Assert.True(condition: command.IsExpired(utcNow: created.AddSeconds(seconds: 60)));

                command.MarkDispatched(utcNow: created.AddSeconds(seconds: 5));
                Assert.Equal(expected: ScreenCommandStatus.Dispatched, actual: command.Status);

                command.Acknowledge(succeeded: true, resultMessage: "Applied", utcNow: created.AddSeconds(seconds: 10));
                Assert.Equal(expected: ScreenCommandStatus.Acknowledged, actual: command.Status);
                Assert.Equal(expected: "Applied", actual: command.ResultMessage);
        }
}

