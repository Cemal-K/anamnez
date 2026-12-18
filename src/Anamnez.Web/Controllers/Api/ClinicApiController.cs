using System.Globalization;
using System.Security.Claims;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.DTOs;
using Anamnez.Web.DTOs.Common;
using Anamnez.Web.Mcp.Auth;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Anamnez.Web.Controllers.Api;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class ClinicApiController(IAppointmentService appointmentService, IPetService petService) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("veterinarians"), AllowAnonymous]
    public async Task<IActionResult> GetVeterinarians([FromQuery] int? clinicId, [FromQuery] int? serviceId, [FromQuery] string? specialty, CancellationToken ct) =>
        Ok(ApiEnvelope<IReadOnlyList<VeterinarianDirectoryDto>>.Ok(
            await appointmentService.QueryVeterinariansAsync(clinicId, serviceId, specialty, ct)));

    [HttpGet("appointments/available-slots"), AllowAnonymous]
    public async Task<IActionResult> GetAvailableSlots([FromQuery] int serviceId, [FromQuery] string date, [FromQuery] int? veterinarianId, CancellationToken ct)
    {
        if (serviceId <= 0)
            return Problem(title: "Geçersiz hizmet", detail: "serviceId pozitif tam sayı olmalıdır.", statusCode: 400);
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return Problem(title: "Geçersiz tarih", detail: "date parametresi YYYY-MM-DD biçiminde olmalıdır.", statusCode: 400);

        var (found, slots, error) = await appointmentService.GetAvailableSlotsAsync(serviceId, parsedDate, veterinarianId, ct);
        if (!found) return Problem(title: "Hizmet bulunamadı", detail: error, statusCode: 404);
        if (!string.IsNullOrEmpty(error)) return Problem(title: "Tarih uygun değil", detail: error, statusCode: 400);
        return Ok(ApiEnvelope<IReadOnlyList<AvailableVetSlotsDto>>.Ok(slots));
    }

    [HttpGet("pets/{petId:int}/vaccinations")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    public async Task<IActionResult> GetPetVaccinations(int petId, [FromQuery] bool upcomingOnly = false, CancellationToken ct = default)
    {
        var (status, schedule) = await petService.GetVaccinationScheduleByIdAsync(petId, UserId,
            User.IsInRole(RoleNames.Admin), User.IsInRole(RoleNames.Veterinarian), upcomingOnly, ct);

        return status switch
        {
            ResourceAccessStatus.NotFound => Problem(title: "Hayvan bulunamadı", detail: $"ID={petId} kaydı mevcut değil.", statusCode: 404),
            ResourceAccessStatus.Forbidden => Problem(title: "Erişim engellendi", detail: "Başka bir üyenin aşı kayıtlarını görüntüleyemezsiniz.", statusCode: 403),
            _ => Ok(ApiEnvelope<PetVaccinationScheduleDto>.Ok(schedule!))
        };
    }

    [HttpGet("reports/service-revenue")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes, Roles = RoleNames.Admin)]
    public async Task<IActionResult> GetServiceRevenueReport([FromQuery] int? clinicId, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken ct) =>
        Ok(ApiEnvelope<IReadOnlyList<ServiceRevenueReportItemDto>>.Ok(
            await appointmentService.GetServiceRevenueReportAsync(clinicId, fromDate, toDate, ct)));

    [HttpGet("appointments")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    public async Task<IActionResult> GetAppointments(CancellationToken ct)
    {
        var items = User.IsInRole(RoleNames.Veterinarian)
            ? await appointmentService.GetAppointmentsForVeterinarianUserAsync(UserId, cancellationToken: ct)
            : await appointmentService.GetAppointmentsForMemberAsync(UserId, cancellationToken: ct);
        return Ok(ApiEnvelope<IReadOnlyList<AppointmentSummaryDto>>.Ok(items));
    }

    [HttpGet("appointments/{id:int}")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    public async Task<IActionResult> GetAppointmentById(int id, CancellationToken ct)
    {
        var (status, item) = await appointmentService.GetAppointmentDetailAsync(id, UserId,
            User.IsInRole(RoleNames.Admin), User.IsInRole(RoleNames.Veterinarian), ct);

        return status switch
        {
            ResourceAccessStatus.NotFound => Problem(title: "Randevu bulunamadı", detail: $"ID={id} kaydı mevcut değil.", statusCode: 404),
            ResourceAccessStatus.Forbidden => Problem(title: "Erişim engellendi", detail: "Bu randevuyu görüntüleme yetkiniz yok.", statusCode: 403),
            _ => Ok(ApiEnvelope<AppointmentSummaryDto>.Ok(item!))
        };
    }

    [HttpPost("appointments")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    public async Task<IActionResult> CreateAppointment([FromBody] CreateAppointmentApiRequest request, CancellationToken ct)
    {
        var result = await appointmentService.CreateAppointmentAsync(
            new CreateAppointmentCommand(request.PetId, request.ServiceItemId, request.VeterinarianId, request.StartAt, request.OwnerNote),
            UserId, User.IsInRole(RoleNames.Admin), ct);

        if (result.Succeeded && result.Appointment is not null)
            return CreatedAtAction(nameof(GetAppointmentById), new { id = result.Appointment.Id },
                ApiEnvelope<AppointmentSummaryDto>.Ok(result.Appointment, result.Message));

        var code = result.AccessStatus switch
        {
            ResourceAccessStatus.Forbidden => 403,
            ResourceAccessStatus.NotFound => 404,
            _ => result.IsConflict ? 409 : 400
        };
        return Problem(title: "Randevu oluşturulamadı", detail: result.Message, statusCode: code);
    }
}
