using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;

namespace Anamnez.Web.Services.Interfaces;

public interface IAppointmentService
{
    Task<(bool ServiceFound, IReadOnlyList<AvailableVetSlotsDto> Slots, string? ErrorMessage)> GetAvailableSlotsAsync(
        int serviceItemId,
        DateOnly date,
        int? veterinarianId = null,
        CancellationToken cancellationToken = default);

    Task<AppointmentOperationResult> CreateAppointmentAsync(
        CreateAppointmentCommand command,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<AppointmentOperationResult> RescheduleAppointmentAsync(
        int appointmentId,
        int serviceItemId,
        int veterinarianId,
        DateTime newStartAt,
        string? ownerNote,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForMemberAsync(
        string ownerId,
        int? take = null,
        CancellationToken cancellationToken = default);

    Task<(ResourceAccessStatus Status, AppointmentSummaryDto? Appointment)> GetAppointmentDetailAsync(
        int appointmentId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        CancellationToken cancellationToken = default);

    Task<AppointmentOperationResult> CancelAppointmentAsync(
        int appointmentId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForVeterinarianUserAsync(
        string vetUserId,
        AppointmentStatus? statusFilter = null,
        CancellationToken cancellationToken = default);

    Task<AppointmentOperationResult> DecideAppointmentAsync(
        int appointmentId,
        bool approve,
        string? decisionReason,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<AppointmentOperationResult> CompleteAppointmentWithNoteAsync(
        int appointmentId,
        string examinationNote,
        string? vaccineName,
        DateOnly? nextVaccineDueDate,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VeterinarianDirectoryDto>> QueryVeterinariansAsync(
        int? clinicId,
        int? serviceId,
        string? specialty,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ServiceRevenueReportItemDto>> GetServiceRevenueReportAsync(
        int? clinicId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default);
}
