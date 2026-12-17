using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

public sealed class AppointmentService : IAppointmentService
{
    private static readonly SemaphoreSlim BookingGate = new(1, 1);

    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public AppointmentService(ApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<(bool ServiceFound, IReadOnlyList<AvailableVetSlotsDto> Slots, string? ErrorMessage)> GetAvailableSlotsAsync(
        int serviceItemId,
        DateOnly date,
        int? veterinarianId = null,
        CancellationToken cancellationToken = default)
    {
        if (date < _clock.TodayLocal)
        {
            return (true, Array.Empty<AvailableVetSlotsDto>(), "Geçmiş bir tarih için uygun saat sorgulanamaz.");
        }

        var service = await _db.ServiceItems
            .AsNoTracking()
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == serviceItemId && s.IsActive && s.Clinic!.IsActive, cancellationToken);

        if (service is null)
        {
            return (false, Array.Empty<AvailableVetSlotsDto>(), "Hizmet bulunamadı veya aktif değil.");
        }

        IQueryable<Veterinarian> vetsQuery = _db.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive && v.ClinicId == service.ClinicId)
            .Where(v => v.VeterinarianServices.Any(vs => vs.ServiceItemId == service.Id));

        if (veterinarianId.HasValue)
        {
            vetsQuery = vetsQuery.Where(v => v.Id == veterinarianId.Value);
        }

        var vets = await vetsQuery
            .Include(v => v.Availabilities)
            .OrderBy(v => v.FullName)
            .ToListAsync(cancellationToken);
        if (vets.Count == 0)
        {
            return (true, Array.Empty<AvailableVetSlotsDto>(), null);
        }

        var vetIds = vets.Select(v => v.Id).ToList();
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = date.ToDateTime(TimeOnly.MaxValue);

        var dayAppointments = await _db.Appointments
            .AsNoTracking()
            .Where(a => vetIds.Contains(a.VeterinarianId))
            .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
            .Where(a => a.StartAt < dayEnd && a.EndAt > dayStart)
            .ToListAsync(cancellationToken);

        var nowLocal = _clock.NowLocal;
        var result = new List<AvailableVetSlotsDto>();

        foreach (var vet in vets)
        {
            var avail = vet.Availabilities.FirstOrDefault(a => a.DayOfWeek == date.DayOfWeek && a.IsAvailable);
            if (avail is null)
            {
                continue;
            }

            var windowStart = avail.StartTime > service.Clinic!.OpeningTime ? avail.StartTime : service.Clinic.OpeningTime;
            var windowEnd = avail.EndTime < service.Clinic.ClosingTime ? avail.EndTime : service.Clinic.ClosingTime;

            var openTimes = new List<string>();
            var vetExisting = dayAppointments.Where(a => a.VeterinarianId == vet.Id).ToList();

            for (var cursor = windowStart;
                 cursor.AddMinutes(service.DurationMinutes) <= windowEnd && cursor.AddMinutes(service.DurationMinutes) > cursor;
                 cursor = cursor.AddMinutes(DatabaseConstants.DefaultSlotStepMinutes))
            {
                var slotStart = date.ToDateTime(cursor);
                var slotEnd = slotStart.AddMinutes(service.DurationMinutes);

                if (slotStart <= nowLocal)
                {
                    continue;
                }

                var hasOverlap = vetExisting.Any(a => a.StartAt < slotEnd && a.EndAt > slotStart);
                if (!hasOverlap)
                {
                    openTimes.Add(cursor.ToString("HH:mm"));
                }
            }

            result.Add(new AvailableVetSlotsDto(
                vet.Id,
                vet.FullName,
                vet.Title,
                vet.Specialties,
                service.ClinicId,
                service.Clinic.Name,
                service.Id,
                service.Name,
                service.DurationMinutes,
                service.Price,
                openTimes));
        }

        return (true, result, null);
    }

    public async Task<AppointmentOperationResult> CreateAppointmentAsync(
        CreateAppointmentCommand command,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var pet = await _db.Pets
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == command.PetId, cancellationToken);

        if (pet is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Seçilen evcil hayvan bulunamadı.");
        }

        if (!isAdmin && !string.Equals(pet.OwnerId, callerUserId, StringComparison.Ordinal))
        {
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Forbidden,
                false,
                "Yalnızca kendi hesabınıza kayıtlı evcil hayvanlar için randevu alabilirsiniz.");
        }

        var service = await _db.ServiceItems
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == command.ServiceItemId && s.IsActive && s.Clinic!.IsActive, cancellationToken);

        if (service is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Seçilen hizmet bulunamadı veya aktif değil.");
        }

        var vet = await _db.Veterinarians
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == command.VeterinarianId && v.IsActive, cancellationToken);

        if (vet is null || vet.ClinicId != service.ClinicId)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Seçilen veteriner hekim bu klinikte aktif değil.");
        }

        if (!vet.VeterinarianServices.Any(vs => vs.ServiceItemId == service.Id))
        {
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                false,
                $"{vet.Title} {vet.FullName}, '{service.Name}' hizmetini vermemektedir.");
        }

        var normalizedInputStart = _clock.ToTurkeyLocal(command.StartAt);
        var nowLocal = _clock.NowLocal;
        if (normalizedInputStart <= nowLocal)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Geçmiş bir tarih veya saat için randevu oluşturulamaz.");
        }

        var startAt = new DateTime(
            normalizedInputStart.Year,
            normalizedInputStart.Month,
            normalizedInputStart.Day,
            normalizedInputStart.Hour,
            normalizedInputStart.Minute,
            0);
        var endAt = startAt.AddMinutes(service.DurationMinutes);

        if (endAt.Date != startAt.Date)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Randevu süresi gün sınırını aşamaz.");
        }

        var startTime = TimeOnly.FromDateTime(startAt);
        var endTime = TimeOnly.FromDateTime(endAt);
        var clinic = service.Clinic!;

        if (startTime < clinic.OpeningTime || endTime > clinic.ClosingTime)
        {
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                false,
                $"Randevu aralığı ({startTime:HH:mm} - {endTime:HH:mm}), kliniğin çalışma saatleri ({clinic.OpeningTime:HH:mm} - {clinic.ClosingTime:HH:mm}) dışındadır.");
        }

        var dayAvail = vet.Availabilities.FirstOrDefault(a => a.DayOfWeek == startAt.DayOfWeek && a.IsAvailable);
        if (dayAvail is null || startTime < dayAvail.StartTime || endTime > dayAvail.EndTime)
        {
            var availInfo = dayAvail is null
                ? "bu gün hizmet vermemektedir"
                : $"{dayAvail.StartTime:HH:mm} - {dayAvail.EndTime:HH:mm} saatleri arasında müsaittir";
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                true,
                $"{vet.Title} {vet.FullName} seçilen günde {availInfo}; {startTime:HH:mm} - {endTime:HH:mm} aralığı uygun değildir.");
        }

        await BookingGate.WaitAsync(cancellationToken);
        try
        {
            await using var tx = _db.Database.CurrentTransaction is null
                ? await _db.Database.BeginTransactionAsync(cancellationToken)
                : null;

            var vetConflict = await _db.Appointments
                .AsNoTracking()
                .Where(a => a.VeterinarianId == vet.Id)
                .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
                .Where(a => a.StartAt < endAt && a.EndAt > startAt)
                .OrderBy(a => a.StartAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (vetConflict is not null)
            {
                return new AppointmentOperationResult(
                    false,
                    ResourceAccessStatus.Ok,
                    true,
                    $"Çakışma tespit edildi: {vet.Title} {vet.FullName} hekimin {vetConflict.StartAt:HH:mm} - {vetConflict.EndAt:HH:mm} saatleri arasında başka bir randevusu bulunduğu için {startTime:HH:mm} - {endTime:HH:mm} ({service.DurationMinutes} dk) aralığına randevu verilemez.");
            }

            var petConflict = await _db.Appointments
                .AsNoTracking()
                .Where(a => a.PetId == pet.Id)
                .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
                .Where(a => a.StartAt < endAt && a.EndAt > startAt)
                .OrderBy(a => a.StartAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (petConflict is not null)
            {
                return new AppointmentOperationResult(
                    false,
                    ResourceAccessStatus.Ok,
                    true,
                    $"Çakışma tespit edildi: {pet.Name} için {petConflict.StartAt:HH:mm} - {petConflict.EndAt:HH:mm} saatleri arasında zaten aktif bir randevu bulunmaktadır.");
            }

            var appointment = new Appointment
            {
                ClinicId = clinic.Id,
                PetId = pet.Id,
                VeterinarianId = vet.Id,
                ServiceItemId = service.Id,
                StartAt = startAt,
                EndAt = endAt,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price,
                Status = AppointmentStatus.Pending,
                OwnerNote = string.IsNullOrWhiteSpace(command.OwnerNote) ? null : command.OwnerNote.Trim()
            };

            _db.Appointments.Add(appointment);
            await _db.SaveChangesAsync(cancellationToken);

            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            var summary = MapSummary(appointment, clinic, pet, vet, service);
            return new AppointmentOperationResult(
                true,
                ResourceAccessStatus.Ok,
                false,
                "Randevunuz 'Bekliyor' durumunda oluşturuldu. Veteriner hekim veya klinik yönetimi onayından sonra kesinleşecektir.",
                summary);
        }
        finally
        {
            BookingGate.Release();
        }
    }

    public async Task<AppointmentOperationResult> RescheduleAppointmentAsync(
        int appointmentId,
        int serviceItemId,
        int veterinarianId,
        DateTime newStartAt,
        string? ownerNote,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.Appointments
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (existing is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Randevu kaydı bulunamadı.");
        }

        if (!isAdmin && !string.Equals(existing.Pet?.OwnerId, callerUserId, StringComparison.Ordinal))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Forbidden, false, "Bu randevuyu güncelleme yetkiniz bulunmuyor.");
        }

        if (existing.Status is AppointmentStatus.Completed or AppointmentStatus.Cancelled or AppointmentStatus.Rejected)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Tamamlanmış, reddedilmiş veya iptal edilmiş randevular yeniden planlanamaz.");
        }

        var service = await _db.ServiceItems
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == serviceItemId && s.IsActive && s.Clinic!.IsActive, cancellationToken);

        if (service is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Seçilen hizmet bulunamadı veya aktif değil.");
        }

        var vet = await _db.Veterinarians
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId && v.IsActive, cancellationToken);

        if (vet is null || vet.ClinicId != service.ClinicId)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Seçilen veteriner hekim bu klinikte aktif değil.");
        }

        if (!vet.VeterinarianServices.Any(vs => vs.ServiceItemId == service.Id))
        {
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                false,
                $"{vet.Title} {vet.FullName}, '{service.Name}' hizmetini vermemektedir.");
        }

        var normalizedStart = _clock.ToTurkeyLocal(newStartAt);
        if (normalizedStart <= _clock.NowLocal)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Geçmiş bir tarih veya saat için randevu planlanamaz.");
        }

        var startAt = new DateTime(
            normalizedStart.Year,
            normalizedStart.Month,
            normalizedStart.Day,
            normalizedStart.Hour,
            normalizedStart.Minute,
            0);
        var endAt = startAt.AddMinutes(service.DurationMinutes);
        if (endAt.Date != startAt.Date)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Randevu süresi gün sınırını aşamaz.");
        }

        var startTime = TimeOnly.FromDateTime(startAt);
        var endTime = TimeOnly.FromDateTime(endAt);
        var clinic = service.Clinic!;

        if (startTime < clinic.OpeningTime || endTime > clinic.ClosingTime)
        {
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                false,
                $"Randevu aralığı ({startTime:HH:mm} - {endTime:HH:mm}), kliniğin çalışma saatleri ({clinic.OpeningTime:HH:mm} - {clinic.ClosingTime:HH:mm}) dışındadır.");
        }

        var dayAvail = vet.Availabilities.FirstOrDefault(a => a.DayOfWeek == startAt.DayOfWeek && a.IsAvailable);
        if (dayAvail is null || startTime < dayAvail.StartTime || endTime > dayAvail.EndTime)
        {
            var availInfo = dayAvail is null
                ? "bu gün hizmet vermemektedir"
                : $"{dayAvail.StartTime:HH:mm} - {dayAvail.EndTime:HH:mm} saatleri arasında müsaittir";
            return new AppointmentOperationResult(
                false,
                ResourceAccessStatus.Ok,
                true,
                $"{vet.Title} {vet.FullName} seçilen günde {availInfo}; {startTime:HH:mm} - {endTime:HH:mm} aralığı uygun değildir.");
        }

        await BookingGate.WaitAsync(cancellationToken);
        try
        {
            await using var tx = _db.Database.CurrentTransaction is null
                ? await _db.Database.BeginTransactionAsync(cancellationToken)
                : null;

            var vetConflict = await _db.Appointments
                .AsNoTracking()
                .Where(a => a.Id != appointmentId && a.VeterinarianId == vet.Id)
                .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
                .Where(a => a.StartAt < endAt && a.EndAt > startAt)
                .OrderBy(a => a.StartAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (vetConflict is not null)
            {
                return new AppointmentOperationResult(
                    false,
                    ResourceAccessStatus.Ok,
                    true,
                    $"Çakışma tespit edildi: {vet.Title} {vet.FullName} hekimin {vetConflict.StartAt:HH:mm} - {vetConflict.EndAt:HH:mm} saatleri arasında başka bir randevusu bulunmaktadır.");
            }

            var petConflict = await _db.Appointments
                .AsNoTracking()
                .Where(a => a.Id != appointmentId && a.PetId == existing.PetId)
                .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
                .Where(a => a.StartAt < endAt && a.EndAt > startAt)
                .OrderBy(a => a.StartAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (petConflict is not null)
            {
                return new AppointmentOperationResult(
                    false,
                    ResourceAccessStatus.Ok,
                    true,
                    $"Çakışma tespit edildi: {existing.Pet!.Name} için {petConflict.StartAt:HH:mm} - {petConflict.EndAt:HH:mm} saatleri arasında başka bir aktif randevu bulunmaktadır.");
            }

            existing.ClinicId = clinic.Id;
            existing.ServiceItemId = service.Id;
            existing.VeterinarianId = vet.Id;
            existing.StartAt = startAt;
            existing.EndAt = endAt;
            existing.DurationMinutes = service.DurationMinutes;
            existing.Price = service.Price;
            existing.OwnerNote = string.IsNullOrWhiteSpace(ownerNote) ? null : ownerNote.Trim();
            if (!isAdmin)
            {
                existing.Status = AppointmentStatus.Pending;
            }

            await _db.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            var summary = MapSummary(existing, clinic, existing.Pet!, vet, service);
            return new AppointmentOperationResult(true, ResourceAccessStatus.Ok, false, "Randevu bilgileri güncellendi.", summary);
        }
        finally
        {
            BookingGate.Release();
        }
    }

    public async Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForMemberAsync(
        string ownerId,
        int? take = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Appointment> query = BaseAppointmentsQuery()
            .Where(a => a.Pet!.OwnerId == ownerId)
            .OrderByDescending(a => a.StartAt);

        if (take.HasValue && take.Value > 0)
        {
            query = query.Take(take.Value);
        }

        var list = await query.ToListAsync(cancellationToken);
        return list.Select(a => MapSummary(a, a.Clinic!, a.Pet!, a.Veterinarian!, a.ServiceItem!)).ToList();
    }

    public async Task<(ResourceAccessStatus Status, AppointmentSummaryDto? Appointment)> GetAppointmentDetailAsync(
        int appointmentId,
        string callerUserId,
        bool isAdmin,
        bool isVeterinarian,
        CancellationToken cancellationToken = default)
    {
        var item = await BaseAppointmentsQuery()
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (item is null)
        {
            return (ResourceAccessStatus.NotFound, null);
        }

        var isOwner = string.Equals(item.Pet?.OwnerId, callerUserId, StringComparison.Ordinal);
        var isAssignedVet = isVeterinarian && string.Equals(item.Veterinarian?.UserId, callerUserId, StringComparison.Ordinal);

        if (!isAdmin && !isOwner && !isAssignedVet)
        {
            return (ResourceAccessStatus.Forbidden, null);
        }

        return (ResourceAccessStatus.Ok, MapSummary(item, item.Clinic!, item.Pet!, item.Veterinarian!, item.ServiceItem!));
    }

    public async Task<AppointmentOperationResult> CancelAppointmentAsync(
        int appointmentId,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var item = await _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (item is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Randevu bulunamadı.");
        }

        if (!isAdmin && !string.Equals(item.Pet?.OwnerId, callerUserId, StringComparison.Ordinal))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Forbidden, false, "Bu randevuyu iptal etme yetkiniz bulunmuyor.");
        }

        if (item.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Yalnızca 'Bekliyor' veya 'Onaylandı' durumundaki randevular iptal edilebilir.");
        }

        if (!isAdmin && item.StartAt <= _clock.NowLocal)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Başlangıç saati geçmiş bir randevu iptal edilemez.");
        }

        item.Status = AppointmentStatus.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);
        return new AppointmentOperationResult(true, ResourceAccessStatus.Ok, false, "Randevu iptal edildi.");
    }

    public async Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForVeterinarianUserAsync(
        string vetUserId,
        AppointmentStatus? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        var query = BaseAppointmentsQuery()
            .Where(a => a.Veterinarian!.UserId == vetUserId);

        if (statusFilter.HasValue)
        {
            query = query.Where(a => a.Status == statusFilter.Value);
        }

        var list = await query
            .OrderByDescending(a => a.StartAt)
            .ToListAsync(cancellationToken);

        return list.Select(a => MapSummary(a, a.Clinic!, a.Pet!, a.Veterinarian!, a.ServiceItem!)).ToList();
    }

    public async Task<AppointmentOperationResult> DecideAppointmentAsync(
        int appointmentId,
        bool approve,
        string? decisionReason,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var item = await _db.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (item is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Randevu kaydı bulunamadı.");
        }

        if (!isAdmin && !string.Equals(item.Veterinarian?.UserId, callerUserId, StringComparison.Ordinal))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Forbidden, false, "Yalnızca kendinize atanmış randevuları onaylayabilir veya reddedebilirsiniz.");
        }

        if (item.Status != AppointmentStatus.Pending)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Yalnızca 'Bekliyor' durumundaki randevular onaylanabilir veya reddedilebilir.");
        }

        item.Status = approve ? AppointmentStatus.Approved : AppointmentStatus.Rejected;
        item.DecisionReason = string.IsNullOrWhiteSpace(decisionReason) ? null : decisionReason.Trim();
        await _db.SaveChangesAsync(cancellationToken);

        return new AppointmentOperationResult(
            true,
            ResourceAccessStatus.Ok,
            false,
            approve ? "Randevu onaylandı." : "Randevu reddedildi.");
    }

    public async Task<AppointmentOperationResult> CompleteAppointmentWithNoteAsync(
        int appointmentId,
        string examinationNote,
        string? vaccineName,
        DateOnly? nextVaccineDueDate,
        string callerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(examinationNote))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Muayene notu boş bırakılamaz.");
        }

        var item = await _db.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (item is null)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.NotFound, false, "Randevu kaydı bulunamadı.");
        }

        if (!isAdmin && !string.Equals(item.Veterinarian?.UserId, callerUserId, StringComparison.Ordinal))
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Forbidden, false, "Yalnızca kendinize atanmış randevulara muayene notu girebilirsiniz.");
        }

        if (item.Status != AppointmentStatus.Approved)
        {
            return new AppointmentOperationResult(false, ResourceAccessStatus.Ok, false, "Yalnızca 'Onaylandı' durumundaki randevular tamamlanarak muayene notu girilebilir.");
        }

        item.Status = AppointmentStatus.Completed;
        item.ExaminationNote = examinationNote.Trim();

        if (!string.IsNullOrWhiteSpace(vaccineName))
        {
            var administeredDate = DateOnly.FromDateTime(item.StartAt);
            if (nextVaccineDueDate.HasValue && nextVaccineDueDate.Value < administeredDate)
            {
                return new AppointmentOperationResult(
                    false,
                    ResourceAccessStatus.Ok,
                    false,
                    "Sonraki aşı doz tarihi randevu/uygulama tarihinden önce olamaz.");
            }

            _db.VaccinationRecords.Add(new VaccinationRecord
            {
                PetId = item.PetId,
                VeterinarianId = item.VeterinarianId,
                VaccineName = vaccineName.Trim(),
                AdministeredDate = administeredDate,
                NextDueDate = nextVaccineDueDate,
                Notes = $"Randevu #{item.Id} muayenesi sırasında işlendi."
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new AppointmentOperationResult(true, ResourceAccessStatus.Ok, false, "Randevu tamamlandı ve muayene notu kaydedildi.");
    }

    public async Task<IReadOnlyList<VeterinarianDirectoryDto>> QueryVeterinariansAsync(
        int? clinicId,
        int? serviceId,
        string? specialty,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive && v.Clinic!.IsActive)
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.ServiceItem)
            .AsQueryable();

        if (clinicId.HasValue)
        {
            query = query.Where(v => v.ClinicId == clinicId.Value);
        }

        if (serviceId.HasValue)
        {
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.ServiceItemId == serviceId.Value));
        }

        var list = await query.OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(specialty))
        {
            var term = specialty.Trim();
            list = list
                .Where(v => v.Specialties.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .ToList();
        }

        return list.Select(v => new VeterinarianDirectoryDto(
            v.Id,
            v.FullName,
            v.Title,
            v.Specialties,
            v.ClinicId,
            v.Clinic!.Name,
            v.VeterinarianServices
                .Where(vs => vs.ServiceItem is { IsActive: true })
                .Select(vs => vs.ServiceItem!.Name)
                .OrderBy(n => n)
                .ToList())).ToList();
    }

    public async Task<IReadOnlyList<ServiceRevenueReportItemDto>> GetServiceRevenueReportAsync(
        int? clinicId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default)
    {
        var servicesQuery = _db.ServiceItems
            .AsNoTracking()
            .Include(s => s.Clinic)
            .AsQueryable();

        if (clinicId.HasValue)
        {
            servicesQuery = servicesQuery.Where(s => s.ClinicId == clinicId.Value);
        }

        var services = await servicesQuery.OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(cancellationToken);

        var apptQuery = _db.Appointments.AsNoTracking().AsQueryable();
        if (clinicId.HasValue)
        {
            apptQuery = apptQuery.Where(a => a.ClinicId == clinicId.Value);
        }

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue);
            apptQuery = apptQuery.Where(a => a.StartAt >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue);
            apptQuery = apptQuery.Where(a => a.StartAt <= end);
        }

        var appointments = await apptQuery
            .Select(a => new { a.ServiceItemId, a.Status, a.Price })
            .ToListAsync(cancellationToken);

        var grouped = appointments
            .GroupBy(a => a.ServiceItemId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return services.Select(s =>
        {
            grouped.TryGetValue(s.Id, out var rows);
            rows ??= [];

            var completedRev = rows.Where(r => r.Status == AppointmentStatus.Completed).Sum(r => r.Price);
            var pipeline = rows.Where(r => r.Status is AppointmentStatus.Pending or AppointmentStatus.Approved).Sum(r => r.Price);

            return new ServiceRevenueReportItemDto(
                s.Id,
                s.Name,
                s.Category,
                s.Clinic?.Name ?? "-",
                s.Price,
                rows.Count,
                rows.Count(r => r.Status == AppointmentStatus.Completed),
                rows.Count(r => r.Status == AppointmentStatus.Pending),
                completedRev,
                pipeline);
        }).ToList();
    }

    private IQueryable<Appointment> BaseAppointmentsQuery()
    {
        return _db.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem);
    }

    private static AppointmentSummaryDto MapSummary(
        Appointment a,
        Clinic clinic,
        Pet pet,
        Veterinarian vet,
        ServiceItem service)
    {
        return new AppointmentSummaryDto(
            a.Id,
            clinic.Id,
            clinic.Name,
            pet.Id,
            pet.Name,
            pet.Species,
            pet.OwnerId,
            pet.Owner?.FullName ?? "-",
            vet.Id,
            $"{vet.Title} {vet.FullName}",
            service.Id,
            service.Name,
            a.StartAt,
            a.EndAt,
            a.DurationMinutes,
            a.Price,
            a.Status,
            PetService.FormatAppointmentStatus(a.Status),
            a.OwnerNote,
            a.ExaminationNote,
            a.DecisionReason);
    }
}
