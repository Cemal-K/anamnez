using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Services.Implementations;

public sealed class AppointmentService(ApplicationDbContext db, IDateTimeProvider clock) : IAppointmentService
{
    private IQueryable<Appointment> ActiveAppointments =>
        db.Appointments.Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled);

    private IQueryable<Appointment> WithDetails() =>
        db.Appointments.AsNoTracking()
            .Include(a => a.Clinic).Include(a => a.Veterinarian).Include(a => a.ServiceItem)
            .Include(a => a.Pet).ThenInclude(p => p!.Owner);

    private Task<ServiceItem?> FindServiceAsync(int id, CancellationToken ct) =>
        db.ServiceItems.Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == id && s.IsActive && s.Clinic!.IsActive, ct);

    private static AppointmentOperationResult Error(string message, ResourceAccessStatus status = ResourceAccessStatus.Ok, bool conflict = false) =>
        new(false, status, conflict, message);

    public async Task<(bool ServiceFound, IReadOnlyList<AvailableVetSlotsDto> Slots, string? ErrorMessage)>
        GetAvailableSlotsAsync(int serviceItemId, DateOnly date, int? veterinarianId = null, CancellationToken ct = default)
    {
        if (date < clock.TodayLocal) return (true, [], "Geçmiş bir gün için saat sorgulanamaz.");
        if (date > clock.TodayLocal.AddMonths(6)) return (true, [], "En fazla 6 ay sonrasına kadar randevu alınabilir.");

        var service = await FindServiceAsync(serviceItemId, ct);
        if (service is null) return (false, [], "Hizmet bulunamadı veya aktif değil.");
        var clinic = service.Clinic!;

        var vets = await db.Veterinarians.AsNoTracking().Include(v => v.Availabilities)
            .Where(v => v.IsActive && v.ClinicId == clinic.Id && (veterinarianId == null || v.Id == veterinarianId))
            .Where(v => v.VeterinarianServices.Any(vs => vs.ServiceItemId == service.Id))
            .OrderBy(v => v.FullName).ToListAsync(ct);

        var vetIds = vets.Select(v => v.Id).ToList();
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = date.ToDateTime(TimeOnly.MaxValue);
        var busy = await ActiveAppointments
            .Where(a => vetIds.Contains(a.VeterinarianId) && a.StartAt < dayEnd && a.EndAt > dayStart)
            .Select(a => new { a.VeterinarianId, a.StartAt, a.EndAt }).ToListAsync(ct);

        var now = clock.NowLocal;
        var result = new List<AvailableVetSlotsDto>();
        foreach (var vet in vets)
        {
            var day = vet.Availabilities.FirstOrDefault(d => d.DayOfWeek == date.DayOfWeek && d.IsAvailable);
            if (day is null) continue;

            // Klinik ve hekimin ortak çalışma aralığında hizmetin tamamı sığmalı.
            var first = date.ToDateTime(day.StartTime > clinic.OpeningTime ? day.StartTime : clinic.OpeningTime);
            var last = date.ToDateTime(day.EndTime < clinic.ClosingTime ? day.EndTime : clinic.ClosingTime)
                .AddMinutes(-service.DurationMinutes);

            var vetBusy = busy.Where(a => a.VeterinarianId == vet.Id).ToList();
            var times = new List<string>();
            for (var t = first; t <= last; t = t.AddMinutes(DatabaseConstants.DefaultSlotStepMinutes))
            {
                var finish = t.AddMinutes(service.DurationMinutes);
                if (t > now && !vetBusy.Any(a => a.StartAt < finish && a.EndAt > t))
                    times.Add(t.ToString("HH:mm"));
            }

            result.Add(new(vet.Id, vet.FullName, vet.Title, vet.Specialties, clinic.Id, clinic.Name,
                service.Id, service.Name, service.DurationMinutes, service.Price, times));
        }
        return (true, result, null);
    }

    public Task<AppointmentOperationResult> CreateAppointmentAsync(CreateAppointmentCommand command,
        string callerUserId, bool isAdmin, CancellationToken ct = default) =>
        SaveBookingAsync(null, command.PetId, command.ServiceItemId, command.VeterinarianId,
            command.StartAt, command.OwnerNote, callerUserId, isAdmin, ct);

    public Task<AppointmentOperationResult> RescheduleAppointmentAsync(int appointmentId, int serviceItemId,
        int veterinarianId, DateTime newStartAt, string? ownerNote, string callerUserId, bool isAdmin, CancellationToken ct = default) =>
        SaveBookingAsync(appointmentId, null, serviceItemId, veterinarianId, newStartAt, ownerNote, callerUserId, isAdmin, ct);

    private async Task<AppointmentOperationResult> SaveBookingAsync(int? appointmentId, int? petId, int serviceItemId,
        int veterinarianId, DateTime startAt, string? note, string callerUserId, bool isAdmin, CancellationToken ct)
    {
        // Çakışma kontrolü ile kayıt aynı veritabanı işlemi içinde yapılır.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = appointmentId is null
            ? new Appointment { PetId = petId!.Value, Status = AppointmentStatus.Pending }
            : await db.Appointments.FindAsync([appointmentId.Value], ct);
        if (item is null) return Error("Randevu bulunamadı.", ResourceAccessStatus.NotFound);

        var pet = await db.Pets.Include(p => p.Owner).FirstOrDefaultAsync(p => p.Id == item.PetId, ct);
        if (pet is null) return Error("Evcil hayvan bulunamadı.", ResourceAccessStatus.NotFound);
        if (!isAdmin && pet.OwnerId != callerUserId)
            return Error("Yalnızca kendi hayvanınız için işlem yapabilirsiniz.", ResourceAccessStatus.Forbidden);
        if (item.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            return Error("Tamamlanan, reddedilen veya iptal edilen randevu yeniden planlanamaz.");
        if (note?.Length > 500) return Error("Randevu notu 500 karakteri geçemez.");

        var service = await FindServiceAsync(serviceItemId, ct);
        if (service is null) return Error("Hizmet bulunamadı veya aktif değil.", ResourceAccessStatus.NotFound);
        var clinic = service.Clinic!;

        var vet = await db.Veterinarians.AsSplitQuery().Include(v => v.Availabilities).Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId && v.ClinicId == clinic.Id && v.IsActive, ct);
        if (vet is null) return Error("Hekim bu klinikte aktif değil.", ResourceAccessStatus.NotFound);
        if (!vet.VeterinarianServices.Any(vs => vs.ServiceItemId == service.Id))
            return Error($"{vet.FullName} bu hizmeti vermiyor.");

        var local = clock.ToTurkeyLocal(startAt);
        var start = local.Date.AddHours(local.Hour).AddMinutes(local.Minute);
        if (start <= clock.NowLocal) return Error("Geçmiş bir tarih veya saat için randevu alınamaz.");

        var date = DateOnly.FromDateTime(start);
        if (date > clock.TodayLocal.AddMonths(6)) return Error("En fazla 6 ay sonrasına kadar randevu alınabilir.");
        var end = start.AddMinutes(service.DurationMinutes);
        if (start < date.ToDateTime(clinic.OpeningTime) || end > date.ToDateTime(clinic.ClosingTime))
            return Error($"Randevu kliniğin çalışma saatleri ({clinic.OpeningTime:HH:mm} - {clinic.ClosingTime:HH:mm}) içinde olmalıdır.");

        var day = vet.Availabilities.FirstOrDefault(d => d.DayOfWeek == date.DayOfWeek && d.IsAvailable);
        if (day is null) return Error($"{vet.FullName} seçilen gün çalışmıyor.", conflict: true);
        if (start < date.ToDateTime(day.StartTime) || end > date.ToDateTime(day.EndTime))
            return Error($"{vet.FullName} seçilen gün {day.StartTime:HH:mm} - {day.EndTime:HH:mm} arasında müsait.", conflict: true);

        // Biri biterken diğeri başlayabilir; düzenlenen randevu kendisiyle çakışmaz.
        var overlap = await ActiveAppointments
            .Where(a => a.Id != item.Id && a.StartAt < end && a.EndAt > start)
            .Where(a => a.VeterinarianId == vet.Id || a.PetId == pet.Id)
            .OrderBy(a => a.StartAt).FirstOrDefaultAsync(ct);
        if (overlap is not null)
        {
            var who = overlap.VeterinarianId == vet.Id ? vet.FullName : pet.Name;
            return Error($"Çakışma: {who} için {overlap.StartAt:HH:mm} - {overlap.EndAt:HH:mm} arasında randevu var.", conflict: true);
        }

        var vetChanged = appointmentId is not null && item.VeterinarianId != vet.Id;
        item.Pet = pet;
        item.Clinic = clinic;
        item.ServiceItem = service;
        item.Veterinarian = vet;
        item.StartAt = start;
        item.EndAt = end;
        item.DurationMinutes = service.DurationMinutes;
        item.Price = service.Price;
        item.OwnerNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (!isAdmin || vetChanged) item.Status = AppointmentStatus.Pending;
        if (appointmentId is null) db.Appointments.Add(item);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var msg = appointmentId is null ? "Randevunuz oluşturuldu, onay bekliyor." : "Randevu güncellendi.";
        return new(true, ResourceAccessStatus.Ok, false, msg, MapSummary(item));
    }

    public async Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForMemberAsync(string ownerId, int? take = null, CancellationToken ct = default)
    {
        IQueryable<Appointment> q = WithDetails().Where(a => a.Pet!.OwnerId == ownerId).OrderByDescending(a => a.StartAt);
        if (take is > 0) q = q.Take(take.Value);
        return (await q.ToListAsync(ct)).Select(MapSummary).ToList();
    }

    public async Task<(ResourceAccessStatus Status, AppointmentSummaryDto? Appointment)> GetAppointmentDetailAsync(
        int appointmentId, string callerUserId, bool isAdmin, bool isVeterinarian, CancellationToken ct = default)
    {
        var item = await WithDetails().FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (item is null) return (ResourceAccessStatus.NotFound, null);

        var isOwner = item.Pet?.OwnerId == callerUserId;
        var isAssignedVet = isVeterinarian && item.Veterinarian is { IsActive: true } && item.Veterinarian.UserId == callerUserId &&
            item.Status is not (AppointmentStatus.Rejected or AppointmentStatus.Cancelled);
        return isAdmin || isOwner || isAssignedVet
            ? (ResourceAccessStatus.Ok, MapSummary(item))
            : (ResourceAccessStatus.Forbidden, null);
    }

    public async Task<AppointmentOperationResult> CancelAppointmentAsync(int appointmentId, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        var item = await db.Appointments.Include(a => a.Pet).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (item is null) return Error("Randevu bulunamadı.", ResourceAccessStatus.NotFound);
        if (!isAdmin && item.Pet?.OwnerId != callerUserId) return Error("Bu randevuyu iptal etme yetkiniz yok.", ResourceAccessStatus.Forbidden);
        if (item.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved)) return Error("Yalnızca bekleyen veya onaylı randevular iptal edilebilir.");
        if (!isAdmin && item.StartAt <= clock.NowLocal) return Error("Başlangıç saati geçmiş bir randevu iptal edilemez.");

        item.Status = AppointmentStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return new(true, ResourceAccessStatus.Ok, false, "Randevu iptal edildi.");
    }

    public async Task<IReadOnlyList<AppointmentSummaryDto>> GetAppointmentsForVeterinarianUserAsync(
        string vetUserId, AppointmentStatus? statusFilter = null, CancellationToken ct = default)
    {
        var q = WithDetails().Where(a => a.Veterinarian!.IsActive && a.Veterinarian.UserId == vetUserId && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.Rejected);
        if (statusFilter.HasValue) q = q.Where(a => a.Status == statusFilter.Value);
        return (await q.OrderByDescending(a => a.StartAt).ToListAsync(ct)).Select(MapSummary).ToList();
    }

    public async Task<AppointmentOperationResult> DecideAppointmentAsync(int appointmentId, bool approve,
        string? decisionReason, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        var item = await db.Appointments.Include(a => a.Veterinarian).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (item is null) return Error("Randevu kaydı bulunamadı.", ResourceAccessStatus.NotFound);
        if (!isAdmin && (item.Veterinarian is not { IsActive: true } || item.Veterinarian.UserId != callerUserId))
            return Error("Yalnızca aktif görevdeki kendi randevularınızı onaylayabilir veya reddedebilirsiniz.", ResourceAccessStatus.Forbidden);
        if (item.Status != AppointmentStatus.Pending) return Error("Yalnızca bekleyen randevular onaylanabilir veya reddedilebilir.");
        if (approve && item.StartAt <= clock.NowLocal) return Error("Başlangıç saati geçmiş bir randevu onaylanamaz.");
        if (decisionReason?.Length > 500) return Error("Açıklama 500 karakteri geçemez.");

        item.Status = approve ? AppointmentStatus.Approved : AppointmentStatus.Rejected;
        item.DecisionReason = string.IsNullOrWhiteSpace(decisionReason) ? null : decisionReason.Trim();
        await db.SaveChangesAsync(ct);
        return new(true, ResourceAccessStatus.Ok, false, approve ? "Randevu onaylandı." : "Randevu reddedildi.");
    }

    public async Task<AppointmentOperationResult> CompleteAppointmentWithNoteAsync(int appointmentId,
        string examinationNote, string? vaccineName, DateOnly? nextVaccineDueDate, string callerUserId, bool isAdmin, CancellationToken ct = default)
    {
        if (nextVaccineDueDate.HasValue && string.IsNullOrWhiteSpace(vaccineName))
            return Error("Sonraki doz tarihini girdiyseniz aşı adını da seçin.");
        if (string.IsNullOrWhiteSpace(examinationNote) || examinationNote.Trim().Length < 5)
            return Error("Muayene notu en az 5 karakter olmalıdır.");

        var item = await db.Appointments.Include(a => a.Veterinarian).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (item is null) return Error("Randevu kaydı bulunamadı.", ResourceAccessStatus.NotFound);
        if (!isAdmin && (item.Veterinarian is not { IsActive: true } || item.Veterinarian.UserId != callerUserId))
            return Error("Yalnızca aktif görevdeki kendi randevularınıza muayene notu girebilirsiniz.", ResourceAccessStatus.Forbidden);
        if (item.Status != AppointmentStatus.Approved) return Error("Yalnızca onaylı randevular tamamlanabilir.");

        if (!string.IsNullOrWhiteSpace(vaccineName))
        {
            if (!PetCatalog.CommonVaccines.Contains(vaccineName.Trim()))
                return Error("Listeden geçerli bir aşı seçin.");
            var apptDate = DateOnly.FromDateTime(item.StartAt);
            var applied = apptDate > clock.TodayLocal ? clock.TodayLocal : apptDate;
            if (nextVaccineDueDate.HasValue && (nextVaccineDueDate.Value < applied || nextVaccineDueDate.Value > applied.AddYears(5)))
                return Error("Sonraki aşı doz tarihi uygulama tarihi ile 5 yıl sonrası arasında olmalıdır.");

            db.VaccinationRecords.Add(new VaccinationRecord
            {
                PetId = item.PetId, VeterinarianId = item.VeterinarianId, VaccineName = vaccineName.Trim(),
                AdministeredDate = applied, NextDueDate = nextVaccineDueDate,
                Notes = $"Randevu #{item.Id} muayenesi sırasında işlendi."
            });
        }

        item.Status = AppointmentStatus.Completed;
        item.ExaminationNote = examinationNote.Trim();
        await db.SaveChangesAsync(ct);
        return new(true, ResourceAccessStatus.Ok, false, "Randevu tamamlandı ve muayene notu kaydedildi.");
    }

    public async Task<IReadOnlyList<VeterinarianDirectoryDto>> QueryVeterinariansAsync(int? clinicId,
        int? serviceId, string? specialty, CancellationToken ct = default)
    {
        var list = await db.Veterinarians.AsNoTracking()
            .Where(v => v.IsActive && v.Clinic!.IsActive)
            .Include(v => v.Clinic).Include(v => v.VeterinarianServices).ThenInclude(vs => vs.ServiceItem)
            .Where(v => clinicId == null || v.ClinicId == clinicId)
            .Where(v => serviceId == null || v.VeterinarianServices.Any(vs => vs.ServiceItemId == serviceId))
            .OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName).ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(specialty))
            list = list.Where(v => v.Specialties.Contains(specialty.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();

        return list.Select(v => new VeterinarianDirectoryDto(v.Id, v.FullName, v.Title, v.Specialties, v.ClinicId, v.Clinic!.Name,
            v.VeterinarianServices.Where(vs => vs.ServiceItem is { IsActive: true }).Select(vs => vs.ServiceItem!.Name).OrderBy(n => n).ToList())).ToList();
    }

    public async Task<IReadOnlyList<ServiceRevenueReportItemDto>> GetServiceRevenueReportAsync(int? clinicId,
        DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        var services = await db.ServiceItems.AsNoTracking().Include(s => s.Clinic)
            .Where(s => clinicId == null || s.ClinicId == clinicId)
            .OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(ct);
        var start = fromDate?.ToDateTime(TimeOnly.MinValue) ?? DateTime.MinValue;
        var end = toDate?.ToDateTime(TimeOnly.MaxValue) ?? DateTime.MaxValue;
        var appts = await db.Appointments
            .Where(a => (clinicId == null || a.ClinicId == clinicId) && a.StartAt >= start && a.StartAt <= end)
            .Select(a => new { a.ServiceItemId, a.Status, a.Price }).ToListAsync(ct);
        var grouped = appts.ToLookup(a => a.ServiceItemId);

        return services.Select(s =>
        {
            var rows = grouped[s.Id];
            return new ServiceRevenueReportItemDto(s.Id, s.Name, s.Category, s.Clinic?.Name ?? "-", s.Price,
                rows.Count(), rows.Count(r => r.Status == AppointmentStatus.Completed), rows.Count(r => r.Status == AppointmentStatus.Pending),
                rows.Where(r => r.Status == AppointmentStatus.Completed).Sum(r => r.Price),
                rows.Where(r => r.Status is AppointmentStatus.Pending or AppointmentStatus.Approved).Sum(r => r.Price));
        }).ToList();
    }

    private static AppointmentSummaryDto MapSummary(Appointment a) =>
        new(a.Id, a.ClinicId, a.Clinic!.Name, a.Pet!.Id, a.Pet.Name, a.Pet.Species, a.Pet.OwnerId,
            a.Pet.Owner?.FullName ?? "-", a.Veterinarian!.Id, $"{a.Veterinarian.Title} {a.Veterinarian.FullName}",
            a.ServiceItemId, a.ServiceItem!.Name, a.StartAt, a.EndAt, a.DurationMinutes, a.Price, a.Status,
            PetService.FormatAppointmentStatus(a.Status), a.OwnerNote, a.ExaminationNote, a.DecisionReason);
}
