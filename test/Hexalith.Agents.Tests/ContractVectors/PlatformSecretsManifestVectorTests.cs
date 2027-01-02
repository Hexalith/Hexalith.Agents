using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

using Shouldly;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Story 5.28 (R15): deterministic offline wire-vector confirmation of Platform Story 12.5
/// (<c>EXT-SECRETS-BASE-1</c>) <c>SoloOperatorV1</c> RFC 8785 manifest canonicalization and HMAC-SHA-256
/// verification across <c>M1</c>–<c>M6</c> using synthetic inputs and zero network calls.
/// </summary>
public sealed class PlatformSecretsManifestVectorTests
{
    private const string CanonicalBody =
        """{"AssuranceProfile":"SoloOperatorV1","DecisionPins":[{"AffectedEvaluations":["A","B"],"DecisionId":"fixture","DecisionVersion":"1","Outcome":"fixture"}],"DigestKeyVersion":"fixture-1","IssuedAt":"2026-12-27T00:00:00Z","ManifestVersion":"fixture-v1","OperationGateMatrixVersion":9,"ReleaseProfile":"RQ-R0","TopologyPosture":"SingleNodePilot"}""";

    private const string ExpectedCanonicalTag = "2961168e356831f4d058ea45ad0b25ba29607909df38ef2a0ec5651337096c4c";
    private const string ExpectedUnicodeTag = "bbf001f613e5bb08cf29082382df7150a1e99a2bcd53e79a787375c40bff4cee";
    private const string ExpectedCanonicalDocumentSha256 = "43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625";
    private const string KeyVersion = "fixture-1";
    private const string SyntheticLocation = "location-canary-581";

    private static readonly byte[] SyntheticManifestKey = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

    /// <summary>
    /// All 32 <c>manifestVectors</c> SHA-256 entries pinned in Platform Story 12.5 <c>synthetic/installation.json</c>
    /// at commit <c>3bfe61806006ffb907b5b9c7d316111f5bdb865a</c>, paired with their expected canonicalization stage,
    /// parsed <c>DigestKeyVersion</c>, and offline verification outcome.
    /// </summary>
    public static TheoryData<string, string, string, bool, string?, bool> PlatformManifestVectors => new()
    {
        { "M1.canonical.A", "canonical", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M1.reordered.A", "reordered", "7bcbf64c54c52f3f2bee46c57048e7df7a7f457cdefd4ad193e4ff80877e45c4", true, KeyVersion, true },
        { "M2.unicode.A", "unicode", "3a8988e2cc09291258256b46bf1658245922f682fe7605fcce3fde79d4dec56f", true, KeyVersion, true },
        { "M2.outcome.A", "outcome", "97e67b5cfd67f6b9f80d5fe8dc3a9e21405272b6c95691cd29ea2aea9e30ba78", true, KeyVersion, false },
        { "M2.order.A", "order", "e29e3486d046a2527c79fb5fce352992cc88e052d1e8277976592a7a7a77f534", true, KeyVersion, false },
        { "M2.first.A", "first", "a672461c18ad034da542290e59ca322c352f8aa703bb15a6493ec1fe0a516858", true, KeyVersion, false },
        { "M2.last.A", "last", "27d7ec2f55ed29ddd7246a2cd8a2bf15b0104c936fccbbf38fd0f50e161a2c76", true, KeyVersion, false },
        { "M2.extra.A", "extra", "65a712b7f8958df081c34dd9bb898e2ad7491be4ade56e47a8f0335bd6c08772", true, KeyVersion, false },
        { "M3.missing.A", "missing", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", false, null, false },
        { "M3.invalid.A", "invalid", "021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96", false, null, false },
        { "M3.duplicate.A", "duplicate", "062a5e88ee420a87996b93e0cdb1deb01eeafa2d33801ab14dc2c413002b49d8", false, null, false },
        { "M3.omission.A", "omission", "b16bf160a849dcc98b64970f075e681f9d7bc39f6718dfd4c3dcaae4d7538a7c", false, null, false },
        { "M3.noTag.A", "noTag", "ff8274b3f600588105e9ea786de7a36f61c2710104ce837dd37aeeba3f3a30cd", false, null, false },
        { "M3.short.A", "short", "3a012e96624d6552f82ab2e97803f7be63a86967da28c3a694081142c26047e9", false, null, false },
        { "M3.malformed.A", "malformed", "8c7d302311160ed308b6e53a8ef23c733d55c496786864271086ea9d12ad6359", false, null, false },
        { "M4.unknown.A", "unknown", "b0166e240b856ebb2bbdb73a409bae543b714420da1d91696345764e3b15655d", true, "unknown", false },
        { "M4.tenantA.A", "tenantA", "cdeaf862e8a035657cb9f048e3c67dba74a9fa1b069054d1d8aea524705b78fb", true, KeyVersion, false },
        { "M4.tenantB.A", "tenantB", "23b3a478b063e114f4cbb76419f2da1f74e0d5d33cd295b8560888a4ab0f577a", true, KeyVersion, false },
        { "M4.observation.A", "observation", "7f58862f3b7c3b7ff32ba4e7d3a049fc4e8477238394ef8824856e15fcd201d2", true, KeyVersion, false },
        { "M4.envelope.A", "envelope", "eeba06a8b25f47e351f152c2d525c6cf37aa076d12f0d84912844579f7d3f7a8", true, KeyVersion, false },
        { "M4.digest.A", "digest", "cdeaf862e8a035657cb9f048e3c67dba74a9fa1b069054d1d8aea524705b78fb", true, KeyVersion, false },
        { "M4.private.A", "private", "8dfd0f746bb11111ab84dae9f381436391b1a3b55ca90b6ab437e80522103585", true, KeyVersion, false },
        { "M4.export.A", "export", "78fd4bfe62fd767d8ebf450cafdf7cc505f518153521155a879b28374f8c070d", true, KeyVersion, false },
        { "M4.wrongBinding.A", "wrongBinding", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.profile.A", "profile", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.changedProfile.A", "changedProfile", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.before.A", "before", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.expiry.A", "expiry", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.revoked.A", "revoked", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.drift.A", "drift", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M5.unbound.A", "unbound", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
        { "M6.failure.A", "failure", ExpectedCanonicalDocumentSha256, true, KeyVersion, true },
    };

    /// <summary>
    /// Confirms all 32 Platform Story 12.5 manifest vectors match their pinned SHA-256 digests,
    /// distinct parse/version/HMAC failure stages (<c>M3</c> parse vs. <c>M4.unknown</c> version vs. <c>M2</c>/<c>M4</c> tag),
    /// and expected offline verification verdicts.
    /// </summary>
    [Theory]
    [MemberData(nameof(PlatformManifestVectors))]
    public void PlatformManifestVectorsMatchPinnedDigestsAndOfflineVerdicts(
        string caseId,
        string scenario,
        string expectedSha256,
        bool expectedCanonicalized,
        string? expectedParsedVersion,
        bool expectedOfflineValid)
    {
        string document = BuildPlatformManifest(scenario);
        byte[] utf8 = Encoding.UTF8.GetBytes(document);

        Convert.ToHexStringLower(SHA256.HashData(utf8)).ShouldBe(expectedSha256, caseId);

        bool canonicalized = SoloOperatorManifestVectorCodec.TryCanonicalize(
            utf8,
            out string parsedVersion,
            out _,
            out _);
        canonicalized.ShouldBe(expectedCanonicalized, caseId);
        if (expectedCanonicalized)
        {
            parsedVersion.ShouldBe(expectedParsedVersion, caseId);
        }

        bool verified = SoloOperatorManifestVectorCodec.TryVerify(
            utf8,
            SyntheticManifestKey,
            KeyVersion,
            out byte[] canonicalBody,
            out string computedTagHex);

        verified.ShouldBe(expectedOfflineValid, caseId);
        if (expectedOfflineValid)
        {
            string expectedTag = scenario == "unicode" ? ExpectedUnicodeTag : ExpectedCanonicalTag;
            computedTagHex.ShouldBe(expectedTag, caseId);
            Encoding.UTF8.GetString(canonicalBody).ShouldBe(
                scenario == "unicode"
                    ? CanonicalBody.Replace("\"Outcome\":\"fixture\"", "\"HmacTag\":\"nested\",\"Outcome\":\"café😀\"", StringComparison.Ordinal)
                    : CanonicalBody,
                caseId);
        }
    }

    /// <summary>
    /// Confirms the pinned Platform 12.5 inventory has exactly 32 distinct case IDs and that
    /// <c>M1.canonical.A</c>, <c>M1.reordered.A</c>, and <c>M2.unicode.A</c> have distinct raw digests.
    /// </summary>
    [Fact]
    public void PlatformManifestVectorInventoryHasAllThirtyTwoEntriesAndDistinctPositiveDigests()
    {
        var rows = PlatformManifestVectors.Select(row => (row.Data.Item1, row.Data.Item3)).ToArray();
        rows.Length.ShouldBe(32);
        rows.Select(r => r.Item1).Distinct(StringComparer.Ordinal).Count().ShouldBe(32);

        Dictionary<string, string> byId = rows.ToDictionary(r => r.Item1, r => r.Item2, StringComparer.Ordinal);
        new[] { byId["M1.canonical.A"], byId["M1.reordered.A"], byId["M2.unicode.A"] }
            .Distinct(StringComparer.Ordinal)
            .Count()
            .ShouldBe(3);

        foreach (string reusedId in new[]
        {
            "M4.wrongBinding.A", "M5.profile.A", "M5.changedProfile.A", "M5.before.A",
            "M5.expiry.A", "M5.revoked.A", "M5.drift.A", "M5.unbound.A", "M6.failure.A",
        })
        {
            byId[reusedId].ShouldBe(ExpectedCanonicalDocumentSha256, reusedId);
        }
    }

    /// <summary>
    /// Confirms <c>M1.canonical.A</c>, member-reordered/whitespace <c>M1.reordered.A</c>, and deeply reordered
    /// manifests produce identical canonical UTF-8 bytes and exact lowercase HMAC-SHA-256 tag.
    /// </summary>
    [Fact]
    public void CanonicalAndReorderedManifestsProduceIdenticalBytesAndKnownAnswerTag()
    {
        string canonicalDoc = BuildPlatformManifest("canonical");
        string reorderedDoc = BuildPlatformManifest("reordered");
        string whitespaceReorderedDoc = $$"""
            {
              "TopologyPosture": "SingleNodePilot",
              "HmacTag": "{{ExpectedCanonicalTag}}",
              "ReleaseProfile": "RQ-R0",
              "OperationGateMatrixVersion": 9,
              "ManifestVersion": "fixture-v1",
              "IssuedAt": "2026-12-27T00:00:00Z",
              "DigestKeyVersion": "fixture-1",
              "DecisionPins": [
                {
                  "Outcome": "fixture",
                  "DecisionVersion": "1",
                  "DecisionId": "fixture",
                  "AffectedEvaluations": [ "A", "B" ]
                }
              ],
              "AssuranceProfile": "SoloOperatorV1"
            }
            """;

        foreach (string doc in new[] { canonicalDoc, reorderedDoc, whitespaceReorderedDoc })
        {
            SoloOperatorManifestVectorCodec.TryVerify(
                Encoding.UTF8.GetBytes(doc),
                SyntheticManifestKey,
                KeyVersion,
                out byte[] body,
                out string tagHex).ShouldBeTrue();

            Encoding.UTF8.GetString(body).ShouldBe(CanonicalBody);
            tagHex.ShouldBe(ExpectedCanonicalTag);
        }
    }

    /// <summary>
    /// Confirms RFC 8785 UTF-16 code-unit key sorting (surrogate pair <c>😀</c> before <c>\uE000</c>),
    /// ECMAScript shortest binary64 serialization, control-char escaping, and nested <c>HmacTag</c>
    /// preservation against Platform Story 12.3's independent Node.js vector.
    /// </summary>
    [Fact]
    public void IndependentNodeJsUnicodeAndBinary64VectorMatchesExactTagAndDetectsNestedTagTamper()
    {
        const string expectedNodeJsTag = "3b6fb10f1fc33827ea60eb02568cd42128157a26678ce1247efc80c38c510fad";

        string body = CanonicalBody.Replace(
            "\"Outcome\":\"fixture\"",
            """
            "Outcome":"caf\u00e9\ud83d\ude00\n\"\\\/\u000F\u2028","HmacTag":"nested"
            """,
            StringComparison.Ordinal);
        body = body[..^1] + """
            ,"Extra":{"\uE000":true,"😀":[null,false,-0,1e-6,1e-7,1e21,1e20,333333333.33333329,5e-324]}}
            """;

        string signed = body[..^1] + ",\"HmacTag\":\"" + expectedNodeJsTag + "\"}";

        SoloOperatorManifestVectorCodec.TryVerify(
            Encoding.UTF8.GetBytes(signed),
            SyntheticManifestKey,
            KeyVersion,
            out byte[] canonicalBytes,
            out string computedTag).ShouldBeTrue();

        computedTag.ShouldBe(expectedNodeJsTag);

        string canonicalText = Encoding.UTF8.GetString(canonicalBytes);
        canonicalText.ShouldContain("\"HmacTag\":\"nested\"");
        canonicalText.IndexOf("\"😀\":", StringComparison.Ordinal)
            .ShouldBeLessThan(canonicalText.IndexOf("\"\uE000\":", StringComparison.Ordinal));
        canonicalText.ShouldContain("[null,false,0,0.000001,1e-7,1e+21,100000000000000000000,333333333.3333333,5e-324]");

        // Tampering the nested HmacTag must fail verification.
        string tampered = signed.Replace("\"HmacTag\":\"nested\"", "\"HmacTag\":\"changed\"", StringComparison.Ordinal);
        SoloOperatorManifestVectorCodec.TryVerify(
            Encoding.UTF8.GetBytes(tampered),
            SyntheticManifestKey,
            KeyVersion,
            out _,
            out _).ShouldBeFalse();
    }

    /// <summary>
    /// Confirms <c>RQ-R1a</c> and <c>RQ-R1b</c> manifests with <c>OffNodeResilient</c> posture, fractional UTC
    /// timestamps, and opaque <c>DigestKeyVersion</c> strings authenticate without rewriting.
    /// </summary>
    [Theory]
    [InlineData("RQ-R1a", "7e31d026b164d3094faef23443f78cdb6557a9294e88a5d8289056299f563a7a")]
    [InlineData("RQ-R1b", "b334836480286ad7390d37b613567d41e1f2d985c593c172c5307d353c43ca56")]
    public void StagedReleaseProfilesWithOffNodeResilientAndFractionalUtcTimestampAuthenticateWithoutRewriting(
        string releaseProfile,
        string expectedTag)
    {
        const string opaqueVersion = "Fixture-Key.2";
        string body = CanonicalBody
            .Replace("RQ-R0", releaseProfile, StringComparison.Ordinal)
            .Replace("SingleNodePilot", "OffNodeResilient", StringComparison.Ordinal)
            .Replace("00:00:00Z", "00:00:00.100Z", StringComparison.Ordinal)
            .Replace(KeyVersion, opaqueVersion, StringComparison.Ordinal);
        string signed = "{\"HmacTag\":\"" + expectedTag + "\"," + body[1..];

        SoloOperatorManifestVectorCodec.TryVerify(
            Encoding.UTF8.GetBytes(signed),
            SyntheticManifestKey,
            opaqueVersion,
            out byte[] canonicalBody,
            out string computedTag).ShouldBeTrue(releaseProfile);

        Encoding.UTF8.GetString(canonicalBody).ShouldBe(body);
        computedTag.ShouldBe(expectedTag);
    }

    /// <summary>
    /// Confirms <c>M4.wrongBinding.A</c> rejects a valid canonical manifest when evaluated under a substituted
    /// reserved-system <c>SecurityObservation</c> key instead of <c>ReleaseManifest</c>.
    /// </summary>
    [Fact]
    public void WrongKeyBindingRejectsCanonicalManifest()
    {
        byte[] observationKey = DeriveSyntheticKey("system", "SecurityObservation", "17");
        string canonicalDoc = BuildPlatformManifest("canonical");

        SoloOperatorManifestVectorCodec.TryVerify(
            Encoding.UTF8.GetBytes(canonicalDoc),
            observationKey,
            KeyVersion,
            out _,
            out _).ShouldBeFalse();
    }

    /// <summary>
    /// Confirms parity with Platform <c>ReleaseManifestCodec.TryRead</c>: canonical emission produces
    /// lowercase 64-hex, while decoding <c>HmacTag</c> via <c>Convert.FromHexString</c> accepts uppercase
    /// 64-hex representing the same 32-byte HMAC tag.
    /// </summary>
    [Fact]
    public void UppercaseHexHmacTagDecodesIdenticallyToLowercasePerPlatformReleaseManifestCodec()
    {
        string uppercaseDocument = "{\"HmacTag\":\"" + ExpectedCanonicalTag.ToUpperInvariant() + "\"," + CanonicalBody[1..];
        byte[] utf8 = Encoding.UTF8.GetBytes(uppercaseDocument);

        SoloOperatorManifestVectorCodec.TryCanonicalize(utf8, out string parsedVersion, out byte[] canonicalBody, out byte[] tagBytes)
            .ShouldBeTrue();
        parsedVersion.ShouldBe(KeyVersion);
        Encoding.UTF8.GetString(canonicalBody).ShouldBe(CanonicalBody);
        Convert.ToHexStringLower(tagBytes).ShouldBe(ExpectedCanonicalTag);

        SoloOperatorManifestVectorCodec.TryVerify(
            utf8,
            SyntheticManifestKey,
            KeyVersion,
            out _,
            out string computedTagHex).ShouldBeTrue();
        computedTagHex.ShouldBe(ExpectedCanonicalTag);
    }

    /// <summary>
    /// Confirms omitting any single mandatory root or <c>DecisionPins</c> field is rejected at parse/schema
    /// validation before version lookup or HMAC comparison even if re-signed.
    /// </summary>
    [Theory]
    [InlineData("AssuranceProfile")]
    [InlineData("DecisionPins")]
    [InlineData("DigestKeyVersion")]
    [InlineData("IssuedAt")]
    [InlineData("ManifestVersion")]
    [InlineData("OperationGateMatrixVersion")]
    [InlineData("ReleaseProfile")]
    [InlineData("TopologyPosture")]
    [InlineData("DecisionId")]
    [InlineData("DecisionVersion")]
    [InlineData("Outcome")]
    [InlineData("AffectedEvaluations")]
    public void OmittingAnyMandatoryFieldIsRejectedEvenWhenResigned(string fieldName)
    {
        JsonObject root = JsonNode.Parse(CanonicalBody)!.AsObject();
        bool removed = root.Remove(fieldName) || root["DecisionPins"]![0]!.AsObject().Remove(fieldName);
        removed.ShouldBeTrue(fieldName);

        string truncatedBody = root.ToJsonString();
        string resigned = SignBody(truncatedBody, SyntheticManifestKey);
        byte[] utf8 = Encoding.UTF8.GetBytes(resigned);

        SoloOperatorManifestVectorCodec.TryCanonicalize(utf8, out _, out _, out _).ShouldBeFalse(fieldName);
        SoloOperatorManifestVectorCodec.TryVerify(
            utf8,
            SyntheticManifestKey,
            KeyVersion,
            out _,
            out _).ShouldBeFalse(fieldName);
    }

    /// <summary>
    /// Confirms every malformed shape, empty collection, non-UTC-Z timestamp, duplicate property name,
    /// invalid matrix version, uppercase/malformed tag, and invalid UTF-8 input is rejected.
    /// </summary>
    [Theory]
    [InlineData("empty-decision-pins")]
    [InlineData("empty-affected-evaluations")]
    [InlineData("whitespace-affected-evaluation")]
    [InlineData("issued-at-plus-zero-offset")]
    [InlineData("issued-at-positive-offset")]
    [InlineData("issued-at-no-offset")]
    [InlineData("issued-at-lowercase-z")]
    [InlineData("issued-at-date-only")]
    [InlineData("issued-at-invalid-calendar-date")]
    [InlineData("issued-at-leading-space")]
    [InlineData("duplicate-escaped-property")]
    [InlineData("duplicate-nested-property")]
    [InlineData("long-hmac-tag")]
    [InlineData("leading-space-hmac-tag")]
    [InlineData("lowercase-property-hmac-tag")]
    [InlineData("matrix-version-8")]
    [InlineData("matrix-version-string")]
    [InlineData("matrix-version-float")]
    [InlineData("control-char-digest-key-version")]
    [InlineData("wrong-assurance-profile")]
    [InlineData("wrong-release-profile")]
    [InlineData("wrong-topology-posture")]
    [InlineData("trailing-json-tokens")]
    [InlineData("non-finite-number")]
    [InlineData("json-null-root")]
    [InlineData("json-array-root")]
    [InlineData("json-empty-object")]
    [InlineData("null-hmac-tag")]
    [InlineData("empty-hmac-tag")]
    [InlineData("blank-decision-id")]
    [InlineData("numeric-decision-version")]
    [InlineData("boolean-outcome")]
    [InlineData("null-affected-evaluation")]
    [InlineData("lone-surrogate-escape")]
    public void MalformedOrBroadenedFormatManifestVectorsAreRejected(string defect)
    {
        string document = defect switch
        {
            "empty-decision-pins" => SignBody(
                CanonicalBody[..CanonicalBody.IndexOf('[')] + "[]" + CanonicalBody[(CanonicalBody.LastIndexOf(']') + 1)..],
                SyntheticManifestKey),
            "empty-affected-evaluations" => SignBody(
                CanonicalBody.Replace("[\"A\",\"B\"]", "[]", StringComparison.Ordinal),
                SyntheticManifestKey),
            "whitespace-affected-evaluation" => SignBody(
                CanonicalBody.Replace("[\"A\",\"B\"]", "[\" \"]", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-plus-zero-offset" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-12-27T00:00:00+00:00", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-positive-offset" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-12-27T02:00:00+02:00", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-no-offset" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-12-27T00:00:00", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-lowercase-z" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-12-27T00:00:00z", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-date-only" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-12-27", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-invalid-calendar-date" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", "2026-02-30T00:00:00Z", StringComparison.Ordinal),
                SyntheticManifestKey),
            "issued-at-leading-space" => SignBody(
                CanonicalBody.Replace("2026-12-27T00:00:00Z", " 2026-12-27T00:00:00Z", StringComparison.Ordinal),
                SyntheticManifestKey),
            "duplicate-escaped-property" => BuildPlatformManifest("canonical")
                .Replace("\"DigestKeyVersion\"", "\"DigestKeyVersion\":\"other\",\"DigestKey\\u0056ersion\"", StringComparison.Ordinal),
            "duplicate-nested-property" => SignBody(
                CanonicalBody[..^1] + ",\"Extra\":{\"x\":1,\"x\":2}}",
                SyntheticManifestKey),
            "long-hmac-tag" => "{\"HmacTag\":\"" + ExpectedCanonicalTag + "00\"," + CanonicalBody[1..],
            "leading-space-hmac-tag" => "{\"HmacTag\":\" " + ExpectedCanonicalTag[1..] + "\"," + CanonicalBody[1..],
            "lowercase-property-hmac-tag" => "{\"hmacTag\":\"" + ExpectedCanonicalTag + "\"," + CanonicalBody[1..],
            "matrix-version-8" => SignBody(
                CanonicalBody.Replace(":9,", ":8,", StringComparison.Ordinal),
                SyntheticManifestKey),
            "matrix-version-string" => SignBody(
                CanonicalBody.Replace(":9,", ":\"9\",", StringComparison.Ordinal),
                SyntheticManifestKey),
            "matrix-version-float" => SignBody(
                CanonicalBody.Replace(":9,", ":9.0,", StringComparison.Ordinal),
                SyntheticManifestKey),
            "control-char-digest-key-version" => SignBody(
                CanonicalBody.Replace(KeyVersion, "fixture\\n1", StringComparison.Ordinal),
                SyntheticManifestKey),
            "wrong-assurance-profile" => SignBody(
                CanonicalBody.Replace("SoloOperatorV1", "DualControlV1", StringComparison.Ordinal),
                SyntheticManifestKey),
            "wrong-release-profile" => SignBody(
                CanonicalBody.Replace("RQ-R0", "RQ-R2", StringComparison.Ordinal),
                SyntheticManifestKey),
            "wrong-topology-posture" => SignBody(
                CanonicalBody.Replace("SingleNodePilot", "MultiRegion", StringComparison.Ordinal),
                SyntheticManifestKey),
            "trailing-json-tokens" => BuildPlatformManifest("canonical") + "{}",
            "non-finite-number" => SignBody(
                CanonicalBody[..^1] + ",\"Extra\":1e999}",
                SyntheticManifestKey),
            "json-null-root" => "null",
            "json-array-root" => "[]",
            "json-empty-object" => "{}",
            "null-hmac-tag" => "{\"HmacTag\":null," + CanonicalBody[1..],
            "empty-hmac-tag" => "{\"HmacTag\":\"\"," + CanonicalBody[1..],
            "blank-decision-id" => SignBody(
                CanonicalBody.Replace("\"DecisionId\":\"fixture\"", "\"DecisionId\":\"\"", StringComparison.Ordinal),
                SyntheticManifestKey),
            "numeric-decision-version" => SignBody(
                CanonicalBody.Replace("\"DecisionVersion\":\"1\"", "\"DecisionVersion\":1", StringComparison.Ordinal),
                SyntheticManifestKey),
            "boolean-outcome" => SignBody(
                CanonicalBody.Replace("\"Outcome\":\"fixture\"", "\"Outcome\":false", StringComparison.Ordinal),
                SyntheticManifestKey),
            "null-affected-evaluation" => SignBody(
                CanonicalBody.Replace("[\"A\",\"B\"]", "[null]", StringComparison.Ordinal),
                SyntheticManifestKey),
            "lone-surrogate-escape" => SignBody(
                CanonicalBody[..^1] + ",\"Extra\":\"\\ud800\"}",
                SyntheticManifestKey),
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

        byte[] utf8 = Encoding.UTF8.GetBytes(document);

        SoloOperatorManifestVectorCodec.TryCanonicalize(utf8, out _, out _, out _).ShouldBeFalse(defect);
        SoloOperatorManifestVectorCodec.TryVerify(
            utf8,
            SyntheticManifestKey,
            KeyVersion,
            out _,
            out _).ShouldBeFalse(defect);
    }

    /// <summary>
    /// Confirms invalid raw UTF-8 byte sequences fail closed during canonicalization before signature comparison.
    /// </summary>
    [Fact]
    public void InvalidUtf8BytesFailClosed()
    {
        byte[] corrupted = Encoding.UTF8.GetBytes(BuildPlatformManifest("canonical"));
        int index = Array.IndexOf(corrupted, (byte)'f');
        index.ShouldBeGreaterThanOrEqualTo(0);
        corrupted[index] = 0xFF;

        SoloOperatorManifestVectorCodec.TryCanonicalize(corrupted, out _, out _, out _).ShouldBeFalse();
        SoloOperatorManifestVectorCodec.TryVerify(
            corrupted,
            SyntheticManifestKey,
            KeyVersion,
            out _,
            out _).ShouldBeFalse();
    }

    private static byte[] DeriveSyntheticKey(string tenant, string purpose, string nativeVersion)
    {
        string path = $"{SyntheticLocation}/{tenant}/{purpose}";
        return tenant == "system" && purpose == "ReleaseManifest" && nativeVersion == "17"
            ? SyntheticManifestKey
            : SHA256.HashData(Encoding.UTF8.GetBytes("key-canary-932" + path + nativeVersion));
    }

    private static string SignBody(string body, byte[] key)
    {
        string tag = Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(body)));
        return "{\"HmacTag\":\"" + tag + "\"," + body[1..];
    }

    private static string BuildPlatformManifest(string scenario)
    {
        string text = scenario switch
        {
            "unknown" => CanonicalBody.Replace(KeyVersion, "unknown", StringComparison.Ordinal),
            "omission" => CanonicalBody.Replace("\"ReleaseProfile\":\"RQ-R0\",", string.Empty, StringComparison.Ordinal),
            "unicode" => CanonicalBody.Replace(
                "\"Outcome\":\"fixture\"",
                "\"HmacTag\":\"nested\",\"Outcome\":\"café😀\"",
                StringComparison.Ordinal),
            _ => CanonicalBody,
        };

        string purpose = scenario switch
        {
            "tenantA" or "tenantB" or "digest" => "ContentDigest",
            "envelope" => "TrustedEnvelope",
            "observation" => "SecurityObservation",
            "private" => "PrivateOwnerOperation",
            "export" => "Export",
            _ => "ReleaseManifest",
        };

        string tenant = scenario == "tenantB"
            ? "B"
            : scenario is "tenantA" or "envelope" or "digest"
                ? "A"
                : "system";

        string tag = Convert.ToHexStringLower(
            HMACSHA256.HashData(DeriveSyntheticKey(tenant, purpose, "17"), Encoding.UTF8.GetBytes(text)));

        if (scenario == "first")
        {
            tag = "00" + tag[2..];
        }
        else if (scenario == "last")
        {
            tag = tag[..^2] + "00";
        }
        else if (scenario == "short")
        {
            tag = tag[..62];
        }
        else if (scenario == "malformed")
        {
            tag = new string('x', 64);
        }

        string signed = "{\"HmacTag\":\"" + tag + "\"," + text[1..];
        return scenario switch
        {
            "missing" => string.Empty,
            "invalid" => "{",
            "noTag" => CanonicalBody,
            "duplicate" => signed.Insert(1, "\"HmacTag\":\"\","),
            "reordered" => signed.Replace(
                "\"DecisionId\":\"fixture\",\"DecisionVersion\":\"1\"",
                "\"DecisionVersion\":\"1\", \"DecisionId\":\"fixture\"",
                StringComparison.Ordinal),
            "outcome" => signed.Replace("\"Outcome\":\"fixture\"", "\"Outcome\":\"other\"", StringComparison.Ordinal),
            "order" => signed.Replace("A\",\"B", "B\",\"A", StringComparison.Ordinal),
            "extra" => signed.Insert(1, "\"extra\":1,"),
            _ => signed,
        };
    }
}
