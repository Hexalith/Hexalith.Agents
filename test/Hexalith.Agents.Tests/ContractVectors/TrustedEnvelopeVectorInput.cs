namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Represents the fixed AD-30 <c>TrustedEnvelope</c> identity and delivery tuple framed for Platform Story 12.5
/// (<c>D1</c>–<c>D3</c>) wire-vector parity checks.
/// </summary>
/// <param name="SchemaVersion">The envelope schema version (<c>1</c>).</param>
/// <param name="ProfileVersion">The signing profile version.</param>
/// <param name="Issuer">The trusted issuer identifier.</param>
/// <param name="PrincipalKind">The closed AD-30 principal kind name.</param>
/// <param name="ActorTenantId">The optional actor tenant identifier.</param>
/// <param name="HumanActorId">The optional stable non-PII human actor identifier.</param>
/// <param name="PartyId">The optional Party identifier.</param>
/// <param name="BindingVersion">The optional human-actor binding version.</param>
/// <param name="RoleBasis">The optional authorization role basis.</param>
/// <param name="WorkflowKind">The optional workflow kind.</param>
/// <param name="WorkflowInstanceId">The optional workflow instance identifier.</param>
/// <param name="Activity">The optional workflow activity name.</param>
/// <param name="OnBehalfOfPartyId">The optional on-behalf-of Party identifier.</param>
/// <param name="CommandContract">The concrete command contract name.</param>
/// <param name="OperationFamily">The operation family name.</param>
/// <param name="TargetTenantId">The target tenant identifier.</param>
/// <param name="TargetResource">The target resource identifier.</param>
/// <param name="CorrelationId">The correlation identifier.</param>
/// <param name="CausationId">The causation identifier.</param>
/// <param name="IdempotencyTuple">The ordered non-empty idempotency component tuple.</param>
/// <param name="PayloadFingerprint">The keyed command-payload fingerprint.</param>
/// <param name="DigestKeyVersion">The payload digest key version.</param>
/// <param name="Audience">The intended envelope audience.</param>
/// <param name="LogicalCommandId">The AD-29 logical command identifier.</param>
/// <param name="IssuedAt">The delivery issuance UTC timestamp.</param>
/// <param name="ExpiresAt">The delivery expiry UTC timestamp.</param>
/// <param name="DeliveryNonce">The per-delivery nonce.</param>
/// <param name="SigningKeyVersion">The envelope signing key version.</param>
internal sealed record TrustedEnvelopeVectorInput(
    int SchemaVersion,
    string ProfileVersion,
    string Issuer,
    string PrincipalKind,
    string? ActorTenantId,
    string? HumanActorId,
    string? PartyId,
    long? BindingVersion,
    string? RoleBasis,
    string? WorkflowKind,
    string? WorkflowInstanceId,
    string? Activity,
    string? OnBehalfOfPartyId,
    string CommandContract,
    string OperationFamily,
    string TargetTenantId,
    string TargetResource,
    string CorrelationId,
    string CausationId,
    IReadOnlyList<string> IdempotencyTuple,
    string PayloadFingerprint,
    string DigestKeyVersion,
    string Audience,
    string LogicalCommandId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string DeliveryNonce,
    string SigningKeyVersion);
