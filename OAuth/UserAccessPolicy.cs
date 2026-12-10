using Microsoft.Extensions.Options;
using Volvo.EX30.MCP.Configuration;

namespace Volvo.EX30.MCP.OAuth;

/// <summary>Decides which Volvo ID users may use the server: those in <c>VOLVO_ALLOWED_USERS</c>, or everyone with <c>VOLVO_ALLOW_ALL_USERS</c>.</summary>
internal sealed class UserAccessPolicy(IOptionsMonitor<VolvoServerOptions> options)
{
    public bool IsAllowed(string userId, string? email)
    {
        var settings = options.CurrentValue;
        if (settings.AllowAllUsers)
            return true;

        return settings.AllowedUsers.Any(allowed =>
            string.Equals(allowed, userId, StringComparison.Ordinal) ||
            (email is not null && string.Equals(allowed, email, StringComparison.OrdinalIgnoreCase)));
    }
}
