using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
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
        const string testConnStr = "Data Source=anamnez_inttest;Mode=Memory;Cache=Shared";
        _keepAliveConnection = new SqliteConnection(testConnStr);
        await _keepAliveConnection.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(opts =>
                    opts.UseSqlite(testConnStr));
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

    [Fact]
    public async Task PetCreateForm_HandlesTurkishAndDotDecimalsAndRejectsUnsafePhotoUrl()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        // 1. Login as Ahmet via real MVC form with antiforgery token
        var loginPage = await client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, loginPage.StatusCode);
        var loginToken = ExtractAntiforgeryToken(await loginPage.Content.ReadAsStringAsync());

        var loginResp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Email"] = "ahmet.demir@ornek.com",
            ["Password"] = "uye123",
            ["RememberMe"] = "false"
        }));
        Assert.Equal(HttpStatusCode.Redirect, loginResp.StatusCode);

        // 2. GET /Pets/Create must succeed (200 OK, no RangeAttribute tr-TR crash)
        var createGet = await client.GetAsync("/Pets/Create");
        Assert.Equal(HttpStatusCode.OK, createGet.StatusCode);
        var createToken = ExtractAntiforgeryToken(await createGet.Content.ReadAsStringAsync());

        // 3. POST /Pets/Create with Turkish comma decimal "3,5" -> persists exact 3.50m
        var createPost = await client.PostAsync("/Pets/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = createToken,
            ["Name"] = "Duman",
            ["Species"] = "Kedi",
            ["Breed"] = "Tekir",
            ["BirthDate"] = "2024-06-15",
            ["WeightKg"] = "3,5",
            ["PhotoUrl"] = "https://example.com/duman.jpg"
        }));
        Assert.Equal(HttpStatusCode.Redirect, createPost.StatusCode);

        // 4. POST /Pets/Create with dot decimal "4.25" -> persists exact 4.25m (never 425m)
        var createGet2 = await client.GetAsync("/Pets/Create");
        var createToken2 = ExtractAntiforgeryToken(await createGet2.Content.ReadAsStringAsync());
        var createPost2 = await client.PostAsync("/Pets/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = createToken2,
            ["Name"] = "Boncuk",
            ["Species"] = "Kedi",
            ["Breed"] = "British",
            ["BirthDate"] = "2024-03-10",
            ["WeightKg"] = "4.25",
            ["PhotoUrl"] = ""
        }));
        Assert.Equal(HttpStatusCode.Redirect, createPost2.StatusCode);

        // 5. POST /Pets/Create with javascript: PhotoUrl -> rejected (stays 200 with validation error)
        var createGet3 = await client.GetAsync("/Pets/Create");
        var createToken3 = ExtractAntiforgeryToken(await createGet3.Content.ReadAsStringAsync());
        var badPhotoPost = await client.PostAsync("/Pets/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = createToken3,
            ["Name"] = "ZararliTest",
            ["Species"] = "Kedi",
            ["Breed"] = "Tekir",
            ["BirthDate"] = "2024-03-10",
            ["WeightKg"] = "3,2",
            ["PhotoUrl"] = "javascript:alert(1)"
        }));
        Assert.Equal(HttpStatusCode.OK, badPhotoPost.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var duman = await db.Pets.SingleAsync(p => p.Name == "Duman");
        var boncuk = await db.Pets.SingleAsync(p => p.Name == "Boncuk");
        Assert.Equal(3.5m, duman.WeightKg);
        Assert.Equal(4.25m, boncuk.WeightKg);
        Assert.False(await db.Pets.AnyAsync(p => p.Name == "ZararliTest"));
    }

    [Fact]
    public async Task ParallelApiBookings_SerializeCleanlyIntoOneCreatedAndOneConflict()
    {
        var targetDate = NextMonday(DateOnly.FromDateTime(DateTime.Now.AddDays(17)));
        var payloadJson = JsonSerializer.Serialize(new
        {
            petId = _pamukPetId,
            serviceItemId = _muayeneServiceId,
            veterinarianId = _vetElifId,
            startAt = $"{targetDate:yyyy-MM-dd}T11:00:00",
            ownerNote = "Eşzamanlı yarış testi"
        });

        async Task<HttpStatusCode> SendBookingAsync()
        {
            using var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _memberAhmetToken);
            using var content = new StringContent(payloadJson, Encoding.UTF8, "application/json");
            var resp = await client.PostAsync("/api/v1/appointments", content);
            return resp.StatusCode;
        }

        var statuses = await Task.WhenAll(SendBookingAsync(), SendBookingAsync());
        Assert.Contains(HttpStatusCode.Created, statuses);
        Assert.Contains(HttpStatusCode.Conflict, statuses);
    }

    [Fact]
    public async Task McpAsiTakvimi_DisambiguatesDuplicatePetNamesAndSecurityHeadersPresent()
    {
        int secondPamukId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ahmet = await db.Users.SingleAsync(u => u.Email == "ahmet.demir@ornek.com");
            var secondPamuk = new Pet
            {
                OwnerId = ahmet.Id,
                Name = "Pamuk",
                Species = "Tavşan",
                Breed = "Hollanda Lop",
                BirthDate = new DateOnly(2025, 1, 10),
                WeightKg = 1.80m
            };
            db.Pets.Add(secondPamuk);
            await db.SaveChangesAsync();
            secondPamukId = secondPamuk.Id;
        }

        using var client = _factory.CreateClient();

        // Security headers & custom 404 check
        var homeResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResp.StatusCode);
        Assert.Equal("nosniff", homeResp.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", homeResp.Headers.GetValues("X-Frame-Options").Single());
        var csp = homeResp.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", csp);

        var notFoundResp = await client.GetAsync("/bu-sayfa-yok-404-test");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
        var notFoundHtml = await notFoundResp.Content.ReadAsStringAsync();
        Assert.Contains("bulunamad", notFoundHtml);

        // MCP disambiguation check
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _memberAhmetToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        var ambiguousPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 20,
            method = "tools/call",
            @params = new { name = "asi_takvimi", arguments = new { hayvanAdi = "Pamuk" } }
        });
        using var ambContent = new StringContent(ambiguousPayload, Encoding.UTF8, "application/json");
        var ambResp = await client.PostAsync("/mcp", ambContent);
        var ambBody = await ambResp.Content.ReadAsStringAsync();
        Assert.Contains("birden fazla", ambBody);
        Assert.Contains($"id={secondPamukId}", ambBody);

        var resolvedPayload = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 21,
            method = "tools/call",
            @params = new { name = "asi_takvimi", arguments = new { hayvanAdi = "Pamuk", hayvanId = secondPamukId } }
        });
        using var resContent = new StringContent(resolvedPayload, Encoding.UTF8, "application/json");
        var resResp = await client.PostAsync("/mcp", resContent);
        var resBody = await resResp.Content.ReadAsStringAsync();
        Assert.Contains("Hollanda Lop", resBody);
    }

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        Assert.True(match.Success, "Antiforgery token input not found in HTML response.");
        return match.Groups[1].Value;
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
