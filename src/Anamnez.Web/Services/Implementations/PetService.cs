using System.Globalization;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

public sealed class PetService(ApplicationDbContext db, IDateTimeProvider clock) : IPetService
{
    private static readonly CultureInfo TrCulture = new("tr-TR");

    private static PetSummaryDto Summary(Pet pet)
    {
        var next = pet.VaccinationRecords.Where(v => v.NextDueDate != null).MinBy(v => v.NextDueDate);
        return new(pet.Id, pet.Name, pet.Species, pet.Breed, pet.BirthDate, pet.WeightKg, pet.PhotoUrl,
            pet.VaccinationRecords.Count, next?.NextDueDate, next?.VaccineName);
    }

    public async Task<IReadOnlyList<PetSummaryDto>> GetPetsForOwnerAsync(string ownerId, CancellationToken ct = default, bool isAdmin = false) =>
        (await db.Pets.AsNoTracking().Include(p => p.VaccinationRecords)
            .Where(p => isAdmin || p.OwnerId == ownerId).OrderBy(p => p.Name).ToListAsync(ct))
        .Select(Summary).ToList();

    private async Task<(ResourceAccessStatus Status, Pet? Pet)> ReadPetAsync(int id, string userId,
        bool isAdmin, bool isVeterinarian, bool includeExams, CancellationToken ct)
    {
        var query = db.Pets.AsNoTracking().AsSplitQuery()
            .Include(p => p.VaccinationRecords).ThenInclude(v => v.Veterinarian).AsQueryable();
        if (includeExams)
            query = query.Include(p => p.Owner)
                .Include(p => p.Appointments).ThenInclude(a => a.Clinic)
                .Include(p => p.Appointments).ThenInclude(a => a.ServiceItem)
                .Include(p => p.Appointments).ThenInclude(a => a.Veterinarian);

        var pet = await query.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (pet is null) return (ResourceAccessStatus.NotFound, null);
        if (isAdmin || pet.OwnerId == userId) return (ResourceAccessStatus.Ok, pet);

        // İptal edilen, reddedilen randevu veya pasif hekim karneye erişemez.
        var hasActiveAppointment = isVeterinarian && await db.Appointments.AnyAsync(a =>
            a.PetId == id && a.Veterinarian!.IsActive && a.Veterinarian.UserId == userId
            && a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled, ct);
        return hasActiveAppointment ? (ResourceAccessStatus.Ok, pet) : (ResourceAccessStatus.Forbidden, null);
    }

    private List<VaccinationItemDto> MapVaccinations(Pet pet)
    {
        var today = clock.TodayLocal;
        return pet.VaccinationRecords.OrderBy(v => v.NextDueDate == null).ThenBy(v => v.NextDueDate).Select(v =>
        {
            int? days = v.NextDueDate.HasValue ? v.NextDueDate.Value.DayNumber - today.DayNumber : null;
            var (label, badge) = days switch
            {
                null => ("Tek Doz", "text-bg-secondary"),
                < 0 => ($"Gecikmiş ({Math.Abs(days.Value)} gün)", "text-bg-danger"),
                <= 14 => ($"Yaklaşıyor ({days.Value} gün kaldı)", "text-bg-warning"),
                _ => ($"Güncel ({days.Value} gün var)", "text-bg-success")
            };
            return new VaccinationItemDto(v.Id, v.VaccineName, v.AdministeredDate, v.NextDueDate, days, label, badge,
                v.Veterinarian?.FullName, v.BatchNumber, v.Notes);
        }).ToList();
    }

    public async Task<(ResourceAccessStatus Status, PetDetailDto? Pet)> GetPetDetailAsync(int petId,
        string callerUserId, bool isAdmin, bool isVeterinarian, CancellationToken ct = default)
    {
        var (status, pet) = await ReadPetAsync(petId, callerUserId, isAdmin, isVeterinarian, true, ct);
        if (pet is null) return (status, null);

        var exams = pet.Appointments.OrderByDescending(a => a.StartAt)
            .Select(a => new PastExamItemDto(a.Id, a.StartAt, a.Clinic?.Name ?? "-", a.ServiceItem?.Name ?? "-",
                a.Veterinarian?.FullName ?? "-", FormatAppointmentStatus(a.Status), a.ExaminationNote)).ToList();
        return (status, new PetDetailDto(pet.Id, pet.OwnerId, pet.Owner?.FullName ?? "-", pet.Name, pet.Species,
            pet.Breed, pet.BirthDate, pet.WeightKg, pet.PhotoUrl, pet.Notes, MapVaccinations(pet), exams));
    }

    public async Task<(ResourceAccessStatus Status, PetVaccinationScheduleDto? Schedule)> GetVaccinationScheduleByIdAsync(
        int petId, string callerUserId, bool isAdmin, bool isVeterinarian, bool upcomingOnly = false, CancellationToken ct = default)
    {
        var (status, pet) = await ReadPetAsync(petId, callerUserId, isAdmin, isVeterinarian, false, ct);
        if (pet is null) return (status, null);

        var all = MapVaccinations(pet);
        var upcoming = all.Where(v => v.NextDueDate.HasValue).ToList();
        return (status, new PetVaccinationScheduleDto(pet.Id, pet.Name, pet.Species, pet.Breed, upcomingOnly ? upcoming : all, upcoming));
    }

    public async Task<(Pet? Match, IReadOnlyList<PetSummaryDto> AmbiguousMatches)> ResolveOwnerPetAsync(
        string ownerId, string petName, int? petId = null, CancellationToken ct = default)
    {
        var q = db.Pets.AsNoTracking().Where(p => p.OwnerId == ownerId);
        if (petId.HasValue) return (await q.FirstOrDefaultAsync(p => p.Id == petId, ct), []);
        if (string.IsNullOrWhiteSpace(petName)) return (null, []);

        var pets = await q.Include(p => p.VaccinationRecords).OrderBy(p => p.Id).ToListAsync(ct);
        var matches = pets.Where(p => string.Compare(p.Name.Trim(), petName.Trim(), true, TrCulture) == 0).ToList();
        return matches.Count == 1 ? (matches[0], []) : (null, matches.Select(Summary).ToList());
    }

    public async Task<(ResourceAccessStatus Status, Pet? Entity)> GetEditablePetAsync(int petId, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        var pet = await db.Pets.FindAsync([petId], ct);
        if (pet is null) return (ResourceAccessStatus.NotFound, null);
        return isAdmin || pet.OwnerId == callerUserId ? (ResourceAccessStatus.Ok, pet) : (ResourceAccessStatus.Forbidden, null);
    }

    public async Task<Pet> CreatePetAsync(Pet model, string ownerId, CancellationToken ct = default)
    {
        var entity = new Pet { OwnerId = ownerId };
        CopyFields(model, entity);
        db.Pets.Add(entity);
        await db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<ResourceAccessStatus> UpdatePetAsync(int petId, Pet input, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        var (status, existing) = await GetEditablePetAsync(petId, callerUserId, isAdmin, ct);
        if (status != ResourceAccessStatus.Ok || existing is null) return status;
        CopyFields(input, existing);
        await db.SaveChangesAsync(ct);
        return ResourceAccessStatus.Ok;
    }

    public async Task<(ResourceAccessStatus Status, string? ErrorMessage)> DeletePetAsync(int petId, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        var (status, existing) = await GetEditablePetAsync(petId, callerUserId, isAdmin, ct);
        if (status != ResourceAccessStatus.Ok || existing is null) return (status, null);
        try
        {
            db.Pets.Remove(existing);
            await db.SaveChangesAsync(ct);
            return (ResourceAccessStatus.Ok, null);
        }
        catch (DbUpdateException)
        {
            return (ResourceAccessStatus.Ok, "Bu evcil hayvana ait randevu geçmişi bulunduğu için silinemez.");
        }
    }

    private static void CopyFields(Pet input, Pet target)
    {
        target.Name = input.Name.Trim();
        target.Species = input.Species.Trim();
        target.Breed = input.Breed.Trim();
        target.BirthDate = input.BirthDate;
        target.WeightKg = input.WeightKg;
        target.PhotoUrl = SanitizeSafePhotoUrl(input.PhotoUrl);
        target.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
    }

    public static string? SanitizeSafePhotoUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return null;
        var text = rawUrl.Trim();
        if (text.StartsWith('/') && !text.StartsWith("//", StringComparison.Ordinal)) return text;
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? text : null;
    }

    public static bool IsSafePhotoUrlOrEmpty(string? rawUrl) =>
        string.IsNullOrWhiteSpace(rawUrl) || SanitizeSafePhotoUrl(rawUrl) is not null;

    public static string FormatAppointmentStatus(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        _ => "İptal Edildi"
    };
}
