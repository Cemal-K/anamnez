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
public sealed class ClinicApiController : ControllerBase
{
    private readonly IAppointmentService _appointmentService;
    private readonly IPetService _petService;

    public ClinicApiController(IAppointmentService appointmentService, IPetService petService)
    {
        _appointmentService = appointmentService;
        _petService = petService;
    }

    [HttpGet("veterinarians")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiEnvelope<IReadOnlyList<VeterinarianDirectoryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVeterinarians(
        [FromQuery] int? clinicId,
        [FromQuery] int? serviceId,
        [FromQuery] string? specialty,
        CancellationToken cancellationToken)
    {
        var items = await _appointmentService.QueryVeterinariansAsync(clinicId, serviceId, specialty, cancellationToken);
        return Ok(ApiEnvelope<IReadOnlyList<VeterinarianDirectoryDto>>.Ok(items));
    }

    [HttpGet("appointments/available-slots")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiEnvelope<IReadOnlyList<AvailableVetSlotsDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailableSlots(
        [FromQuery] int serviceId,
        [FromQuery] string date,
        [FromQuery] int? veterinarianId,
        CancellationToken cancellationToken)
    {
        if (serviceId <= 0)
        {
            return Problem(
                title: "Geçersiz hizmet parametresi",
                detail: "serviceId pozitif bir tam sayı olmalıdır.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return Problem(
                title: "Geçersiz tarih biçimi",
                detail: "date parametresi YYYY-MM-DD biçiminde olmalıdır.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var (serviceFound, slots, errorMsg) = await _appointmentService.GetAvailableSlotsAsync(
            serviceId,
            parsedDate,
            veterinarianId,
            cancellationToken);

        if (!serviceFound)
        {
            return Problem(
                title: "Hizmet bulunamadı",
                detail: errorMsg,
                statusCode: StatusCodes.Status404NotFound);
        }

        if (!string.IsNullOrEmpty(errorMsg))
        {
            return Problem(
                title: "Tarih uygun değil",
                detail: errorMsg,
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(ApiEnvelope<IReadOnlyList<AvailableVetSlotsDto>>.Ok(slots));
    }

    [HttpGet("pets/{petId:int}/vaccinations")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    [ProducesResponseType(typeof(ApiEnvelope<PetVaccinationScheduleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPetVaccinations(
        int petId,
        [FromQuery] bool upcomingOnly = false,
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var isPrivileged = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Veterinarian);

        var (status, schedule) = await _petService.GetVaccinationScheduleByIdAsync(
            petId,
            userId,
            isPrivileged,
            upcomingOnly,
            cancellationToken);

        return status switch
        {
            ResourceAccessStatus.NotFound => Problem(
                title: "Evcil hayvan bulunamadı",
                detail: $"ID={petId} olan evcil hayvan kaydı mevcut değil.",
                statusCode: StatusCodes.Status404NotFound),
            ResourceAccessStatus.Forbidden => Problem(
                title: "Erişim engellendi",
                detail: "Başka bir üyeye ait evcil hayvanın aşı kayıtlarını görüntüleyemezsiniz.",
                statusCode: StatusCodes.Status403Forbidden),
            _ => Ok(ApiEnvelope<PetVaccinationScheduleDto>.Ok(schedule!))
        };
    }

    [HttpGet("reports/service-revenue")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes, Roles = RoleNames.Admin)]
    [ProducesResponseType(typeof(ApiEnvelope<IReadOnlyList<ServiceRevenueReportItemDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetServiceRevenueReport(
        [FromQuery] int? clinicId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        var report = await _appointmentService.GetServiceRevenueReportAsync(clinicId, fromDate, toDate, cancellationToken);
        return Ok(ApiEnvelope<IReadOnlyList<ServiceRevenueReportItemDto>>.Ok(report));
    }

    [HttpGet("appointments/{id:int}")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    [ProducesResponseType(typeof(ApiEnvelope<AppointmentSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAppointmentById(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var (status, item) = await _appointmentService.GetAppointmentDetailAsync(
            id,
            userId,
            User.IsInRole(RoleNames.Admin),
            User.IsInRole(RoleNames.Veterinarian),
            cancellationToken);

        return status switch
        {
            ResourceAccessStatus.NotFound => Problem(
                title: "Randevu bulunamadı",
                detail: $"ID={id} olan randevu mevcut değil.",
                statusCode: StatusCodes.Status404NotFound),
            ResourceAccessStatus.Forbidden => Problem(
                title: "Erişim engellendi",
                detail: "Bu randevu kaydını görüntüleme yetkiniz yok.",
                statusCode: StatusCodes.Status403Forbidden),
            _ => Ok(ApiEnvelope<AppointmentSummaryDto>.Ok(item!))
        };
    }

    [HttpPost("appointments")]
    [Authorize(AuthenticationSchemes = McpPersonalTokenDefaults.CombinedApiSchemes)]
    [ProducesResponseType(typeof(ApiEnvelope<AppointmentSummaryDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAppointment(
        [FromBody] CreateAppointmentApiRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                request.PetId,
                request.ServiceItemId,
                request.VeterinarianId,
                request.StartAt,
                request.OwnerNote),
            userId,
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        if (result.Succeeded && result.Appointment is not null)
        {
            return CreatedAtAction(
                nameof(GetAppointmentById),
                new { id = result.Appointment.Id },
                ApiEnvelope<AppointmentSummaryDto>.Ok(result.Appointment, result.Message));
        }

        if (result.AccessStatus == ResourceAccessStatus.Forbidden)
        {
            return Problem(title: "Erişim engellendi", detail: result.Message, statusCode: StatusCodes.Status403Forbidden);
        }

        if (result.AccessStatus == ResourceAccessStatus.NotFound)
        {
            return Problem(title: "Kaynak bulunamadı", detail: result.Message, statusCode: StatusCodes.Status404NotFound);
        }

        if (result.IsConflict)
        {
            return Problem(title: "Randevu saati çakışması", detail: result.Message, statusCode: StatusCodes.Status409Conflict);
        }

        return Problem(title: "Randevu oluşturulamadı", detail: result.Message, statusCode: StatusCodes.Status400BadRequest);
    }
}
