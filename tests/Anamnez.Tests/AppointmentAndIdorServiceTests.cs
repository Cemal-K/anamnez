using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Implementations;
using Anamnez.Web.Services.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Anamnez.Tests;

public sealed class AppointmentAndIdorServiceTests
{
    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; init; } = new(2026, 12, 10, 7, 0, 0, DateTimeKind.Utc);

        public DateTime NowLocal => new(2026, 12, 10, 10, 0, 0);

        public DateOnly TodayLocal { get; init; } = new(2026, 12, 10);

        public DateTime ToTurkeyLocal(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value.AddHours(3) : value;
    }

    [Fact]
    public async Task CreateAppointment_EnforcesServiceDurationOverlapAndAllowsAdjacentSlot()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await using var db = CreateDb(conn);
        var seed = await SeedBasicFixtureAsync(db);
        var service = new AppointmentService(db, new FixedClock());

        // Monday 2026-12-14 10:00 -> 90-minute surgery occupies [10:00, 11:30)
        var first = await service.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                seed.AhmetPet.Id,
                seed.Surgery90Min.Id,
                seed.VetA.Id,
                new DateTime(2026, 12, 14, 10, 0, 0),
                "Kısırlaştırma randevusu"),
            seed.Ahmet.Id,
            isAdmin: false);

        Assert.True(first.Succeeded);
        Assert.Equal(AppointmentStatus.Pending, first.Appointment!.Status);
        Assert.Equal(90, first.Appointment.DurationMinutes);

        // Overlapping 30-min checkup at 11:00 -> [11:00, 11:30) collides with [10:00, 11:30)
        var colliding = await service.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                seed.AhmetPet.Id,
                seed.Checkup30Min.Id,
                seed.VetA.Id,
                new DateTime(2026, 12, 14, 11, 0, 0),
                null),
            seed.Ahmet.Id,
            isAdmin: false);

        Assert.False(colliding.Succeeded);
        Assert.True(colliding.IsConflict);
        Assert.Contains("10:00 - 11:30", colliding.Message);

        // Exact boundary 11:30 -> [11:30, 12:00) has zero overlap and must succeed
        var adjacent = await service.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                seed.AhmetPet.Id,
                seed.Checkup30Min.Id,
                seed.VetA.Id,
                new DateTime(2026, 12, 14, 11, 30, 0),
                null),
            seed.Ahmet.Id,
            isAdmin: false);

        Assert.True(adjacent.Succeeded);
        Assert.Equal(new DateTime(2026, 12, 14, 12, 0, 0), adjacent.Appointment!.EndAt);
    }

    [Fact]
    public async Task Services_BlockCrossMemberIdorAndCrossVeterinarianMutations()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await using var db = CreateDb(conn);
        var seed = await SeedBasicFixtureAsync(db);
        var clock = new FixedClock();
        var petService = new PetService(db, clock);
        var apptService = new AppointmentService(db, clock);

        // Ahmet tries to view Selin's pet -> Forbidden
        var (petAccess, petData) = await petService.GetPetDetailAsync(
            seed.SelinPet.Id,
            seed.Ahmet.Id,
            isAdmin: false,
            isVeterinarian: false);
        Assert.Equal(ResourceAccessStatus.Forbidden, petAccess);
        Assert.Null(petData);

        // Unassigned VetB tries to view Ahmet's pet chart -> Forbidden (cross-vet enumeration blocked)
        var (unassignedVetAccess, _) = await petService.GetPetDetailAsync(
            seed.AhmetPet.Id,
            seed.VetBUser.Id,
            isAdmin: false,
            isVeterinarian: true);
        Assert.Equal(ResourceAccessStatus.Forbidden, unassignedVetAccess);

        // Ahmet tries to book an appointment using Selin's petId -> Forbidden
        var idorBooking = await apptService.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                seed.SelinPet.Id,
                seed.Checkup30Min.Id,
                seed.VetA.Id,
                new DateTime(2026, 12, 14, 14, 0, 0),
                null),
            seed.Ahmet.Id,
            isAdmin: false);
        Assert.False(idorBooking.Succeeded);
        Assert.Equal(ResourceAccessStatus.Forbidden, idorBooking.AccessStatus);

        // Legitimate booking for Ahmet's pet with VetA
        var validBooking = await apptService.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                seed.AhmetPet.Id,
                seed.Checkup30Min.Id,
                seed.VetA.Id,
                new DateTime(2026, 12, 14, 14, 0, 0),
                null),
            seed.Ahmet.Id,
            isAdmin: false);
        Assert.True(validBooking.Succeeded);

        // VetB tries to approve VetA's appointment -> Forbidden
        var wrongVetDecision = await apptService.DecideAppointmentAsync(
            validBooking.Appointment!.Id,
            approve: true,
            decisionReason: null,
            callerUserId: seed.VetBUser.Id,
            isAdmin: false);
        Assert.False(wrongVetDecision.Succeeded);
        Assert.Equal(ResourceAccessStatus.Forbidden, wrongVetDecision.AccessStatus);

        // VetA approves and completes with exam note + vaccine record
        var rightVetApprove = await apptService.DecideAppointmentAsync(
            validBooking.Appointment.Id,
            approve: true,
            decisionReason: "Onaylandı",
            callerUserId: seed.VetAUser.Id,
            isAdmin: false);
        Assert.True(rightVetApprove.Succeeded);

        var complete = await apptService.CompleteAppointmentWithNoteAsync(
            validBooking.Appointment.Id,
            examinationNote: "Ateş normal, kuduz aşısı uygulandı.",
            vaccineName: "Kuduz Aşısı",
            nextVaccineDueDate: new DateOnly(2027, 12, 14),
            callerUserId: seed.VetAUser.Id,
            isAdmin: false);
        Assert.True(complete.Succeeded);

        // Duplicate completion on an already Completed appointment is rejected (no duplicate vaccine row)
        var duplicateComplete = await apptService.CompleteAppointmentWithNoteAsync(
            validBooking.Appointment.Id,
            examinationNote: "Tekrar gönderim",
            vaccineName: "Kuduz Aşısı",
            nextVaccineDueDate: new DateOnly(2027, 12, 14),
            callerUserId: seed.VetAUser.Id,
            isAdmin: false);
        Assert.False(duplicateComplete.Succeeded);
        Assert.Equal(1, await db.VaccinationRecords.CountAsync(v => v.PetId == seed.AhmetPet.Id));

        var report = await apptService.GetServiceRevenueReportAsync(seed.Clinic.Id, null, null);
        var checkupRow = report.Single(r => r.ServiceItemId == seed.Checkup30Min.Id);
        Assert.Equal(1, checkupRow.CompletedAppointments);
        Assert.Equal(750m, checkupRow.CompletedRevenue);
    }

    [Fact]
    public async Task McpTokenService_StoresOnlySha256HashAndRejectsTamperedToken()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await using var db = CreateDb(conn);
        var seed = await SeedBasicFixtureAsync(db);
        var tokenService = new McpTokenService(db, new FixedClock());

        var rawToken = await tokenService.IssueNewTokenAsync(seed.Ahmet.Id);

        Assert.StartsWith("anm_", rawToken);
        var storedUser = await db.Users.AsNoTracking().SingleAsync(u => u.Id == seed.Ahmet.Id);
        Assert.NotEqual(rawToken, storedUser.McpTokenHash);
        Assert.Equal(64, storedUser.McpTokenHash!.Length);

        var validated = await tokenService.ValidateTokenAsync(rawToken);
        Assert.NotNull(validated);
        Assert.Equal(seed.Ahmet.Id, validated!.Id);

        var tampered = await tokenService.ValidateTokenAsync(rawToken[..^1] + (rawToken[^1] == 'a' ? 'b' : 'a'));
        Assert.Null(tampered);

        await tokenService.RevokeTokenAsync(seed.Ahmet.Id);
        Assert.Null(await tokenService.ValidateTokenAsync(rawToken));
    }

    [Fact]
    public async Task AppointmentService_BlocksSamePetDoubleBookingPastCancelAndBadVaccineDate()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await using var db = CreateDb(conn);
        var seed = await SeedBasicFixtureAsync(db);

        // Give VetB Monday availability too so VetB is free when VetA is busy
        db.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = seed.VetB.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(17, 0),
            IsAvailable = true
        });
        await db.SaveChangesAsync();

        var service = new AppointmentService(db, new FixedClock());

        // 1. Book Pamuk with VetA at Monday 10:00-10:30
        var first = await service.CreateAppointmentAsync(
            new CreateAppointmentCommand(seed.AhmetPet.Id, seed.Checkup30Min.Id, seed.VetA.Id, new DateTime(2026, 12, 14, 10, 0, 0), null),
            seed.Ahmet.Id,
            isAdmin: false);
        Assert.True(first.Succeeded);

        // 2. Trying to book the SAME pet (Pamuk) with VetB at 10:00-10:30 must fail as conflict
        var samePetOverlap = await service.CreateAppointmentAsync(
            new CreateAppointmentCommand(seed.AhmetPet.Id, seed.Checkup30Min.Id, seed.VetB.Id, new DateTime(2026, 12, 14, 10, 0, 0), null),
            seed.Ahmet.Id,
            isAdmin: false);
        Assert.False(samePetOverlap.Succeeded);
        Assert.True(samePetOverlap.IsConflict);

        // 3. Reschedule to 13:00 succeeds
        var rescheduled = await service.RescheduleAppointmentAsync(
            first.Appointment!.Id,
            seed.Checkup30Min.Id,
            seed.VetA.Id,
            new DateTime(2026, 12, 14, 13, 0, 0),
            "Saat güncellendi",
            seed.Ahmet.Id,
            isAdmin: true);
        Assert.True(rescheduled.Succeeded);
        Assert.Equal(new DateTime(2026, 12, 14, 13, 0, 0), rescheduled.Appointment!.StartAt);

        // 4. Approve then reject bad vaccine next-due date earlier than appointment date
        await service.DecideAppointmentAsync(first.Appointment.Id, true, null, seed.VetAUser.Id, isAdmin: false);
        var badVaccineDate = await service.CompleteAppointmentWithNoteAsync(
            first.Appointment.Id,
            "Muayene yapıldı",
            "Kuduz Aşısı",
            new DateOnly(2026, 12, 1),
            seed.VetAUser.Id,
            isAdmin: false);
        Assert.False(badVaccineDate.Succeeded);

        // 5. Past appointment cannot be cancelled by member
        var pastAppt = new Appointment
        {
            ClinicId = seed.Clinic.Id,
            PetId = seed.AhmetPet.Id,
            VeterinarianId = seed.VetA.Id,
            ServiceItemId = seed.Checkup30Min.Id,
            StartAt = new DateTime(2026, 12, 9, 10, 0, 0),
            EndAt = new DateTime(2026, 12, 9, 10, 30, 0),
            DurationMinutes = 30,
            Price = 750m,
            Status = AppointmentStatus.Approved
        };
        db.Appointments.Add(pastAppt);
        await db.SaveChangesAsync();

        var cancelPast = await service.CancelAppointmentAsync(pastAppt.Id, seed.Ahmet.Id, isAdmin: false);
        Assert.False(cancelPast.Succeeded);
    }

    private static ApplicationDbContext CreateDb(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        var db = new ApplicationDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static async Task<(
        Clinic Clinic,
        ServiceItem Checkup30Min,
        ServiceItem Surgery90Min,
        ApplicationUser VetAUser,
        ApplicationUser VetBUser,
        Veterinarian VetA,
        Veterinarian VetB,
        ApplicationUser Ahmet,
        ApplicationUser Selin,
        Pet AhmetPet,
        Pet SelinPet)> SeedBasicFixtureAsync(ApplicationDbContext db)
    {
        var ahmet = new ApplicationUser { UserName = "ahmet@test.local", Email = "ahmet@test.local", FullName = "Ahmet" };
        var selin = new ApplicationUser { UserName = "selin@test.local", Email = "selin@test.local", FullName = "Selin" };
        var vetAUser = new ApplicationUser { UserName = "veta@test.local", Email = "veta@test.local", FullName = "Hekim A" };
        var vetBUser = new ApplicationUser { UserName = "vetb@test.local", Email = "vetb@test.local", FullName = "Hekim B" };
        db.Users.AddRange(ahmet, selin, vetAUser, vetBUser);

        var clinic = new Clinic
        {
            Name = "Test Kliniği",
            Address = "Serdivan",
            Phone = "02640000000",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0)
        };
        db.Clinics.Add(clinic);
        await db.SaveChangesAsync();

        var checkup = new ServiceItem { ClinicId = clinic.Id, Name = "Muayene", Category = "Muayene", DurationMinutes = 30, Price = 750m };
        var surgery = new ServiceItem { ClinicId = clinic.Id, Name = "Kısırlaştırma", Category = "Cerrahi", DurationMinutes = 90, Price = 4500m };
        db.ServiceItems.AddRange(checkup, surgery);

        var vetA = new Veterinarian { ClinicId = clinic.Id, UserId = vetAUser.Id, FullName = "Hekim A", Specialties = "Cerrahi" };
        var vetB = new Veterinarian { ClinicId = clinic.Id, UserId = vetBUser.Id, FullName = "Hekim B", Specialties = "Dahiliye" };
        db.Veterinarians.AddRange(vetA, vetB);

        var ahmetPet = new Pet { OwnerId = ahmet.Id, Name = "Pamuk", Species = "Kedi", Breed = "Tekir", BirthDate = new DateOnly(2024, 1, 1), WeightKg = 4m };
        var selinPet = new Pet { OwnerId = selin.Id, Name = "Maviş", Species = "Kuş", Breed = "Muhabbet", BirthDate = new DateOnly(2025, 1, 1), WeightKg = 0.05m };
        db.Pets.AddRange(ahmetPet, selinPet);
        await db.SaveChangesAsync();

        db.VeterinarianServices.AddRange(
            new VeterinarianService { VeterinarianId = vetA.Id, ServiceItemId = checkup.Id },
            new VeterinarianService { VeterinarianId = vetA.Id, ServiceItemId = surgery.Id },
            new VeterinarianService { VeterinarianId = vetB.Id, ServiceItemId = checkup.Id });

        db.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = vetA.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(17, 0),
            IsAvailable = true
        });
        await db.SaveChangesAsync();

        return (clinic, checkup, surgery, vetAUser, vetBUser, vetA, vetB, ahmet, selin, ahmetPet, selinPet);
    }
}
