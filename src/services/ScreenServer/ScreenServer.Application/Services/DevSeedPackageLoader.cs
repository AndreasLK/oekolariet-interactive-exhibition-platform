namespace ScreenServer.Application.Services;

using System.Security.Cryptography;
using ScreenServer.Domain.Entities;

/// <summary>
/// Builds a self-contained sample <c>ALKsPersonalUI.Json</c> exhibition package for standalone and offline demos.
/// </summary>
public sealed class DevSeedPackageLoader
{
        /// <summary>
        /// Minimal 1x1 transparent PNG embedded as base64 so the sample bundle has a verifiable local asset without Content Service.
        /// </summary>
        private const string SAMPLE_BADGE_PNG_BASE64 =
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

        /// <summary>
        /// Deterministic identifier for the embedded sample badge image.
        /// </summary>
        private static readonly Guid SAMPLE_IMAGE_ID = Guid.Parse(input: "22222222-2222-2222-2222-222222222222");

        private readonly PackageIntegrityVerifier _verifier;

        /// <summary>
        /// Initializes a new instance of <see cref="DevSeedPackageLoader"/>.
        /// </summary>
        /// <param name="verifier">Canonical bundle checksum calculator.</param>
        public DevSeedPackageLoader(PackageIntegrityVerifier verifier)
        {
                ArgumentNullException.ThrowIfNull(argument: verifier);
                this._verifier = verifier;
        }

        /// <summary>
        /// Creates a valid, checksum-sealed sample UI bundle ready for local deployment.
        /// </summary>
        /// <returns>A complete <see cref="ScreenBundlePackage"/>.</returns>
        public ScreenBundlePackage CreateSamplePackage()
        {
                // Decode and hash the inline PNG first so the bundle's asset manifest matches ContentService's checksum contract.
                byte[] imageBytes = Convert.FromBase64String(s: SAMPLE_BADGE_PNG_BASE64);
                string imageHash = Convert.ToHexStringLower(inArray: SHA256.HashData(source: imageBytes));

                // InlineBase64Content lets LocalPackageStore write the asset to disk without calling ContentService.
                ScreenBundleAsset asset = new(
                        ImageId: SAMPLE_IMAGE_ID,
                        PictureReference: $"picture.seed.{SAMPLE_IMAGE_ID:D}",
                        ExternalId: $"seed_{SAMPLE_IMAGE_ID:D}",
                        ContentType: "image/png",
                        SizeBytes: imageBytes.Length,
                        Sha256Hash: imageHash,
                        InlineBase64Content: SAMPLE_BADGE_PNG_BASE64);

                string implementationJson = BuildSampleDocumentJson(pictureReference: asset.PictureReference);

                // Compute the canonical BundleChecksum over the unsigned package so startup verification passes identically to remote pushes.
                ScreenBundlePackage unsignedPackage = new(
                        TemplateId: null,
                        TemplateSchemaJson: null,
                        ImplementationJson: implementationJson,
                        Assets: [asset],
                        BundleChecksum: string.Empty,
                        SequenceVersion: 1);

                string checksum = this._verifier.ComputeBundleChecksum(package: unsignedPackage);
                return unsignedPackage with { BundleChecksum = checksum };
        }

        /// <summary>
        /// Builds the three-view sample Eco-Quiz JSON layout referencing <paramref name="pictureReference"/>.
        /// </summary>
        /// <param name="pictureReference">Canonical <c>picture.{node}.{guid}</c> token embedded in the welcome view.</param>
        /// <returns>Raw <c>ALKsPersonalUI.Json</c> document text.</returns>
        private static string BuildSampleDocumentJson(string pictureReference)
        {
                const string TEMPLATE = """
                {
                  "id": "oekolariet-eco-quiz-sample",
                  "title": "Oekolariet Eco-Quiz",
                  "themePreset": "Default",
                  "initialState": {
                    "playerName": "", "playerAge": 12, "score": 0,
                    "sanitizedPlayerName": "", "playerRank": 0,
                    "lastSubmitStatus": "", "statsSummary": "Ready",
                    "isGuestActive": false
                  },
                  "initialView": "welcome",
                  "views": {
                    "welcome": {
                      "type": "Column",
                      "props": { "Gap": "16px", "Padding": "24px" },
                      "children": [
                        { "type": "Image", "props": { "Src": "__PICTURE_REF__", "Alt": "Oekolariet Badge", "Width": "64px", "Height": "64px" } },
                        { "type": "Text", "text": "Oekolariet Interactive Quiz", "props": { "Variant": "H2" } },
                        { "type": "TextInput", "bindKey": "playerName", "props": { "Label": "Your Name", "Placeholder": "Enter name" } },
                        { "type": "NumberInput", "bindKey": "playerAge", "props": { "Label": "Age" } },
                        {
                          "type": "ActionButton",
                          "props": { "Text": "Start & Load Leaderboard" },
                          "events": {
                            "click": [
                              { "type": "SetState", "key": "score", "value": 100 },
                              { "type": "SetState", "key": "isGuestActive", "value": true },
                              { "type": "HostCommand", "target": "SetGuestSession", "payloadKeys": ["isGuestActive"] },
                              { "type": "HostCommand", "target": "FetchLeaderboard", "payloadKeys": [] },
                              { "type": "Navigate", "target": "play" }
                            ]
                          }
                        }
                      ]
                    },
                    "play": {
                      "type": "Column",
                      "props": { "Gap": "16px", "Padding": "24px" },
                      "children": [
                        { "type": "Text", "text": "Score: {{score}} | Name: {{playerName}}" },
                        { "type": "ActionButton", "props": { "Text": "+50 Eco Points" }, "events": { "click": [{ "type": "IncrementState", "key": "score", "delta": 50 }] } },
                        {
                          "type": "ActionButton",
                          "props": { "Text": "Submit Score" },
                          "events": {
                            "click": [
                              { "type": "HostCommand", "target": "SubmitScore", "payloadKeys": ["playerName", "playerAge", "score"] },
                              { "type": "HostCommand", "target": "FetchStats", "payloadKeys": [] },
                              { "type": "Navigate", "target": "results" }
                            ]
                          }
                        }
                      ]
                    },
                    "results": {
                      "type": "Column",
                      "props": { "Gap": "16px", "Padding": "24px" },
                      "children": [
                        { "type": "Text", "text": "Recorded for {{sanitizedPlayerName}} - Rank #{{playerRank}}" },
                        { "type": "Text", "text": "{{statsSummary}}" },
                        { "type": "ActionButton", "props": { "Text": "Play Again" }, "events": { "click": [{ "type": "ResetSession" }, { "type": "SetState", "key": "isGuestActive", "value": false }, { "type": "HostCommand", "target": "SetGuestSession", "payloadKeys": ["isGuestActive"] }, { "type": "Navigate", "target": "welcome" }] } }
                      ]
                    }
                  }
                }
                """;

                return TEMPLATE.Replace(oldValue: "__PICTURE_REF__", newValue: pictureReference, comparisonType: StringComparison.Ordinal);
        }
}

