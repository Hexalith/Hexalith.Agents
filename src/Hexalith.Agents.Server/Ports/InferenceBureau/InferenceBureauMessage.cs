namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>A transient text-only request message. Do not retain or log it.</summary>
/// <param name="Role">The source role.</param>
/// <param name="Content">The confidential message text.</param>
internal sealed class InferenceBureauMessage(InferenceBureauRole role, string content)
{
    /// <summary>Gets the authorized message role.</summary>
    internal InferenceBureauRole Role { get; } = role;

    /// <summary>Gets the confidential message text.</summary>
    internal string Content { get; } = content;
}
