using Anamnez.Web.Data;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Anamnez.Tests;

public sealed class DataModelTests
{
    [Fact]
    public async Task ApplicationDbContext_PersistsClinicVetPetVaccinationAndAppointmentGraph()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var owner = new ApplicationUser
        {
            UserName = "uye@ornek.com",
            Email = "uye@ornek.com",
            FullName = "Ahmet Demir"
        };
        db.Users.Add(owner);

        var clinic = new Clinic
        {
            Name = "Merkez Veteriner Polikliniği",
            Address = "Serdivan, Sakarya",
            Phone = "0264 555 0101",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0)
        };
        db.Clinics.Add(clinic);
        await db.SaveChangesAsync();

        var service = new ServiceItem
        {
            ClinicId = clinic.Id,
            Name = "Genel Muayene",
            Category = "Muayene",
            DurationMinutes = 30,
            Price = 750.50m
        };
        var vet = new Veterinarian
        {
            ClinicId = clinic.Id,
            FullName = "Elif Yılmaz",
            Title = "Uzm. Vet. Hekim",
            Specialties = "Küçük Hayvan, Dahiliye"
        };
        var pet = new Pet
        {
            OwnerId = owner.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2023, 4, 15),
            WeightKg = 4.20m
        };

        db.ServiceItems.Add(service);
        db.Veterinarians.Add(vet);
        db.Pets.Add(pet);
        await db.SaveChangesAsync();

        db.VeterinarianServices.Add(new VeterinarianService
        {
            VeterinarianId = vet.Id,
            ServiceItemId = service.Id
        });
        db.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = vet.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(17, 0)
        });
        db.VaccinationRecords.Add(new VaccinationRecord
        {
            PetId = pet.Id,
            VeterinarianId = vet.Id,
            VaccineName = "Kuduz Aşısı",
            AdministeredDate = new DateOnly(2026, 1, 10),
            NextDueDate = new DateOnly(2027, 1, 10)
        });

        var appointment = new Appointment
        {
            ClinicId = clinic.Id,
            PetId = pet.Id,
            VeterinarianId = vet.Id,
            ServiceItemId = service.Id,
            StartAt = new DateTime(2026, 12, 14, 10, 0, 0),
            EndAt = new DateTime(2026, 12, 14, 10, 30, 0),
            DurationMinutes = 30,
            Price = 750.50m,
            Status = AppointmentStatus.Pending
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        appointment.Status = AppointmentStatus.Approved;
        await db.SaveChangesAsync();

        var loaded = await db.Appointments
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem)
            .SingleAsync(a => a.Id == appointment.Id);

        Assert.Equal("Pamuk", loaded.Pet!.Name);
        Assert.Equal("Elif Yılmaz", loaded.Veterinarian!.FullName);
        Assert.Equal(750.50m, loaded.Price);
        Assert.Equal(AppointmentStatus.Approved, loaded.Status);
        Assert.NotNull(loaded.UpdatedAtUtc);
    }

    [Fact]
    public async Task VetAvailability_DuplicateDayForSameVeterinarian_ThrowsDbUpdateException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var clinic = new Clinic
        {
            Name = "Adapazarı Klinik",
            Address = "Adapazarı, Sakarya",
            Phone = "0264 555 0202"
        };
        db.Clinics.Add(clinic);
        await db.SaveChangesAsync();

        var vet = new Veterinarian
        {
            ClinicId = clinic.Id,
            FullName = "Burak Kaya",
            Specialties = "Cerrahi"
        };
        db.Veterinarians.Add(vet);
        await db.SaveChangesAsync();

        db.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = vet.Id,
            DayOfWeek = DayOfWeek.Tuesday
        });
        await db.SaveChangesAsync();

        db.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = vet.Id,
            DayOfWeek = DayOfWeek.Tuesday
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
