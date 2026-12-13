using System.Globalization;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

public sealed class PetService : IPetService
{
    private static readonly CultureInfo TrCulture = new("tr-TR");
    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public PetService(ApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<IReadOnlyList<PetSummaryDto>> GetPetsForOwnerAsync(
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        var pets = await _db.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId)
            .Include(p => p.VaccinationRecords)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return pets.Select(p =>
        {
            var nextVox = p.VaccinationRecords
                .Where(v => v.NextDueDate.HasValue)
                .OrderBy(v => v.NextDueDate)
                .FirstOrDefault();

            return new PetSummaryDto(
                p.Id,
                p.Name,
                p.Species,
                p.Breed,
                p.BirthDate,
                p.WeightKg,
                p.PhotoUrl,
                p.VaccinationRecords.Count,
                nextVox?.NextDueDate,
                nextVox?.VaccineName);
        }).ToList();
    }

    public async Task<(ResourceAccessStatus Status, PetDetailDto? Pet)> GetPetDetailAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        CancellationToken cancellationToken = default)
    {
        var pet = await _db.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords)
                .ThenInclude(vr => vr.Veterinarian)
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Clinic)
            .Include(p => p.Appointments)
                .ThenInclude(a => a.ServiceItem)
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Veterinarian)
            .FirstOrDefaultAsync(p => p.Id == petId, cancellationToken);

        if (pet is null)
        {
            return (ResourceAccessStatus.NotFound, null);
        }

        var isOwner = string.Equals(pet.OwnerId, callerUserId, StringComparison.Ordinal);
        var isTreatingVet = isVeterinarian &&
            pet.Appointments.Any(a => string.Equals(a.Veterinarian?.UserId, callerUserId, StringComparison.Ordinal));

        if (!isAdmin && !isOwner && !isTreatingVet)
        {
            return (ResourceAccessStatus.Forbidden, null);
        }

        var today = _clock.TodayLocal;
        var vaccinations = pet.VaccinationRecords
            .OrderBy(v => v.NextDueDate == null)
            .ThenBy(v => v.NextDueDate)
            .Select(v => MapVaccination(v, today))
            .ToList();

        var exams = pet.Appointments
            .OrderByDescending(a => a.StartAt)
            .Select(a => new PastExamItemDto(
                a.Id,
                a.StartAt,
                a.Clinic?.Name ?? "-",
                a.ServiceItem?.Name ?? "-",
                a.Veterinarian?.FullName ?? "-",
                FormatAppointmentStatus(a.Status),
                a.ExaminationNote))
            .ToList();

        var dto = new PetDetailDto(
            pet.Id,
            pet.OwnerId,
            pet.Owner?.FullName ?? "-",
            pet.Name,
            pet.Species,
            pet.Breed,
            pet.BirthDate,
            pet.WeightKg,
            pet.PhotoUrl,
            pet.Notes,
            vaccinations,
            exams);

        return (ResourceAccessStatus.Ok, dto);
    }

    public async Task<(ResourceAccessStatus Status, PetVaccinationScheduleDto? Schedule)> GetVaccinationScheduleByIdAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        bool upcomingOnly = false,
        CancellationToken cancellationToken = default)
    {
        var (status, detail) = await GetPetDetailAsync(petId, callerUserId, isAdmin, isVeterinarian, cancellationToken);
        if (status != ResourceAccessStatus.Ok || detail is null)
        {
            return (status, null);
        }

        var upcoming = detail.Vaccinations
            .Where(v => v.NextDueDate.HasValue)
            .OrderBy(v => v.NextDueDate)
            .ToList();

        var all = upcomingOnly ? upcoming : detail.Vaccinations;

        return (ResourceAccessStatus.Ok, new PetVaccinationScheduleDto(
            detail.Id,
            detail.Name,
            detail.Species,
            detail.Breed,
            all,
            upcoming));
    }

    public async Task<PetVaccinationScheduleDto?> GetVaccinationScheduleByNameForOwnerAsync(
        string ownerId,
        string petName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(petName))
        {
            return null;
        }

        var normalized = petName.Trim().ToLower(TrCulture);
        var ownerPets = await _db.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId)
            .Include(p => p.VaccinationRecords)
                .ThenInclude(vr => vr.Veterinarian)
            .ToListAsync(cancellationToken);

        var matched = ownerPets.FirstOrDefault(p =>
            string.Equals(p.Name.Trim().ToLower(TrCulture), normalized, StringComparison.Ordinal));

        if (matched is null)
        {
            return null;
        }

        var today = _clock.TodayLocal;
        var all = matched.VaccinationRecords
            .OrderByDescending(v => v.AdministeredDate)
            .Select(v => MapVaccination(v, today))
            .ToList();

        var upcoming = all
            .Where(v => v.NextDueDate.HasValue)
            .OrderBy(v => v.NextDueDate)
            .ToList();

        return new PetVaccinationScheduleDto(
            matched.Id,
            matched.Name,
            matched.Species,
            matched.Breed,
            all,
            upcoming);
    }

    public async Task<(ResourceAccessStatus Status, Pet? Entity)> GetEditablePetAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var pet = await _db.Pets.FindAsync([petId], cancellationToken);
        if (pet is null)
        {
            return (ResourceAccessStatus.NotFound, null);
        }

        if (!isAdmin && !string.Equals(pet.OwnerId, callerUserId, StringComparison.Ordinal))
        {
            return (ResourceAccessStatus.Forbidden, null);
        }

        return (ResourceAccessStatus.Ok, pet);
    }

    public async Task<Pet> CreatePetAsync(Pet model, string ownerId, CancellationToken cancellationToken = default)
    {
        var entity = new Pet
        {
            OwnerId = ownerId,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed.Trim(),
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            PhotoUrl = string.IsNullOrWhiteSpace(model.PhotoUrl) ? null : model.PhotoUrl.Trim(),
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim()
        };

        _db.Pets.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<ResourceAccessStatus> UpdatePetAsync(
        int petId,
        Pet input,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var (status, existing) = await GetEditablePetAsync(petId, callerUserId, isAdmin, cancellationToken);
        if (status != ResourceAccessStatus.Ok || existing is null)
        {
            return status;
        }

        existing.Name = input.Name.Trim();
        existing.Species = input.Species.Trim();
        existing.Breed = input.Breed.Trim();
        existing.BirthDate = input.BirthDate;
        existing.WeightKg = input.WeightKg;
        existing.PhotoUrl = string.IsNullOrWhiteSpace(input.PhotoUrl) ? null : input.PhotoUrl.Trim();
        existing.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        await _db.SaveChangesAsync(cancellationToken);
        return ResourceAccessStatus.Ok;
    }

    public async Task<(ResourceAccessStatus Status, string? ErrorMessage)> DeletePetAsync(
        int petId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var (status, existing) = await GetEditablePetAsync(petId, callerUserId, isAdmin, cancellationToken);
        if (status != ResourceAccessStatus.Ok || existing is null)
        {
            return (status, null);
        }

        try
        {
            _db.Pets.Remove(existing);
            await _db.SaveChangesAsync(cancellationToken);
            return (ResourceAccessStatus.Ok, null);
        }
        catch (DbUpdateException)
        {
            return (ResourceAccessStatus.Ok, "Bu evcil hayvana ait randevu geçmişi bulunduğu için silinemez.");
        }
    }

    private static VaccinationItemDto MapVaccination(VaccinationRecord v, DateOnly today)
    {
        int? daysUntil = v.NextDueDate.HasValue
            ? v.NextDueDate.Value.DayNumber - today.DayNumber
            : null;

        var (label, badge) = daysUntil switch
        {
            null => ("Tek Doz", "text-bg-secondary"),
            < 0 => ($"Gecikmiş ({Math.Abs(daysUntil.Value)} gün)", "text-bg-danger"),
            <= 14 => ($"Yaklaşıyor ({daysUntil.Value} gün kaldı)", "text-bg-warning"),
            _ => ($"Güncel ({daysUntil.Value} gün var)", "text-bg-success")
        };

        return new VaccinationItemDto(
            v.Id,
            v.VaccineName,
            v.AdministeredDate,
            v.NextDueDate,
            daysUntil,
            label,
            badge,
            v.Veterinarian?.FullName,
            v.BatchNumber,
            v.Notes);
    }

    public static string FormatAppointmentStatus(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        _ => "İptal Edildi"
    };
}
