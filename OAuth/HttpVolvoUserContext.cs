using Microsoft.AspNetCore.Http;
using Volvo.EX30.MCP.Authentication;

namespace Volvo.EX30.MCP.OAuth;

/// <summary>The user who made the current HTTP request, identified by their Volvo ID user id.</summary>
internal sealed class HttpVolvoUserContext(IHttpContextAccessor httpContextAccessor) : IVolvoUserContext
{
    public string? UserId => httpContextAccessor.HttpContext?.User.FindFirst(McpTokenAuthenticationHandler.UserIdClaim)?.Value;
}
