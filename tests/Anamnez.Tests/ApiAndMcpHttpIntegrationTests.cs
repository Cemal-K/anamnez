using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Anamnez.Web.Data;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Anamnez.Tests;

public sealed class ApiAndMcpHttpIntegrationTests : IAsyncLifetime
{
    private SqliteConnection _keepAliveConnection = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private string _memberAhmetToken = string.Empty;
    private int _pamukPetId;
    private int _mavisPetId;
    private int _muayeneServiceId;
    private int _vetElifId;

    public async Task InitializeAsync()
    {
        _keepAliveConnection = new SqliteConnection("Data Source=anamnez_inttest;Mode=Memory;Cache=Shared");
        await _keepAliveConnection.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(opts =>
                    opts.UseSqlite(_keepAliveConnection));
            });
        });

        await DbSeeder.SeedAsync(_factory.Services);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tokenSvc = scope.ServiceProvider.GetRequiredService<IMcpTokenService>();

        var ahmet = await db.Users.SingleAsync(u => u.Email == "ahmet.demir@ornek.com");
        _memberAhmetToken = await tokenSvc.IssueNewTokenAsync(ahmet.Id);

        _pamukPetId = (await db.Pets.SingleAsync(p => p.Name == "Pamuk")).Id;
        _mavisPetId = (await db.Pets.SingleAsync(p => p.Name == "Maviş")).Id;
        _muayeneServiceId = (await db.ServiceItems.FirstAsync(s => s.Name == "Genel Klinik Muayene")).Id;
        _vetElifId = (await db.Veterinarians.SingleAsync(v => v.FullName == "Elif Yılmaz")).Id;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _keepAliveConnection.DisposeAsync();
    }

    [Fact]
    public async Task RestApi_EnforcesDtosStatusCodesAndCrossMemberIdor()
    {
        using var client = _factory.CreateClient();

        // 1. Public LINQ veterinarian filter
        var vetsResp = await client.GetAsync("/api/v1/veterinarians?specialty=Cerrahi");
        Assert.Equal(HttpStatusCode.OK, vetsResp.StatusCode);
        var vetsJson = await vetsResp.Content.ReadAsStringAsync();
        Assert.Contains("Burak Kaya", vetsJson);
        Assert.DoesNotContain("Zeynep Arslan", vetsJson);

        // 2. Unauthenticated pet vaccination endpoint returns 401 (never 302 HTML redirect)
        var unauthResp = await client.GetAsync($"/api/v1/pets/{_pamukPetId}/vaccinations");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // 3. Authenticated Ahmet reads own Pamuk vaccinations -> 200 OK, and Selin's Mavis -> 403 Forbidden
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _memberAhmetToken);

        var ownPetResp = await client.GetAsync($"/api/v1/pets/{_pamukPetId}/vaccinations");
        Assert.Equal(HttpStatusCode.OK, ownPetResp.StatusCode);
        var ownPetJson = await ownPetResp.Content.ReadAsStringAsync();
        Assert.Contains("Kuduz Aşısı", ownPetJson);

        var otherPetResp = await client.GetAsync($"/api/v1/pets/{_mavisPetId}/vaccinations");
        Assert.Equal(HttpStatusCode.Forbidden, otherPetResp.StatusCode);
    }

    [Fact]
    public async Task McpEndpoint_RequiresBearerAuthAndExecutesReadAndWriteToolsForOwnerOnly()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        var initPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new
            {
                protocolVersion = "2025-03-26",
                capabilities = new { },
                clientInfo = new { name = "anamnez-test", version = "0.1.0" }
            }
        });

        // 1. Unauthenticated /mcp call must fail with 401 Unauthorized
        using var unauthContent = new StringContent(initPayload, Encoding.UTF8, "application/json");
        var unauthMcp = await client.PostAsync("/mcp", unauthContent);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMcp.StatusCode);

        // 2. Authenticated /mcp tools/list & tools/call
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _memberAhmetToken);

        var listPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/list",
            @params = new { }
        });
        using var listContent = new StringContent(listPayload, Encoding.UTF8, "application/json");
        var listResp = await client.PostAsync("/mcp", listContent);
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var listBody = await listResp.Content.ReadAsStringAsync();
        Assert.Contains("uygun_saatler", listBody);
        Assert.Contains("asi_takvimi", listBody);
        Assert.Contains("randevu_olustur", listBody);
        Assert.Contains("hayvanlarim_ve_ozet", listBody);

        // 3. Call asi_takvimi for "Pamuk" (owned by Ahmet) -> returns Kuduz Aşısı
        var pamukVoxPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 3,
            method = "tools/call",
            @params = new
            {
                name = "asi_takvimi",
                arguments = new { hayvanAdi = "Pamuk" }
            }
        });
        using var pamukContent = new StringContent(pamukVoxPayload, Encoding.UTF8, "application/json");
        var pamukResp = await client.PostAsync("/mcp", pamukContent);
        Assert.Equal(HttpStatusCode.OK, pamukResp.StatusCode);
        var pamukBody = await pamukResp.Content.ReadAsStringAsync();
        Assert.Contains("Pamuk", pamukBody);
        Assert.Contains("RAB-2026-09", pamukBody);

        // 4. Call asi_takvimi for "Maviş" (owned by Selin) -> must NOT leak Selin's pet
        var mavisVoxPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 4,
            method = "tools/call",
            @params = new
            {
                name = "asi_takvimi",
                arguments = new { hayvanAdi = "Maviş" }
            }
        });
        using var mavisContent = new StringContent(mavisVoxPayload, Encoding.UTF8, "application/json");
        var mavisResp = await client.PostAsync("/mcp", mavisContent);
        var mavisBody = await mavisResp.Content.ReadAsStringAsync();
        Assert.Contains("bulunamad", mavisBody);
        Assert.DoesNotContain("Muhabbet", mavisBody);

        // 5. Call write tool randevu_olustur for a valid future weekday slot
        var targetDate = NextMonday(DateOnly.FromDateTime(DateTime.Now.AddDays(10)));
        var createPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 5,
            method = "tools/call",
            @params = new
            {
                name = "randevu_olustur",
                arguments = new
                {
                    hayvanAdi = "Pamuk",
                    hizmetId = _muayeneServiceId,
                    veterinerId = _vetElifId,
                    tarihSaat = $"{targetDate:yyyy-MM-dd} 15:00",
                    not = "MCP uzerinden olusturulan kontrol randevusu"
                }
            }
        });
        using var createContent = new StringContent(createPayload, Encoding.UTF8, "application/json");
        var createResp = await client.PostAsync("/mcp", createContent);
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var createBody = await createResp.Content.ReadAsStringAsync();
        Assert.Contains("true", createBody);
        Assert.Contains("Bekliyor", createBody);
    }

    private static DateOnly NextMonday(DateOnly start)
    {
        while (start.DayOfWeek != DayOfWeek.Monday)
        {
            start = start.AddDays(1);
        }

        return start;
    }
}
