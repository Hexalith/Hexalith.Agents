namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Supported text-only wire roles.</summary>
internal enum InferenceBureauRole
{
    /// <summary>Agent instructions.</summary>
    System = 1,

    /// <summary>User-authored content.</summary>
    User,

    /// <summary>Prior assistant content.</summary>
    Assistant,
}
