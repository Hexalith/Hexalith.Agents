using System.Text;
using System.Text.Json;

using Hexalith.Agents.Contracts.TrustedEnvelopeReplay;
using Hexalith.Agents.TrustedEnvelopeReplay;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;

using Shouldly;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Story 5.28 (R13, R8): deterministic offline wire-vector confirmation of Platform Story 12.5
/// (<c>EXT-SECRETS-BASE-1</c>) <c>TrustedEnvelope</c> framing (<c>D1</c>–<c>D3</c>), delivery HMAC tag,
/// uppercase <c>CanonicalAndTagDigest</c>, and end-to-end replay parity against Agents'
/// <see cref="TrustedEnvelopeReplayAggregate"/>.
/// </summary>
public sealed class PlatformSecretsEnvelopeWireVectorTests
{
    private static readonly DateTimeOffset SyntheticStart = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan ReplayRetention = TimeSpan.FromSeconds(604800);

    private const string ExpectedStartTag = "311f4d38d448f25ed4a096c710160fd754cc0c8fd522a9ad07a85eedfef73e42";
    private const string ExpectedStartDigest = "4406E607900E2D301B8733C0C2C65BD72EE9D6F19CC6C81615364CDD4D08E1E6";
    private const string ExpectedSwappedTag = "64850f9968782a7a6bdbb96b606fd3b7d1b4e58ed47217bd623e5ef81c1a820c";
    private const string ExpectedSwappedDigest = "0C6AC92434CB28E3691881092A662FC8625D6F6158B981C1047269A26DE2C348";
    private const string ExpectedReplayStreamId = "e379e2869b3ce2619aa50a66cf812c3acb4082af95baeb3f98389a3f6d294fcc";

    /// <summary>
    /// Platform Story 12.5 <c>D1</c>–<c>D3</c> delivery timing and rotation wire vectors with independently
    /// verified lowercase HMAC-SHA-256 tags and uppercase <c>CanonicalAndTagDigest</c> values.
    /// </summary>
    public static TheoryData<string, int, int, string, string, string, string, string> DeliveryVectors => new()
    {
        {
            "D1.current/D2.lifetime300",
            0,
            300,
            "independent",
            "fixture-1",
            "17",
            ExpectedStartTag,
            ExpectedStartDigest
        },
        {
            "D2.future30",
            30,
            300,
            "independent",
            "fixture-1",
            "17",
            "3b6e63fb091956bbd4d3ebb35c3649bfe897a88ea097657cf7f44c17b7a4d831",
            "9886987B39C4FF073E1888DAC049B7D04609DEBAA73F73F2AF05923C65337EE7"
        },
        {
            "D2.future31",
            31,
            300,
            "independent",
            "fixture-1",
            "17",
            "64beb8e87f308528e7c24520095b1591c766aabd3eb054d61efd0cdd780f994c",
            "5FE4C0925933083510BC72E5D2A38B87B220F74BBF7B8C84DAF6F835BF971D2D"
        },
        {
            "D2.expiry",
            -300,
            300,
            "independent",
            "fixture-1",
            "17",
            "f1d53c2486810c3d2cdded7fc64fc2d5afb0860346ca4325c636f09835146102",
            "ECB2D3D38F98589AE4D759EF49B59ACCEAC5B0976887FC98B6EF3FD67845225D"
        },
        {
            "D2.lifetime301",
            0,
            301,
            "independent",
            "fixture-1",
            "17",
            "4dd091aa6a30df5c4ae847e4813ff1bea700a77888c0699fde052b43f268cff4",
            "1DE138B2B5675BC30289988D0C36AB896E91C555DE30A1956B24013FE0B3D300"
        },
        {
            "D2.lifetime0",
            0,
            0,
            "independent",
            "fixture-1",
            "17",
            "df4a23785b6e3c5db585b9174a23c14fcc6ce3fe3bd87d801a3cb03521da6dd5",
            "C3A8CEE44640EEF596432B94931D73BC5B414144B6650C683BA135DDC8B6EDB4"
        },
        {
            "D3.redispatch.rotated",
            10,
            300,
            "redispatch-nonce",
            "fixture-2",
            "24",
            "fbe76ea177d459913432032f7d7c3db74b3ed2dce2d3122d2156fe92fda56f57",
            "EEBACD6B666BCFED07545928CB43A198D6D0834EFA5EBE659E0DCF028471A12A"
        },
    };

    /// <summary>
    /// Confirms <c>D1</c>–<c>D3</c> delivery framing produces the exact lowercase 64-hex HMAC-SHA-256 tag
    /// and uppercase 64-hex <c>CanonicalAndTagDigest</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(DeliveryVectors))]
    public void DeliveryFramingMatchesPlatformTagAndUppercaseReplayDigest(
        string caseName,
        int issuedOffsetSeconds,
        int lifetimeSeconds,
        string nonce,
        string signingKeyVersion,
        string nativeKeyVersion,
        string expectedLowercaseTag,
        string expectedUppercaseDigest)
    {
        DateTimeOffset issuedAt = SyntheticStart.AddSeconds(issuedOffsetSeconds);
        TrustedEnvelopeVectorInput input = CreatePlatformBaselineInput(
            issuedAt: issuedAt,
            expiresAt: issuedAt.AddSeconds(lifetimeSeconds),
            deliveryNonce: nonce,
            signingKeyVersion: signingKeyVersion);

        byte[] deliveryBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(input);
        byte[] key = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", nativeKeyVersion);

        string tag = TrustedEnvelopeVectorCodec.ComputeDeliveryTag(deliveryBytes, key);
        string digest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(deliveryBytes, tag);

        tag.ShouldBe(expectedLowercaseTag, caseName);
        tag.ShouldAllBe(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
        digest.ShouldBe(expectedUppercaseDigest, caseName);
        digest.ShouldAllBe(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'));
    }

    /// <summary>
    /// Confirms presence-marked null fields differ from empty strings, UTF-16 code-unit length frames
    /// surrogate pairs (<c>"é😀"</c> length <c>3</c>), and swapping <c>IdempotencyTuple</c> changes both tag and digest.
    /// </summary>
    [Fact]
    public void PresenceMarkersUtf16LengthsAndSwappedIdempotencyTupleProduceDistinctWireBytesAndDigests()
    {
        TrustedEnvelopeVectorInput baseline = CreatePlatformBaselineInput();
        TrustedEnvelopeVectorInput emptyParty = baseline with { PartyId = string.Empty };
        TrustedEnvelopeVectorInput swapped = baseline with { IdempotencyTuple = ["é😀", "first"] };

        byte[] baselineBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(baseline);
        byte[] emptyPartyBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(emptyParty);
        byte[] swappedBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(swapped);

        // Null uses 0x00 + "0:\u001F"; empty string uses 0x01 + "0:\u001F".
        baselineBytes.ShouldNotBe(emptyPartyBytes);

        // "é😀" has 3 UTF-16 code units ('é' + surrogate pair), not 2 runes or 6 UTF-8 bytes.
        string decoded = Encoding.UTF8.GetString(baselineBytes);
        decoded.ShouldContain("\u00013:é😀\u001F");
        decoded.ShouldContain("\00:\u001F");

        byte[] key = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", "17");
        string baselineTag = TrustedEnvelopeVectorCodec.ComputeDeliveryTag(baselineBytes, key);
        string baselineDigest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(baselineBytes, baselineTag);
        string swappedTag = TrustedEnvelopeVectorCodec.ComputeDeliveryTag(swappedBytes, key);
        string swappedDigest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(swappedBytes, swappedTag);

        baselineTag.ShouldBe(ExpectedStartTag);
        baselineDigest.ShouldBe(ExpectedStartDigest);
        swappedTag.ShouldBe(ExpectedSwappedTag);
        swappedDigest.ShouldBe(ExpectedSwappedDigest);
        swappedDigest.ShouldNotBe(baselineDigest);

        // Replay stream identity uses the same UTF-16 AD-29 framing and excludes TargetTenantId.
        TrustedEnvelopeReplayIdentity.Create(baseline.Issuer, baseline.DeliveryNonce)
            .ShouldBe(ExpectedReplayStreamId);
    }

    /// <summary>
    /// Confirms altering any authenticated delivery field or flipping either end of the tag alters the
    /// delivery tag and/or <c>CanonicalAndTagDigest</c>.
    /// </summary>
    [Theory]
    [InlineData("wrong-audience")]
    [InlineData("changed-fingerprint")]
    [InlineData("issued-plus-one-tick")]
    [InlineData("expires-minus-one-tick")]
    [InlineData("changed-nonce")]
    [InlineData("flipped-first-tag-char")]
    [InlineData("flipped-last-tag-char")]
    public void AnyTamperedDeliveryFieldOrTagChangesReplayDigest(string mutation)
    {
        TrustedEnvelopeVectorInput baseline = CreatePlatformBaselineInput();
        byte[] key = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", "17");

        TrustedEnvelopeVectorInput altered = mutation switch
        {
            "wrong-audience" => baseline with { Audience = "other" },
            "changed-fingerprint" => baseline with { PayloadFingerprint = "changed" },
            "issued-plus-one-tick" => baseline with { IssuedAt = baseline.IssuedAt.AddTicks(1) },
            "expires-minus-one-tick" => baseline with { ExpiresAt = baseline.ExpiresAt.AddTicks(-1) },
            "changed-nonce" => baseline with { DeliveryNonce = "another" },
            _ => baseline,
        };

        byte[] alteredBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(altered);
        string alteredTag = mutation switch
        {
            "flipped-first-tag-char" => FlipHexChar(ExpectedStartTag, 0),
            "flipped-last-tag-char" => FlipHexChar(ExpectedStartTag, 63),
            _ => TrustedEnvelopeVectorCodec.ComputeDeliveryTag(alteredBytes, key),
        };

        alteredTag.ShouldNotBe(ExpectedStartTag, mutation);
        string alteredDigest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(alteredBytes, alteredTag);
        alteredDigest.ShouldNotBe(ExpectedStartDigest, mutation);
    }

    /// <summary>
    /// Confirms all 21 fixed AD-30 identity slots populate in exact Platform <c>TrustedEnvelopeCodec</c> order
    /// when every optional principal field is non-null.
    /// </summary>
    [Fact]
    public void AllTwentyOneFixedFieldsPopulatedMatchIndependentPlatformTagAndDigest()
    {
        TrustedEnvelopeVectorInput full = CreatePlatformBaselineInput() with
        {
            PrincipalKind = "Workflow",
            HumanActorId = "actor-1",
            PartyId = "party-1",
            BindingVersion = 2,
            RoleBasis = "role-1",
            WorkflowKind = "Interaction",
            WorkflowInstanceId = "wf-1",
            Activity = "act-1",
            OnBehalfOfPartyId = "on-behalf-1",
        };

        byte[] deliveryBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(full);
        byte[] key = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", "17");
        string tag = TrustedEnvelopeVectorCodec.ComputeDeliveryTag(deliveryBytes, key);
        string digest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(deliveryBytes, tag);

        tag.ShouldBe("bed757cf6b5ea183e9ace34d903498065e5ad945cc29d2c946f494825ac6484e");
        digest.ShouldBe("C7C1EFB809ED9B74E3BC044D44867FC7C21240D67349AF89FB6310BAF87BF930");
    }

    /// <summary>
    /// Confirms truncated (<c>D2.truncated.A</c>), uppercase, or non-hexadecimal delivery tags fail closed
    /// when computing <c>CanonicalAndTagDigest</c>.
    /// </summary>
    [Theory]
    [InlineData("truncated-62-chars")]
    [InlineData("uppercase-hex")]
    [InlineData("non-hex")]
    public void InvalidDeliveryTagFormatIsRejectedBeforeDigestComputation(string defect)
    {
        byte[] deliveryBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(CreatePlatformBaselineInput());
        string invalidTag = defect switch
        {
            "truncated-62-chars" => ExpectedStartTag[..^2],
            "uppercase-hex" => ExpectedStartTag.ToUpperInvariant(),
            "non-hex" => new string('g', 64),
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

        Should.Throw<FormatException>(() => TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(deliveryBytes, invalidTag));
    }

    /// <summary>
    /// Confirms submitting the derived uppercase <c>CanonicalAndTagDigest</c> to
    /// <see cref="TrustedEnvelopeReplayAggregate.ProcessAsync"/> emits one <see cref="TrustedEnvelopeFirstSeen"/>
    /// event on an empty stream, preserving the exact digest and 604800-second UTC retention.
    /// </summary>
    [Fact]
    public async Task ReplayAggregateFirstDeliveryEmitsSingleFirstSeenEventPreservingUppercaseDigestAsync()
    {
        TrustedEnvelopeVectorInput baseline = CreatePlatformBaselineInput();
        RegisterTrustedEnvelopeFirstSeen command = CreateReplayCommand(baseline, ExpectedStartDigest, SyntheticStart);
        DomainServiceCurrentState emptyHistory = new(null, [], 0, 0);

        DomainResult result = await ProcessAsync(command, command, emptyHistory);

        result.IsSuccess.ShouldBeTrue();
        TrustedEnvelopeFirstSeen firstSeen = result.Events.ShouldHaveSingleItem().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        firstSeen.Registration.ShouldBe(command);
        firstSeen.Registration.CanonicalAndTagDigest.ShouldBe(ExpectedStartDigest);
        firstSeen.Registration.FirstSeenAt.Offset.ShouldBe(TimeSpan.Zero);
        firstSeen.Registration.RetainUntil.ShouldBe(SyntheticStart.Add(ReplayRetention));
    }

    /// <summary>
    /// Confirms retrying the exact same issuer, delivery nonce, target tenant, logical command ID,
    /// signing-key version, and uppercase <c>CanonicalAndTagDigest</c> against both event-replayed and
    /// snapshot-recovered streams returns a zero-event no-op.
    /// </summary>
    [Theory]
    [InlineData("events-only", false)]
    [InlineData("events-only", true)]
    [InlineData("snapshot-only", false)]
    [InlineData("snapshot-only", true)]
    public async Task ReplayAggregateExactRetryReturnsZeroEventNoOpAsync(string historyKind, bool shiftedVerifierClock)
    {
        TrustedEnvelopeVectorInput baseline = CreatePlatformBaselineInput();
        RegisterTrustedEnvelopeFirstSeen original = CreateReplayCommand(baseline, ExpectedStartDigest, SyntheticStart);
        DomainServiceCurrentState history = await RecordAndBuildHistoryAsync(original, historyKind);

        RegisterTrustedEnvelopeFirstSeen retry = shiftedVerifierClock
            ? original with
            {
                FirstSeenAt = SyntheticStart.AddMinutes(5),
                RetainUntil = SyntheticStart.AddMinutes(5).Add(ReplayRetention),
            }
            : original;

        DomainResult result = await ProcessAsync(original, retry, history);

        result.IsNoOp.ShouldBeTrue();
        result.Events.ShouldBeEmpty();
    }

    /// <summary>
    /// Confirms nonce reuse with a different <c>TargetTenantId</c>, <c>LogicalCommandId</c>,
    /// <c>SigningKeyVersion</c>, or <c>CanonicalAndTagDigest</c> (including a swapped <c>IdempotencyTuple</c>
    /// digest or lowercase-cased digest) returns <c>TrustedEnvelopeReplayRejected("ReplayConflict")</c>.
    /// </summary>
    [Theory]
    [InlineData("events-only", "target-tenant")]
    [InlineData("events-only", "logical-command-id")]
    [InlineData("events-only", "signing-key-version")]
    [InlineData("events-only", "swapped-idempotency-tuple-digest")]
    [InlineData("events-only", "expires-minus-one-tick-digest")]
    [InlineData("events-only", "flipped-tag-digest")]
    [InlineData("events-only", "lowercase-digest-casing")]
    [InlineData("snapshot-only", "target-tenant")]
    [InlineData("snapshot-only", "swapped-idempotency-tuple-digest")]
    public async Task ReplayAggregateRejectsNonceReuseConflictAsync(string historyKind, string conflictKind)
    {
        TrustedEnvelopeVectorInput baseline = CreatePlatformBaselineInput();
        RegisterTrustedEnvelopeFirstSeen original = CreateReplayCommand(baseline, ExpectedStartDigest, SyntheticStart);
        DomainServiceCurrentState history = await RecordAndBuildHistoryAsync(original, historyKind);

        byte[] key = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", "17");
        TrustedEnvelopeVectorInput shiftedExpiry = baseline with { ExpiresAt = baseline.ExpiresAt.AddTicks(-1) };
        byte[] shiftedExpiryBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(shiftedExpiry);
        string shiftedExpiryDigest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(
            shiftedExpiryBytes,
            TrustedEnvelopeVectorCodec.ComputeDeliveryTag(shiftedExpiryBytes, key));
        string flippedTagDigest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(
            TrustedEnvelopeVectorCodec.EncodeDelivery(baseline),
            FlipHexChar(ExpectedStartTag, 0));

        RegisterTrustedEnvelopeFirstSeen conflicting = conflictKind switch
        {
            "target-tenant" => original with { TargetTenantId = "B" },
            "logical-command-id" => original with { LogicalCommandId = "logical-other" },
            "signing-key-version" => original with { SigningKeyVersion = "fixture-2" },
            "swapped-idempotency-tuple-digest" => original with { CanonicalAndTagDigest = ExpectedSwappedDigest },
            "expires-minus-one-tick-digest" => original with { CanonicalAndTagDigest = shiftedExpiryDigest },
            "flipped-tag-digest" => original with { CanonicalAndTagDigest = flippedTagDigest },
            "lowercase-digest-casing" => original with { CanonicalAndTagDigest = ExpectedStartDigest.ToLowerInvariant() },
            _ => throw new ArgumentOutOfRangeException(nameof(conflictKind)),
        };

        DomainResult result = await ProcessAsync(original, conflicting, history);

        result.IsRejection.ShouldBeTrue($"{historyKind}:{conflictKind}");
        TrustedEnvelopeReplayRejected rejected = result.Events.ShouldHaveSingleItem().ShouldBeOfType<TrustedEnvelopeReplayRejected>();
        rejected.Reason.ShouldBe("ReplayConflict");
    }

    /// <summary>
    /// Confirms a <c>D3</c> redispatch after key rotation (<c>fixture-2</c>) carrying a fresh
    /// <c>DeliveryNonce</c> and unchanged <c>LogicalCommandId</c> maps to a distinct replay stream and
    /// registers cleanly with its rotated uppercase <c>CanonicalAndTagDigest</c>.
    /// </summary>
    [Fact]
    public async Task RotatedRedispatchWithFreshNonceRegistersIndependentlyAsync()
    {
        DateTimeOffset redispatchAt = SyntheticStart.AddSeconds(10);
        TrustedEnvelopeVectorInput redispatch = CreatePlatformBaselineInput(
            issuedAt: redispatchAt,
            expiresAt: redispatchAt.AddSeconds(300),
            deliveryNonce: "redispatch-nonce",
            signingKeyVersion: "fixture-2");

        byte[] deliveryBytes = TrustedEnvelopeVectorCodec.EncodeDelivery(redispatch);
        byte[] rotatedKey = TrustedEnvelopeVectorCodec.DerivePlatformSyntheticKey("A", "TrustedEnvelope", "24");
        string tag = TrustedEnvelopeVectorCodec.ComputeDeliveryTag(deliveryBytes, rotatedKey);
        string digest = TrustedEnvelopeVectorCodec.ComputeCanonicalAndTagDigest(deliveryBytes, tag);

        TrustedEnvelopeReplayIdentity.Create(redispatch.Issuer, redispatch.DeliveryNonce)
            .ShouldNotBe(ExpectedReplayStreamId);

        RegisterTrustedEnvelopeFirstSeen command = CreateReplayCommand(redispatch, digest, redispatchAt);
        DomainResult result = await ProcessAsync(command, command, new DomainServiceCurrentState(null, [], 0, 0));

        result.IsSuccess.ShouldBeTrue();
        TrustedEnvelopeFirstSeen firstSeen = result.Events.ShouldHaveSingleItem().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        firstSeen.Registration.SigningKeyVersion.ShouldBe("fixture-2");
        firstSeen.Registration.LogicalCommandId.ShouldBe("logical");
        firstSeen.Registration.CanonicalAndTagDigest.ShouldBe("EEBACD6B666BCFED07545928CB43A198D6D0834EFA5EBE659E0DCF028471A12A");
    }

    private static TrustedEnvelopeVectorInput CreatePlatformBaselineInput(
        DateTimeOffset? issuedAt = null,
        DateTimeOffset? expiresAt = null,
        string deliveryNonce = "independent",
        string signingKeyVersion = "fixture-1")
    {
        DateTimeOffset issued = issuedAt ?? SyntheticStart;
        DateTimeOffset expires = expiresAt ?? issued.AddSeconds(300);
        return new TrustedEnvelopeVectorInput(
            SchemaVersion: 1,
            ProfileVersion: "p1",
            Issuer: "issuer",
            PrincipalKind: "Administrator",
            ActorTenantId: "A",
            HumanActorId: "probe-subject",
            PartyId: null,
            BindingVersion: null,
            RoleBasis: "admin",
            WorkflowKind: null,
            WorkflowInstanceId: null,
            Activity: null,
            OnBehalfOfPartyId: null,
            CommandContract: "command",
            OperationFamily: "family",
            TargetTenantId: "A",
            TargetResource: "resource",
            CorrelationId: "correlation",
            CausationId: "cause",
            IdempotencyTuple: ["first", "é😀"],
            PayloadFingerprint: "fingerprint",
            DigestKeyVersion: "digest-1",
            Audience: "audience",
            LogicalCommandId: "logical",
            IssuedAt: issued,
            ExpiresAt: expires,
            DeliveryNonce: deliveryNonce,
            SigningKeyVersion: signingKeyVersion);
    }

    private static RegisterTrustedEnvelopeFirstSeen CreateReplayCommand(
        TrustedEnvelopeVectorInput input,
        string canonicalAndTagDigest,
        DateTimeOffset firstSeenAt)
        => new(
            input.Issuer,
            input.DeliveryNonce,
            input.TargetTenantId,
            input.LogicalCommandId,
            input.SigningKeyVersion,
            canonicalAndTagDigest,
            firstSeenAt,
            firstSeenAt.Add(ReplayRetention));

    private static CommandEnvelope CreateEnvelope(RegisterTrustedEnvelopeFirstSeen streamKey, RegisterTrustedEnvelopeFirstSeen command)
        => new(
            "receipt-vector",
            TrustedEnvelopeReplayIdentity.Tenant,
            TrustedEnvelopeReplayIdentity.Domain,
            TrustedEnvelopeReplayIdentity.Create(streamKey.Issuer, streamKey.DeliveryNonce),
            nameof(RegisterTrustedEnvelopeFirstSeen),
            JsonSerializer.SerializeToUtf8Bytes(command),
            "correlation-vector",
            null,
            "private-registrar",
            null);

    private static Task<DomainResult> ProcessAsync(
        RegisterTrustedEnvelopeFirstSeen streamKey,
        RegisterTrustedEnvelopeFirstSeen command,
        DomainServiceCurrentState history)
        => new TrustedEnvelopeReplayAggregate().ProcessAsync(CreateEnvelope(streamKey, command), history);

    private static async Task<DomainServiceCurrentState> RecordAndBuildHistoryAsync(
        RegisterTrustedEnvelopeFirstSeen original,
        string historyKind)
    {
        DomainResult first = await ProcessAsync(original, original, new DomainServiceCurrentState(null, [], 0, 0));
        TrustedEnvelopeFirstSeen recorded = first.Events.ShouldHaveSingleItem().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        CommandEnvelope stream = CreateEnvelope(original, original);

        if (historyKind == "snapshot-only")
        {
            var state = new TrustedEnvelopeReplayState();
            state.Apply(recorded);
            return new DomainServiceCurrentState(JsonSerializer.SerializeToElement(state), [], 1, 1);
        }

        var metadata = new EventMetadata(
            "first-seen-1",
            stream.AggregateId,
            nameof(TrustedEnvelopeReplayAggregate),
            stream.TenantId,
            stream.Domain,
            1,
            1,
            original.FirstSeenAt,
            stream.CorrelationId,
            stream.MessageId,
            stream.UserId,
            "1.0",
            typeof(TrustedEnvelopeFirstSeen).FullName!,
            1,
            "json");

        var eventEnvelope = new EventEnvelope(metadata, JsonSerializer.SerializeToUtf8Bytes(recorded), null);
        return new DomainServiceCurrentState(null, [eventEnvelope], 0, 1);
    }

    private static string FlipHexChar(string hex, int index)
        => hex.Remove(index, 1).Insert(index, hex[index] == '0' ? "1" : "0");
}
