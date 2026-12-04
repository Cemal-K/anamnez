using ModelContextProtocol.AspNetCore;

namespace Anamnez.Web.Mcp;

public static class McpServiceCollectionExtensions
{
    public static IServiceCollection AddAnamnezMcpInfrastructure(this IServiceCollection services)
    {
        services.AddMcpServer()
            .WithHttpTransport(options =>
            {
                options.SessionMode = HttpServerSessionMode.Stateless;
            });

        return services;
    }
}
