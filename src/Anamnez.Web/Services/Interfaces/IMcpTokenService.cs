using Anamnez.Web.Domain.Entities;

namespace Anamnez.Web.Services.Interfaces;

public interface IMcpTokenService
{
    Task<string> IssueNewTokenAsync(string userId, CancellationToken cancellationToken = default);

    Task RevokeTokenAsync(string userId, CancellationToken cancellationToken = default);

    Task<ApplicationUser?> ValidateTokenAsync(string rawToken, CancellationToken cancellationToken = default);

    string ComputeHash(string rawToken);
}
