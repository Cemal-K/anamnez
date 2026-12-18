using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await db.Database.MigrateAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                Check(await roleManager.CreateAsync(new IdentityRole(roleName)));
        }

        await EnsureUserAsync(userManager, "b241210047@sakarya.edu.tr", "sau",
            "Cemal Koparan", RoleNames.Admin);
        var vetUser1 = await EnsureUserAsync(userManager, "nehir.tunali@anamnez.local", "vet123",
            "Uzm. Vet. Hekim Nehir Tunalı", RoleNames.Veterinarian);
        var vetUser2 = await EnsureUserAsync(userManager, "burak.kaya@anamnez.local", "vet123",
            "Op. Vet. Hekim Burak Kaya", RoleNames.Veterinarian);
        var vetUser3 = await EnsureUserAsync(userManager, "zeynep.arslan@anamnez.local", "vet123",
            "Vet. Hekim Zeynep Arslan", RoleNames.Veterinarian);
        var member1 = await EnsureUserAsync(userManager, "kerem.sarigul@ornek.com", "uye123",
            "Kerem Sarıgül", RoleNames.Member);
        var member2 = await EnsureUserAsync(userManager, "selin.koc@ornek.com", "uye123",
            "Selin Koç", RoleNames.Member);

        if (await db.Clinics.AnyAsync(cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var clinicMerkez = new Clinic
        {
            Name = "Serdivan Merkez Veteriner Polikliniği",
            Address = "Kemalpaşa Mah. Üniversite Cad. No:42 Serdivan / Sakarya", Phone = "0264 211 40 10",
            Description = "Küçük hayvan dahiliye, aşılama, cerrahi ve diş sağlığı merkezi.",
            OpeningTime = new TimeOnly(9, 0), ClosingTime = new TimeOnly(18, 0)
        };

        var clinicAdapazari = new Clinic
        {
            Name = "Adapazarı Egzotik ve Küçük Hayvan Kliniği",
            Address = "Cumhuriyet Mah. Çark Cad. No:118 Adapazarı / Sakarya", Phone = "0264 274 85 20",
            Description = "Kedi, köpek, kanatlı ve egzotik hayvan muayene ve dermatoloji kliniği.",
            OpeningTime = new TimeOnly(9, 30), ClosingTime = new TimeOnly(17, 30)
        };

        ServiceItem AddService(Clinic clinic, string name, string category, int minutes, decimal price, string description)
        {
            var service = new ServiceItem
            {
                Clinic = clinic, Name = name, Category = category, Description = description,
                DurationMinutes = minutes, Price = price
            };
            db.ServiceItems.Add(service);
            return service;
        }

        var svcMuayene = AddService(clinicMerkez, "Genel Klinik Muayene", "Muayene", 30, 750m,
            "Fiziksel kontrol, ateş, kalp-akciğer oskültasyonu ve kilo takibi.");
        var svcKarmaAsi = AddService(clinicMerkez, "Karma Aşı Uygulaması", "Aşı", 30, 950m,
            "Ön muayene kontrolü ve yıllık karma aşı dozu uygulaması.");
        var svcKuduzAsi = AddService(clinicMerkez, "Kuduz Aşısı", "Aşı", 20, 650m,
            "Yasal zorunlu yıllık kuduz aşısı ve karne kaydı.");
        var svcKisirlastirma = AddService(clinicMerkez, "Kısırlaştırma Operasyonu", "Cerrahi", 90, 4500m,
            "Anestezi öncesi kontrol ve steril cerrahi kısırlaştırma işlemi.");
        var svcDisTemizligi = AddService(clinicMerkez, "Diş Taşı Temizliği ve Bakım", "Bakım", 45, 1800m,
            "Ultrasonik detertraj ve ağız hijyeni bakımı.");
        var svcEgzotik = AddService(clinicAdapazari, "Egzotik ve Kanatlı Muayenesi", "Muayene", 40, 1100m,
            "Kuş, tavşan ve kemirgen türlerine özel klinik muayene.");
        var svcDermatoloji = AddService(clinicAdapazari, "Dermatolojik Deri ve Tüy Muayenesi", "Muayene", 30, 900m,
            "Mantar, parazit ve alerji kaynaklı deri sorunlarının analizi.");

        var vetNehir = new Veterinarian
        {
            Clinic = clinicMerkez, UserId = vetUser1.Id,
            FullName = "Nehir Tunalı", Title = "Uzm. Vet. Hekim",
            Specialties = "Küçük Hayvan, Dahiliye, Koruyucu Hekimlik", Phone = "0532 410 11 22",
            Biography = "Kedi ve köpek iç hastalıkları ile koruyucu aşı takvimleri alanında 8 yıllık deneyim."
        };
        var vetBurak = new Veterinarian
        {
            Clinic = clinicMerkez, UserId = vetUser2.Id,
            FullName = "Burak Kaya", Title = "Op. Vet. Hekim",
            Specialties = "Cerrahi, Ortopedi, Diş Sağlığı", Phone = "0532 410 33 44",
            Biography = "Yumuşak doku cerrahisi, kısırlaştırma ve veteriner diş hekimliği uzmanı."
        };
        var vetZeynep = new Veterinarian
        {
            Clinic = clinicAdapazari, UserId = vetUser3.Id,
            FullName = "Zeynep Arslan", Title = "Vet. Hekim",
            Specialties = "Egzotik Hayvan, Dermatoloji", Phone = "0532 410 55 66",
            Biography = "Kanatlı, tavşan ve dermatolojik vakalar üzerine çalışmaktadır."
        };

        void AddVet(Veterinarian vet, TimeOnly start, TimeOnly end, bool saturday, params ServiceItem[] services)
        {
            foreach (var service in services)
                vet.VeterinarianServices.Add(new VeterinarianService { ServiceItem = service });
            for (var day = DayOfWeek.Monday; day <= DayOfWeek.Saturday; day++)
            {
                vet.Availabilities.Add(new VetAvailability
                {
                    DayOfWeek = day, StartTime = start, EndTime = end,
                    IsAvailable = day != DayOfWeek.Saturday || saturday
                });
            }
            db.Veterinarians.Add(vet);
        }

        AddVet(vetNehir, new(9, 0), new(17, 30), true, svcMuayene, svcKarmaAsi, svcKuduzAsi);
        AddVet(vetBurak, new(10, 0), new(18, 0), false, svcMuayene, svcKisirlastirma, svcDisTemizligi);
        AddVet(vetZeynep, new(9, 30), new(17, 0), true, svcEgzotik, svcDermatoloji);

        var petPamuk = new Pet
        {
            OwnerId = member1.Id, Name = "Pamuk", Species = "Kedi", Breed = "Van Kedisi Melezi",
            BirthDate = new DateOnly(2023, 5, 12), WeightKg = 4.30m,
            Notes = "Klinik taşıma çantasında sakin, tavuklu ödül mamasına duyarlı değil."
        };
        var petCesur = new Pet
        {
            OwnerId = member1.Id, Name = "Cesur", Species = "Köpek", Breed = "Golden Retriever",
            BirthDate = new DateOnly(2021, 9, 20), WeightKg = 28.40m,
            Notes = "Yıllık diş kontrolü düzenli yapılıyor."
        };
        var petMavis = new Pet
        {
            OwnerId = member2.Id, Name = "Maviş", Species = "Kuş", Breed = "Muhabbet Kuşu",
            BirthDate = new DateOnly(2025, 2, 10), WeightKg = 0.05m,
            Notes = "Tüy dökümü döneminde vitamin desteği alıyor."
        };

        db.Pets.AddRange(petPamuk, petCesur, petMavis);
        var today = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().TodayLocal;
        void AddVaccine(Pet pet, string name, DateOnly applied, DateOnly due, string batch, string notes)
        {
            db.VaccinationRecords.Add(new VaccinationRecord
            {
                Pet = pet, Veterinarian = vetNehir, VaccineName = name, AdministeredDate = applied,
                NextDueDate = due, BatchNumber = batch, Notes = notes
            });
        }

        AddVaccine(petPamuk, "Kuduz Aşısı", today.AddMonths(-11).AddDays(-20), today.AddDays(9),
            "RAB-2026-09", "Yıllık tekrar dozu yaklaşıyor.");
        AddVaccine(petPamuk, "Üçlü Karma Aşı (FVRCP)", today.AddMonths(-8), today.AddMonths(4),
            "FVR-2026-44", "Aşı sonrası herhangi bir reaksiyon gözlenmedi.");
        AddVaccine(petCesur, "Bronşin Aşısı", today.AddYears(-1).AddDays(-5), today.AddDays(-5),
            "BRN-2025-81", "Hatırlatma dozu gecikti, sahibine bilgi verildi.");

        void AddAppointment(Pet pet, Veterinarian vet, ServiceItem service, DateTime start, AppointmentStatus status,
            string note, string? exam = null, string? reason = null)
        {
            db.Appointments.Add(new Appointment
            {
                Clinic = service.Clinic, Pet = pet, Veterinarian = vet, ServiceItem = service,
                StartAt = start, EndAt = start.AddMinutes(service.DurationMinutes), DurationMinutes = service.DurationMinutes,
                Price = service.Price, Status = status, OwnerNote = note, ExaminationNote = exam, DecisionReason = reason
            });
        }

        var next = today.AddDays(2);
        while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) next = next.AddDays(1);
        AddAppointment(petPamuk, vetNehir, svcMuayene, today.AddDays(-7).ToDateTime(new(11, 0)),
            AppointmentStatus.Completed, "Mevsim geçişi genel sağlık kontrolü.",
            exam: "Genel durum çok iyi, vücut sıcaklığı 38,4 °C, kilo 4,30 kg. Kuduz aşısı tekrar tarihi hatırlatıldı.");
        AddAppointment(petCesur, vetBurak, svcDisTemizligi, next.ToDateTime(new(14, 0)),
            AppointmentStatus.Approved, "Arka azı dişlerinde tartar birikimi var.", reason: "İşlem öncesi 8 saat aç kalmalı.");
        AddAppointment(petPamuk, vetNehir, svcKuduzAsi, next.ToDateTime(new(10, 30)),
            AppointmentStatus.Pending, "Yaklaşan yıllık kuduz aşısı randevusu.");

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> userManager,
        string email, string password, string fullName, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
            Check(await userManager.CreateAsync(user, password));
        }
        if (!await userManager.IsInRoleAsync(user, role))
            Check(await userManager.AddToRoleAsync(user, role));
        return user;
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Örnek hesap oluşturulamadı: " + string.Join(", ", result.Errors.Select(e => e.Code)));
    }
}
