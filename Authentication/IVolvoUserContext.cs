namespace Volvo.EX30.MCP.Authentication;

/// <summary>Identifies the Volvo ID user the current tool call acts for.</summary>
internal interface IVolvoUserContext
{
    /// <summary>A stable identifier of the current user, or <see langword="null"/> when nobody is signed in.</summary>
    string? UserId { get; }
}

/// <summary>The stdio server's only user: the one configured with <c>VOLVO_*</c> settings.</summary>
internal sealed class ConfiguredVolvoUserContext : IVolvoUserContext
{
    public string UserId => "configured";
}
