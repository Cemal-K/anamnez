using Anamnez.Web.Domain.Enums;

namespace Anamnez.Web.DTOs;

public sealed record AvailableVetSlotsDto(
    int VeterinarianId,
    string VeterinarianName,
    string Title,
    string Specialties,
    int ClinicId,
    string ClinicName,
    int ServiceItemId,
    string ServiceName,
    int DurationMinutes,
    decimal Price,
    IReadOnlyList<string> OpenTimes);

public sealed record CreateAppointmentCommand(
    int PetId,
    int ServiceItemId,
    int VeterinarianId,
    DateTime StartAt,
    string? OwnerNote);

public sealed record AppointmentOperationResult(
    bool Succeeded,
    ResourceAccessStatus AccessStatus,
    bool IsConflict,
    string Message,
    AppointmentSummaryDto? Appointment = null);

public sealed record AppointmentSummaryDto(
    int Id,
    int ClinicId,
    string ClinicName,
    int PetId,
    string PetName,
    string PetSpecies,
    string OwnerId,
    string OwnerFullName,
    int VeterinarianId,
    string VeterinarianName,
    int ServiceItemId,
    string ServiceName,
    DateTime StartAt,
    DateTime EndAt,
    int DurationMinutes,
    decimal Price,
    AppointmentStatus Status,
    string StatusLabel,
    string? OwnerNote,
    string? ExaminationNote,
    string? DecisionReason);

public sealed record VeterinarianDirectoryDto(
    int Id,
    string FullName,
    string Title,
    string Specialties,
    int ClinicId,
    string ClinicName,
    IReadOnlyList<string> OfferedServices);

public sealed record ServiceRevenueReportItemDto(
    int ServiceItemId,
    string ServiceName,
    string Category,
    string ClinicName,
    decimal UnitPrice,
    int TotalAppointments,
    int CompletedAppointments,
    int PendingAppointments,
    decimal CompletedRevenue,
    decimal ActivePipelineAmount);
