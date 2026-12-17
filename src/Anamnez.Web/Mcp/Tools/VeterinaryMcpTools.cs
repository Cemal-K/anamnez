using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace Anamnez.Web.Mcp.Tools;

[McpServerToolType]
public sealed class VeterinaryMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPetService _petService;
    private readonly IAppointmentService _appointmentService;
    private readonly ApplicationDbContext _db;

    public VeterinaryMcpTools(
        IHttpContextAccessor httpContextAccessor,
        IPetService petService,
        IAppointmentService appointmentService,
        ApplicationDbContext db)
    {
        _httpContextAccessor = httpContextAccessor;
        _petService = petService;
        _appointmentService = appointmentService;
        _db = db;
    }

    [McpServerTool(Name = "hayvanlarim_ve_ozet")]
    [Description("Oturum sahibi kullanıcının kayıtlı evcil hayvanlarını, son randevularını ve randevu almada kullanılabilecek aktif klinik hizmet/hekim kimlik numaralarını listeler.")]
    public async Task<string> GetMyPetsAndCatalogAsync(CancellationToken cancellationToken = default)
    {
        var user = RequireAuthenticatedPrincipal();
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var pets = await _petService.GetPetsForOwnerAsync(userId, cancellationToken);
        var appointments = await _appointmentService.GetAppointmentsForMemberAsync(userId, take: 5, cancellationToken);
        var services = await _db.ServiceItems
            .AsNoTracking()
            .Where(s => s.IsActive && s.Clinic!.IsActive)
            .Include(s => s.Clinic)
            .OrderBy(s => s.Id)
            .Select(s => new
            {
                hizmetId = s.Id,
                hizmetAdi = s.Name,
                klinik = s.Clinic!.Name,
                sureDakika = s.DurationMinutes,
                ucretTl = s.Price
            })
            .ToListAsync(cancellationToken);

        var vets = await _appointmentService.QueryVeterinariansAsync(null, null, null, cancellationToken);

        var payload = new
        {
            evcilHayvanlarim = pets,
            sonRandevularim = appointments,
            aktifHizmetler = services,
            aktifVeterinerHekimler = vets
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    [McpServerTool(Name = "uygun_saatler")]
    [Description("Seçilen hizmet kimliği (hizmetId) ve tarih (YYYY-MM-DD) için o gün müsait olan veteriner hekimleri ve boş randevu saatlerini listeler.")]
    public async Task<string> GetAvailableHoursAsync(
        [Description("Sorgulanacak hizmetin sayısal kimliği (hizmetId).")] int hizmetId,
        [Description("Sorgulanacak tarih (YYYY-MM-DD biçiminde, örn: 2026-12-15).")] string tarih,
        CancellationToken cancellationToken = default)
    {
        _ = RequireAuthenticatedPrincipal();

        if (!DateOnly.TryParseExact(tarih?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return "Geçersiz tarih biçimi. Lütfen tarihi YYYY-MM-DD biçiminde belirtin (örnek: 2026-12-15).";
        }

        var (found, slots, error) = await _appointmentService.GetAvailableSlotsAsync(hizmetId, parsedDate, null, cancellationToken);
        if (!found || !string.IsNullOrEmpty(error))
        {
            return error ?? "Hizmet bulunamadı.";
        }

        return JsonSerializer.Serialize(new
        {
            tarih = parsedDate.ToString("yyyy-MM-dd"),
            hizmetId,
            uygunHekimVeSaatler = slots
        }, JsonOptions);
    }

    [McpServerTool(Name = "asi_takvimi")]
    [Description("Oturum sahibi üyenin belirtilen isimdeki evcil hayvanının (örn: Pamuk) geçmiş aşılarını ve yaklaşan aşı tarihlerini döndürür.")]
    public async Task<string> GetVaccinationScheduleAsync(
        [Description("Evcil hayvanın adı (örn: Pamuk).")] string hayvanAdi,
        [Description("Aynı isimde birden fazla hayvanınız varsa sayısal hayvan kimliği (isteğe bağlı).")] int? hayvanId = null,
        CancellationToken cancellationToken = default)
    {
        var user = RequireAuthenticatedPrincipal();
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var (matched, ambiguous) = await _petService.ResolveOwnerPetAsync(userId, hayvanAdi, hayvanId, cancellationToken);
        if (ambiguous.Count > 1)
        {
            var options = string.Join(", ", ambiguous.Select(p => $"id={p.Id} ({p.Name} - {p.Species}/{p.Breed})"));
            return $"Hesabınızda '{hayvanAdi}' isimli birden fazla evcil hayvan kayıtlı: {options}. Lütfen 'hayvanId' parametresiyle hangisini sorgulamak istediğinizi belirtin.";
        }

        if (matched is null)
        {
            return $"Hesabınıza kayıtlı '{hayvanAdi}' isimli bir evcil hayvan bulunamadı. Lütfen 'hayvanlarim_ve_ozet' aracıyla kayıtlı hayvanlarınızı kontrol edin.";
        }

        var (_, schedule) = await _petService.GetVaccinationScheduleByIdAsync(
            matched.Id,
            userId,
            isAdmin: false,
            isVeterinarian: false,
            upcomingOnly: false,
            cancellationToken);

        return JsonSerializer.Serialize(schedule, JsonOptions);
    }

    [McpServerTool(Name = "randevu_olustur")]
    [Description("Oturum sahibi üyenin evcil hayvanı için 'Bekliyor' durumunda yeni bir veteriner randevusu oluşturur; saat çakışması veya mesai uyumsuzluğu varsa nedenini açıklar.")]
    public async Task<string> CreateAppointmentAsync(
        [Description("Randevu alınacak evcil hayvanın adı (örn: Pamuk).")] string hayvanAdi,
        [Description("Alınacak hizmetin sayısal kimliği (hizmetId).")] int hizmetId,
        [Description("Seçilen veteriner hekimin sayısal kimliği (veterinerId).")] int veterinerId,
        [Description("Randevu başlangıç tarih ve saati (YYYY-MM-DD HH:mm biçiminde, örn: 2026-12-15 11:00).")] string tarihSaat,
        [Description("İsteğe bağlı hasta sahibi şikayet veya bilgi notu.")] string? not = null,
        [Description("Aynı isimde birden fazla hayvanınız varsa sayısal hayvan kimliği (isteğe bağlı).")] int? hayvanId = null,
        CancellationToken cancellationToken = default)
    {
        var user = RequireAuthenticatedPrincipal();
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isAdmin = user.IsInRole(RoleNames.Admin);

        if (!hayvanId.HasValue && string.IsNullOrWhiteSpace(hayvanAdi))
        {
            return "Evcil hayvan adı boş bırakılamaz.";
        }

        var (pet, ambiguous) = await _petService.ResolveOwnerPetAsync(userId, hayvanAdi, hayvanId, cancellationToken);
        if (ambiguous.Count > 1)
        {
            var options = string.Join(", ", ambiguous.Select(p => $"id={p.Id} ({p.Name} - {p.Species}/{p.Breed})"));
            return $"Hesabınızda '{hayvanAdi}' isimli birden fazla evcil hayvan kayıtlı: {options}. Lütfen 'hayvanId' parametresiyle hangisi için randevu alacağınızı belirtin.";
        }

        if (pet is null)
        {
            return $"Hesabınıza kayıtlı '{hayvanAdi}' isimli bir evcil hayvan bulunamadı.";
        }

        string[] formats = ["yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];
        if (!DateTime.TryParseExact(tarihSaat?.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedStart))
        {
            return "Geçersiz tarih/saat biçimi. Lütfen 'YYYY-MM-DD HH:mm' biçiminde gönderin (örnek: 2026-12-15 11:00).";
        }

        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentCommand(pet.Id, hizmetId, veterinerId, parsedStart, not),
            userId,
            isAdmin,
            cancellationToken);

        return JsonSerializer.Serialize(new
        {
            basarili = result.Succeeded,
            cakismaVarMi = result.IsConflict,
            aciklama = result.Message,
            randevu = result.Appointment
        }, JsonOptions);
    }

    private ClaimsPrincipal RequireAuthenticatedPrincipal()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true ||
            string.IsNullOrEmpty(principal.FindFirstValue(ClaimTypes.NameIdentifier)))
        {
            throw new UnauthorizedAccessException("MCP aracını çağırmak için geçerli bir kişisel erişim anahtarı (Bearer token) gereklidir.");
        }

        return principal;
    }
}
