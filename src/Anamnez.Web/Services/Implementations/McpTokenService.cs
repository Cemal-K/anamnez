using System.Security.Cryptography;
using System.Text;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

// Kişisel MCP anahtarını yalnızca SHA-256 özetiyle saklar ve doğrular.
public sealed class McpTokenService(ApplicationDbContext db, IDateTimeProvider clock) : IMcpTokenService
{
    public async Task<string> IssueNewTokenAsync(string userId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");

        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        var raw = $"anm_{hex}";
        user.McpTokenHash = Hash(raw);
        user.McpTokenHint = $"anm_...{hex[^4..]}";
        user.McpTokenCreatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return raw;
    }

    public async Task RevokeTokenAsync(string userId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");
        user.McpTokenHash = user.McpTokenHint = null;
        user.McpTokenCreatedAtUtc = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationUser?> ValidateTokenAsync(string rawToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || !rawToken.StartsWith("anm_", StringComparison.Ordinal))
            return null;
        var hash = Hash(rawToken.Trim());
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.McpTokenHash == hash, ct);
    }

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
