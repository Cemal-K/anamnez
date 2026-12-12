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

public sealed class McpPersonalTokenAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IMcpTokenService _tokenService;
    private readonly UserManager<ApplicationUser> _userManager;

    public McpPersonalTokenAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IMcpTokenService tokenService,
        UserManager<ApplicationUser> userManager)
        : base(options, logger, encoder)
    {
        _tokenService = tokenService;
        _userManager = userManager;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderNames.Authorization, out var authHeaderValues))
        {
            return AuthenticateResult.NoResult();
        }

        var header = authHeaderValues.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var rawToken = header["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(rawToken))
        {
            return AuthenticateResult.Fail("Bearer anahtarı boş olamaz.");
        }

        var user = await _tokenService.ValidateTokenAsync(rawToken, Context.RequestAborted);
        if (user is null)
        {
            return AuthenticateResult.Fail("Geçersiz veya iptal edilmiş MCP erişim anahtarı.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Email ?? user.UserName ?? user.Id),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new("FullName", user.FullName)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.Append(HeaderNames.WWWAuthenticate, "Bearer realm=\"Anamnez MCP\"");
        return Task.CompletedTask;
    }
}
