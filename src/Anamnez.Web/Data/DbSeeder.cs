using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.Services.Implementations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Data;

public static class DbSeeder
{
    public const string DefaultAdminEmail = "b241210047@sakarya.edu.tr";
    public const string DefaultAdminPassword = "sau";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await db.Database.MigrateAsync(cancellationToken);

        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        var admin = await EnsureUserAsync(
            userManager,
            DefaultAdminEmail,
            DefaultAdminPassword,
            "Cemal Koparan",
            RoleNames.Admin);

        var vetUser1 = await EnsureUserAsync(
            userManager,
            "elif.yilmaz@anamnez.local",
            "vet123",
            "Uzm. Vet. Hekim Elif Yılmaz",
            RoleNames.Veterinarian);

        var vetUser2 = await EnsureUserAsync(
            userManager,
            "burak.kaya@anamnez.local",
            "vet123",
            "Op. Vet. Hekim Burak Kaya",
            RoleNames.Veterinarian);

        var vetUser3 = await EnsureUserAsync(
            userManager,
            "zeynep.arslan@anamnez.local",
            "vet123",
            "Vet. Hekim Zeynep Arslan",
            RoleNames.Veterinarian);

        var member1 = await EnsureUserAsync(
            userManager,
            "ahmet.demir@ornek.com",
            "uye123",
            "Ahmet Demir",
            RoleNames.Member);

        var member2 = await EnsureUserAsync(
            userManager,
            "selin.koc@ornek.com",
            "uye123",
            "Selin Koç",
            RoleNames.Member);

        if (await db.Clinics.AnyAsync(cancellationToken))
        {
            return;
        }

        var clinicMerkez = new Clinic
        {
            Name = "Serdivan Merkez Veteriner Polikliniği",
            Address = "Kemalpaşa Mah. Üniversite Cad. No:42 Serdivan / Sakarya",
            Phone = "0264 211 40 10",
            Description = "Küçük hayvan dahiliye, aşılama, cerrahi ve diş sağlığı merkezi.",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0),
            IsActive = true
        };

        var clinicAdapazari = new Clinic
        {
            Name = "Adapazarı Egzotik ve Küçük Hayvan Kliniği",
            Address = "Cumhuriyet Mah. Çark Cad. No:118 Adapazarı / Sakarya",
            Phone = "0264 274 85 20",
            Description = "Kedi, köpek, kanatlı ve egzotik hayvan muayene ve dermatoloji kliniği.",
            OpeningTime = new TimeOnly(9, 30),
            ClosingTime = new TimeOnly(17, 30),
            IsActive = true
        };

        db.Clinics.AddRange(clinicMerkez, clinicAdapazari);
        await db.SaveChangesAsync(cancellationToken);

        var svcMuayene = new ServiceItem
        {
            ClinicId = clinicMerkez.Id,
            Name = "Genel Klinik Muayene",
            Category = "Muayene",
            Description = "Fiziksel kontrol, ateş, kalp-akciğer oskültasyonu ve kilo takibi.",
            DurationMinutes = 30,
            Price = 750m
        };
        var svcKarmaAsi = new ServiceItem
        {
            ClinicId = clinicMerkez.Id,
            Name = "Karma Aşı Uygulaması",
            Category = "Aşı",
            Description = "Ön muayene kontrolü ve yıllık karma aşı dozu uygulaması.",
            DurationMinutes = 30,
            Price = 950m
        };
        var svcKuduzAsi = new ServiceItem
        {
            ClinicId = clinicMerkez.Id,
            Name = "Kuduz Aşısı",
            Category = "Aşı",
            Description = "Yasal zorunlu yıllık kuduz aşısı ve karne kaydı.",
            DurationMinutes = 20,
            Price = 650m
        };
        var svcKisirlastirma = new ServiceItem
        {
            ClinicId = clinicMerkez.Id,
            Name = "Kısırlaştırma Operasyonu",
            Category = "Cerrahi",
            Description = "Anestezi öncesi kontrol ve steril cerrahi kısırlaştırma işlemi.",
            DurationMinutes = 90,
            Price = 4500m
        };
        var svcDisTemizligi = new ServiceItem
        {
            ClinicId = clinicMerkez.Id,
            Name = "Diş Taşı Temizliği ve Bakım",
            Category = "Bakım",
            Description = "Ultrasonik detertraj ve ağız hijyeni bakımı.",
            DurationMinutes = 45,
            Price = 1800m
        };
        var svcEgzotik = new ServiceItem
        {
            ClinicId = clinicAdapazari.Id,
            Name = "Egzotik ve Kanatlı Muayenesi",
            Category = "Muayene",
            Description = "Kuş, tavşan ve kemirgen türlerine özel klinik muayene.",
            DurationMinutes = 40,
            Price = 1100m
        };
        var svcDermatoloji = new ServiceItem
        {
            ClinicId = clinicAdapazari.Id,
            Name = "Dermatolojik Deri ve Tüy Muayenesi",
            Category = "Muayene",
            Description = "Mantar, parazit ve alerji kaynaklı deri sorunlarının analizi.",
            DurationMinutes = 30,
            Price = 900m
        };

        db.ServiceItems.AddRange(
            svcMuayene,
            svcKarmaAsi,
            svcKuduzAsi,
            svcKisirlastirma,
            svcDisTemizligi,
            svcEgzotik,
            svcDermatoloji);
        await db.SaveChangesAsync(cancellationToken);

        var vetElif = new Veterinarian
        {
            ClinicId = clinicMerkez.Id,
            UserId = vetUser1.Id,
            FullName = "Elif Yılmaz",
            Title = "Uzm. Vet. Hekim",
            Specialties = "Küçük Hayvan, Dahiliye, Koruyucu Hekimlik",
            Phone = "0532 410 11 22",
            Biography = "Kedi ve köpek iç hastalıkları ile koruyucu aşı takvimleri alanında 8 yıllık deneyim."
        };
        var vetBurak = new Veterinarian
        {
            ClinicId = clinicMerkez.Id,
            UserId = vetUser2.Id,
            FullName = "Burak Kaya",
            Title = "Op. Vet. Hekim",
            Specialties = "Cerrahi, Ortopedi, Diş Sağlığı",
            Phone = "0532 410 33 44",
            Biography = "Yumuşak doku cerrahisi, kısırlaştırma ve veteriner diş hekimliği uzmanı."
        };
        var vetZeynep = new Veterinarian
        {
            ClinicId = clinicAdapazari.Id,
            UserId = vetUser3.Id,
            FullName = "Zeynep Arslan",
            Title = "Vet. Hekim",
            Specialties = "Egzotik Hayvan, Dermatoloji",
            Phone = "0532 410 55 66",
            Biography = "Kanatlı, tavşan ve dermatolojik vakalar üzerine çalışmaktadır."
        };

        db.Veterinarians.AddRange(vetElif, vetBurak, vetZeynep);
        await db.SaveChangesAsync(cancellationToken);

        db.VeterinarianServices.AddRange(
            new VeterinarianService { VeterinarianId = vetElif.Id, ServiceItemId = svcMuayene.Id },
            new VeterinarianService { VeterinarianId = vetElif.Id, ServiceItemId = svcKarmaAsi.Id },
            new VeterinarianService { VeterinarianId = vetElif.Id, ServiceItemId = svcKuduzAsi.Id },
            new VeterinarianService { VeterinarianId = vetBurak.Id, ServiceItemId = svcMuayene.Id },
            new VeterinarianService { VeterinarianId = vetBurak.Id, ServiceItemId = svcKisirlastirma.Id },
            new VeterinarianService { VeterinarianId = vetBurak.Id, ServiceItemId = svcDisTemizligi.Id },
            new VeterinarianService { VeterinarianId = vetZeynep.Id, ServiceItemId = svcEgzotik.Id },
            new VeterinarianService { VeterinarianId = vetZeynep.Id, ServiceItemId = svcDermatoloji.Id });

        var weekdays = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday
        };

        foreach (var day in weekdays)
        {
            db.VetAvailabilities.AddRange(
                new VetAvailability
                {
                    VeterinarianId = vetElif.Id,
                    DayOfWeek = day,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 30),
                    IsAvailable = true
                },
                new VetAvailability
                {
                    VeterinarianId = vetBurak.Id,
                    DayOfWeek = day,
                    StartTime = new TimeOnly(10, 0),
                    EndTime = new TimeOnly(18, 0),
                    IsAvailable = day != DayOfWeek.Saturday
                },
                new VetAvailability
                {
                    VeterinarianId = vetZeynep.Id,
                    DayOfWeek = day,
                    StartTime = new TimeOnly(9, 30),
                    EndTime = new TimeOnly(17, 0),
                    IsAvailable = true
                });
        }

        var petPamuk = new Pet
        {
            OwnerId = member1.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "Van Kedisi Melezi",
            BirthDate = new DateOnly(2023, 5, 12),
            WeightKg = 4.30m,
            Notes = "Klinik taşıma çantasında sakin, tavuklu ödül mamasına duyarlı değil."
        };
        var petCesur = new Pet
        {
            OwnerId = member1.Id,
            Name = "Cesur",
            Species = "Köpek",
            Breed = "Golden Retriever",
            BirthDate = new DateOnly(2021, 9, 20),
            WeightKg = 28.40m,
            Notes = "Yıllık diş kontrolü düzenli yapılıyor."
        };
        var petMavis = new Pet
        {
            OwnerId = member2.Id,
            Name = "Maviş",
            Species = "Kuş",
            Breed = "Muhabbet Kuşu",
            BirthDate = new DateOnly(2025, 2, 10),
            WeightKg = 0.05m,
            Notes = "Tüy dökümü döneminde vitamin desteği alıyor."
        };

        db.Pets.AddRange(petPamuk, petCesur, petMavis);
        await db.SaveChangesAsync(cancellationToken);

        var today = new SystemDateTimeProvider().TodayLocal;
        db.VaccinationRecords.AddRange(
            new VaccinationRecord
            {
                PetId = petPamuk.Id,
                VeterinarianId = vetElif.Id,
                VaccineName = "Kuduz Aşısı",
                AdministeredDate = today.AddMonths(-11).AddDays(-20),
                NextDueDate = today.AddDays(9),
                BatchNumber = "RAB-2026-09",
                Notes = "Yıllık tekrar dozu yaklaşıyor."
            },
            new VaccinationRecord
            {
                PetId = petPamuk.Id,
                VeterinarianId = vetElif.Id,
                VaccineName = "Üçlü Karma Aşı (FVRCP)",
                AdministeredDate = today.AddMonths(-8),
                NextDueDate = today.AddMonths(4),
                BatchNumber = "FVR-2026-44",
                Notes = "Aşı sonrası herhangi bir reaksiyon gözlenmedi."
            },
            new VaccinationRecord
            {
                PetId = petCesur.Id,
                VeterinarianId = vetElif.Id,
                VaccineName = "Bronşin Aşısı",
                AdministeredDate = today.AddYears(-1).AddDays(-5),
                NextDueDate = today.AddDays(-5),
                BatchNumber = "BRN-2025-81",
                Notes = "Hatırlatma dozu gecikti, sahibine bilgi verildi."
            });

        var basePastDay = today.AddDays(-7).ToDateTime(new TimeOnly(11, 0));
        var nextWorkDay = NextWeekday(today.AddDays(2));

        db.Appointments.AddRange(
            new Appointment
            {
                ClinicId = clinicMerkez.Id,
                PetId = petPamuk.Id,
                VeterinarianId = vetElif.Id,
                ServiceItemId = svcMuayene.Id,
                StartAt = basePastDay,
                EndAt = basePastDay.AddMinutes(svcMuayene.DurationMinutes),
                DurationMinutes = svcMuayene.DurationMinutes,
                Price = svcMuayene.Price,
                Status = AppointmentStatus.Completed,
                OwnerNote = "Mevsim geçişi genel sağlık kontrolü.",
                ExaminationNote = "Genel durum çok iyi, vücut sıcaklığı 38.4 C, kilo 4.30 kg. Kuduz aşısı tekrar tarihi hatırlatıldı."
            },
            new Appointment
            {
                ClinicId = clinicMerkez.Id,
                PetId = petCesur.Id,
                VeterinarianId = vetBurak.Id,
                ServiceItemId = svcDisTemizligi.Id,
                StartAt = nextWorkDay.ToDateTime(new TimeOnly(14, 0)),
                EndAt = nextWorkDay.ToDateTime(new TimeOnly(14, 45)),
                DurationMinutes = svcDisTemizligi.DurationMinutes,
                Price = svcDisTemizligi.Price,
                Status = AppointmentStatus.Approved,
                OwnerNote = "Arka azı dişlerinde tartar birikimi var.",
                DecisionReason = "İşlem öncesi 8 saat açlık uygulanması rica olunur."
            },
            new Appointment
            {
                ClinicId = clinicMerkez.Id,
                PetId = petPamuk.Id,
                VeterinarianId = vetElif.Id,
                ServiceItemId = svcKuduzAsi.Id,
                StartAt = nextWorkDay.ToDateTime(new TimeOnly(10, 30)),
                EndAt = nextWorkDay.ToDateTime(new TimeOnly(10, 50)),
                DurationMinutes = svcKuduzAsi.DurationMinutes,
                Price = svcKuduzAsi.Price,
                Status = AppointmentStatus.Pending,
                OwnerNote = "Yaklaşan yıllık kuduz aşısı randevusu."
            });

        await db.SaveChangesAsync(cancellationToken);
        _ = admin;
    }

    private static DateOnly NextWeekday(DateOnly candidate)
    {
        while (candidate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            candidate = candidate.AddDays(1);
        }

        return candidate;
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seed kullanıcısı oluşturulamadı ({email}): {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
