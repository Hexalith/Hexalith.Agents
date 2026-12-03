using System.Security.Cryptography;

namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Transient transport credential and independently established scope and policy. Do not retain or log it.</summary>
/// <param name="scope">The independently verified original submission scope.</param>
/// <param name="policy">The allowed vendor policy and historical receipt pin.</param>
/// <param name="bearer">The transport-only credential.</param>
/// <param name="digestKeyVersion">The trusted tenant digest-key version for first dispatch.</param>
/// <param name="digestKey">The exclusively owned ephemeral copy of the tenant digest key, or null for lookup.</param>
internal sealed class InferenceBureauCredential(
    InferenceBureauTenantScope scope,
    InferenceBureauPolicyPin policy,
    string bearer,
    ulong? digestKeyVersion = null,
    byte[]? digestKey = null) : IDisposable
{
    /// <summary>Gets the independently verified scope.</summary>
    internal InferenceBureauTenantScope Scope { get; } = scope;

    /// <summary>Gets the recognized receipt policy.</summary>
    internal InferenceBureauPolicyPin Policy { get; } = policy;

    /// <summary>Gets the transport-only bearer credential.</summary>
    internal string Bearer { get; } = bearer;

    /// <summary>Gets the authorized version of the tenant key for the wire binding.</summary>
    internal ulong? DigestKeyVersion { get; } = digestKeyVersion;

    /// <summary>Gets the ephemeral tenant key for first dispatch.</summary>
    internal ReadOnlySpan<byte> DigestKey => digestKey;

    /// <inheritdoc />
    public void Dispose()
    {
        if (digestKey is not null)
        {
            CryptographicOperations.ZeroMemory(digestKey);
        }
    }
}
