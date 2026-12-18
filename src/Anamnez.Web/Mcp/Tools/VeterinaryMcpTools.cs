using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace Anamnez.Web.Mcp.Tools;

// Yapay zeka istemcilerinin /mcp üzerinden çağırdığı 4 araç.
[McpServerToolType]
public sealed class VeterinaryMcpTools(
    IHttpContextAccessor http,
    IPetService petService,
    IAppointmentService appointmentService,
    ApplicationDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private ClaimsPrincipal CurrentUser()
    {
        var user = http.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(user.FindFirstValue(ClaimTypes.NameIdentifier)))
            throw new UnauthorizedAccessException("Geçerli bir MCP erişim anahtarı gerekir.");
        return user;
    }

    private string UserId => CurrentUser().FindFirstValue(ClaimTypes.NameIdentifier)!;

    [McpServerTool(Name = "hayvanlarim_ve_ozet")]
    [Description("Üyenin hayvanlarını, son 5 randevusunu ve aktif hizmet/hekim listesini döndürür.")]
    public async Task<string> GetMyPetsAndCatalogAsync(CancellationToken ct = default)
    {
        var userId = UserId;
        var services = await db.ServiceItems.AsNoTracking()
            .Where(s => s.IsActive && s.Clinic!.IsActive).OrderBy(s => s.Id)
            .Select(s => new { hizmetId = s.Id, hizmetAdi = s.Name, klinik = s.Clinic!.Name, sureDakika = s.DurationMinutes, ucretTl = s.Price })
            .ToListAsync(ct);

        return JsonSerializer.Serialize(new
        {
            evcilHayvanlarim = await petService.GetPetsForOwnerAsync(userId, ct),
            sonRandevularim = await appointmentService.GetAppointmentsForMemberAsync(userId, 5, ct),
            aktifHizmetler = services,
            aktifVeterinerHekimler = await appointmentService.QueryVeterinariansAsync(null, null, null, ct)
        }, JsonOptions);
    }

    [McpServerTool(Name = "uygun_saatler")]
    [Description("Seçilen hizmet ve tarih (YYYY-MM-DD) için müsait hekimleri ve boş saatleri döndürür.")]
    public async Task<string> GetAvailableHoursAsync(int hizmetId, string tarih, CancellationToken ct = default)
    {
        _ = CurrentUser();
        if (!DateOnly.TryParseExact(tarih?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return "Tarihi YYYY-MM-DD biçiminde yazın (örnek: 2027-04-12).";

        var (found, slots, error) = await appointmentService.GetAvailableSlotsAsync(hizmetId, date, null, ct);
        if (!found || !string.IsNullOrEmpty(error)) return error ?? "Hizmet bulunamadı.";

        return JsonSerializer.Serialize(new { tarih = date.ToString("yyyy-MM-dd"), hizmetId, uygunHekimVeSaatler = slots }, JsonOptions);
    }

    [McpServerTool(Name = "asi_takvimi")]
    [Description("Üyenin belirttiği evcil hayvanın geçmiş ve yaklaşan aşılarını döndürür.")]
    public async Task<string> GetVaccinationScheduleAsync(string hayvanAdi, int? hayvanId = null, CancellationToken ct = default)
    {
        var userId = UserId;
        var (petId, error) = await FindPetAsync(userId, hayvanAdi, hayvanId, ct);
        if (error != null) return error;

        var (_, schedule) = await petService.GetVaccinationScheduleByIdAsync(petId, userId, false, false, false, ct);
        return JsonSerializer.Serialize(schedule, JsonOptions);
    }

    [McpServerTool(Name = "randevu_olustur")]
    [Description("Üyenin hayvanı için 'Bekliyor' durumunda yeni randevu oluşturur (YYYY-MM-DD HH:mm).")]
    public async Task<string> CreateAppointmentAsync(
        string hayvanAdi, int hizmetId, int veterinerId, string tarihSaat,
        string? not = null, int? hayvanId = null, CancellationToken ct = default)
    {
        var user = CurrentUser();
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var (petId, error) = await FindPetAsync(userId, hayvanAdi, hayvanId, ct);
        if (error != null) return error;

        string[] formats = ["yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];
        if (!DateTime.TryParseExact(tarihSaat?.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            return "Tarih/saat biçimi 'YYYY-MM-DD HH:mm' olmalıdır (örnek: 2027-04-12 11:00).";

        var result = await appointmentService.CreateAppointmentAsync(
            new CreateAppointmentCommand(petId, hizmetId, veterinerId, start, not),
            userId, user.IsInRole(RoleNames.Admin), ct);

        return JsonSerializer.Serialize(new
        {
            basarili = result.Succeeded,
            cakismaVarMi = result.IsConflict,
            aciklama = result.Message,
            randevu = result.Appointment
        }, JsonOptions);
    }

    private async Task<(int Id, string? Error)> FindPetAsync(string userId, string name, int? id, CancellationToken ct)
    {
        var (pet, matches) = await petService.ResolveOwnerPetAsync(userId, name, id, ct);
        if (pet != null) return (pet.Id, null);
        if (matches.Count == 0) return (0, "Hesabınızda bu isimde bir hayvan bulunamadı.");
        var list = string.Join(", ", matches.Select(p => $"id={p.Id} ({p.Name} - {p.Species}/{p.Breed})"));
        return (0, $"Bu isimde birden fazla hayvan var: {list}. Lütfen hayvanId belirtin.");
    }
}
