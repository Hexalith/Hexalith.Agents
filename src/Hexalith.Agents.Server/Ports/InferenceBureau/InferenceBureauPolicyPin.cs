namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>The tenant account's independently provisioned vendor effective policy and receipt versions.</summary>
/// <param name="OrganizationVersion">The exact organization Directives version.</param>
/// <param name="ProjectVersion">The exact project Directives version.</param>
/// <param name="EnvironmentVersion">The exact environment Directives version, if provisioned.</param>
/// <param name="KeyVersion">The exact submission-key Directives version, if provisioned.</param>
/// <param name="VendorPricePlan">The exact vendor price plan.</param>
/// <param name="VendorCatalogVersion">The exact vendor catalog version.</param>
/// <param name="RequireZeroRetention">The effective requirement for zero retention.</param>
/// <param name="RequireNoTraining">The effective requirement for no training.</param>
internal sealed record InferenceBureauPolicyPin(
    ulong OrganizationVersion,
    ulong ProjectVersion,
    ulong? EnvironmentVersion,
    ulong? KeyVersion,
    string VendorPricePlan,
    ulong VendorCatalogVersion,
    bool RequireZeroRetention,
    bool RequireNoTraining);
