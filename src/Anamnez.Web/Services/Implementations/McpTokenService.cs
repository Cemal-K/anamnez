using System.Security.Cryptography;
using System.Text;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

public sealed class McpTokenService : IMcpTokenService
{
    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public McpTokenService(ApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<string> IssueNewTokenAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");

        var randomHex = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        var rawToken = $"anm_{randomHex}";

        user.McpTokenHash = ComputeHash(rawToken);
        user.McpTokenHint = $"anm_...{randomHex[^4..]}";
        user.McpTokenCreatedAtUtc = _clock.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return rawToken;
    }

    public async Task RevokeTokenAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");

        user.McpTokenHash = null;
        user.McpTokenHint = null;
        user.McpTokenCreatedAtUtc = null;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ApplicationUser?> ValidateTokenAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || !rawToken.StartsWith("anm_", StringComparison.Ordinal))
        {
            return null;
        }

        var expectedHash = ComputeHash(rawToken.Trim());
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.McpTokenHash == expectedHash, cancellationToken);

        if (user?.McpTokenHash is null)
        {
            return null;
        }

        var storedBytes = Encoding.ASCII.GetBytes(user.McpTokenHash);
        var providedBytes = Encoding.ASCII.GetBytes(expectedHash);
        return CryptographicOperations.FixedTimeEquals(storedBytes, providedBytes) ? user : null;
    }

    public string ComputeHash(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
