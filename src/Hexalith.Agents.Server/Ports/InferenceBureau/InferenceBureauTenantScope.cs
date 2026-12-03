namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Identifies the authorized tenant and original submission's vendor account scope.</summary>
/// <param name="TenantId">The Agents tenant.</param>
/// <param name="TeamId">The independently isolated vendor team.</param>
/// <param name="ProjectId">The vendor project.</param>
/// <param name="EnvironmentId">The vendor environment.</param>
/// <param name="SubmissionKeyId">The vendor identifier of the submission key, not the secret.</param>
internal sealed record InferenceBureauTenantScope(
    string TenantId,
    string TeamId,
    string ProjectId,
    string EnvironmentId,
    string SubmissionKeyId);
