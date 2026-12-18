using Anamnez.Web.Mcp.Auth;
using Anamnez.Web.Mcp.Tools;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.AspNetCore;

namespace Anamnez.Web.Mcp;

public static class McpServiceCollectionExtensions
{
    public const string InspectorCorsPolicy = "McpInspectorCors";

    // MCP kimlik doğrulaması, Inspector CORS izni ve Streamable HTTP sunucusunu ekler.
    public static IServiceCollection AddAnamnezMcpInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Mcp:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:6274", "http://127.0.0.1:6274", "http://localhost:5173"];

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, McpPersonalTokenAuthHandler>(
                McpPersonalTokenDefaults.AuthenticationScheme, _ => { });

        services.AddAuthorizationBuilder()
            .AddPolicy(McpPersonalTokenDefaults.PolicyName, p =>
                p.AddAuthenticationSchemes(McpPersonalTokenDefaults.AuthenticationScheme).RequireAuthenticatedUser());

        services.AddCors(o => o.AddPolicy(InspectorCorsPolicy, p => p
            .WithOrigins(allowedOrigins)
            .WithMethods("GET", "POST", "DELETE", "OPTIONS")
            .WithHeaders(HeaderNames.ContentType, HeaderNames.Authorization, HeaderNames.Accept, "MCP-Protocol-Version", "Mcp-Session-Id")
            .WithExposedHeaders("Mcp-Session-Id", HeaderNames.WWWAuthenticate)));

        services.AddMcpServer()
            .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<VeterinaryMcpTools>();

        return services;
    }
}
