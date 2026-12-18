using System.Security.Claims;
using System.Text.Encodings.Web;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Anamnez.Web.Mcp.Auth;

public static class McpPersonalTokenDefaults
{
    public const string AuthenticationScheme = "McpPersonalToken";
    public const string PolicyName = "McpAuthenticatedUser";
    public const string CombinedApiSchemes = "Identity.Application,McpPersonalToken";
}

// /mcp ve /api isteklerindeki Bearer anahtarını doğrular.
public sealed class McpPersonalTokenAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IMcpTokenService tokenService, UserManager<ApplicationUser> userManager)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var token = header["Bearer ".Length..].Trim();
        var user = string.IsNullOrEmpty(token) ? null : await tokenService.ValidateTokenAsync(token, Context.RequestAborted);
        if (user is null)
            return AuthenticateResult.Fail("Geçersiz veya iptal edilmiş MCP erişim anahtarı.");

        var roles = await userManager.GetRolesAsync(user);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Email ?? user.UserName ?? user.Id),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new("FullName", user.FullName)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.Append(HeaderNames.WWWAuthenticate, "Bearer realm=\"Anamnez MCP\"");
        return Task.CompletedTask;
    }
}
