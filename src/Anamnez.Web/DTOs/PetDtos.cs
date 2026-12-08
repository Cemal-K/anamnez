namespace Anamnez.Web.DTOs;

public enum ResourceAccessStatus
{
    Ok = 0,
    NotFound = 1,
    Forbidden = 2
}

public sealed record VaccinationItemDto(
    int Id,
    string VaccineName,
    DateOnly AdministeredDate,
    DateOnly? NextDueDate,
    int? DaysUntilDue,
    string StatusLabel,
    string StatusBadge,
    string? VeterinarianName,
    string? BatchNumber,
    string? Notes);

public sealed record PastExamItemDto(
    int AppointmentId,
    DateTime StartAt,
    string ClinicName,
    string ServiceName,
    string VeterinarianName,
    string StatusLabel,
    string? ExaminationNote);

public sealed record PetSummaryDto(
    int Id,
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal WeightKg,
    string? PhotoUrl,
    int VaccinationCount,
    DateOnly? NextNearestVaccineDate,
    string? NextNearestVaccineName);

public sealed record PetDetailDto(
    int Id,
    string OwnerId,
    string OwnerFullName,
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal WeightKg,
    string? PhotoUrl,
    string? Notes,
    IReadOnlyList<VaccinationItemDto> Vaccinations,
    IReadOnlyList<PastExamItemDto> Appointments);

public sealed record PetVaccinationScheduleDto(
    int PetId,
    string PetName,
    string Species,
    string Breed,
    IReadOnlyList<VaccinationItemDto> PastAndCurrentVaccinations,
    IReadOnlyList<VaccinationItemDto> UpcomingVaccinations);
