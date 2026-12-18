# Anamnez - Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası:** B241210047
- **Adı Soyadı:** Cemal Koparan
- **Ders Grubu:** 1. Öğretim B Grubu
- **GitHub Bağlantısı:** https://github.com/Cemal-K/anamnez

## Genel bakış

Anamnez'i Sakarya Üniversitesi Web Programlama dersi için hazırladım. Üye, hayvanının aşı karnesini ve muayene notlarını görebilir. Randevu alırken önce hizmeti ve günü seçer. Sistem o hizmeti veren hekimleri ve boş saatleri gösterir. Yeni randevu **Bekliyor** durumundadır. Yönetici veya ilgili hekim randevuyu onaylar ya da reddeder. Hekim muayeneden sonra notunu ve varsa uyguladığı aşıyı kaydeder.

Örneğin 11.00'de başlayan 30 dakikalık muayene 11.30'da biter. Aynı hekim veya hayvan için 11.15'e ikinci randevu verilemez, 11.30'a verilebilir. `AppointmentService` bu kontrolü hem yeni kayıtta hem de saat değişikliğinde yapar. Kontrol ve kayıt aynı veritabanı işlemi içindedir.

Projede ASP.NET Core MVC, C#, EF Core, SQLite ve Identity kullandım. Razor ekranları, REST API ve MCP araçları aynı servisleri çağırır. `PetService`, üyenin yalnızca kendi hayvanlarına erişmesini sağlar. Hekimin karneyi açabilmesi için hayvanın kendisine atanmış, iptal edilmemiş ve reddedilmemiş bir randevusu olmalıdır.

## Kurulum

.NET 10 SDK kurulu olmalı. Terminali `anamnez` klasörünün bulunduğu üst klasörde açın. İlk komut sizi `Anamnez.sln` dosyasının bulunduğu proje klasörüne götürür. İkinci komutu bu klasörden çalıştırın:

```powershell
cd anamnez
dotnet run --project src/Anamnez.Web
```

PowerShell `C:\Windows\System32` gibi başka bir klasörde açıldıysa ve proje `C:\anamnez` konumundaysa ilk komut yerine `cd C:\anamnez` yazın.

Tarayıcıda `http://localhost:5140` adresini açın. İlk çalıştırmada EF Core tabloları oluşturur, `DbSeeder` örnek kayıtları ekler. SQLite dosyası `src/Anamnez.Web/anamnez.db` konumundadır.

### Demo hesapları

| Rol | Ad soyad | E-posta | Şifre |
| --- | --- | --- | --- |
| Admin | Cemal Koparan | `b241210047@sakarya.edu.tr` | `sau` |
| Veteriner | Uzm. Vet. Hekim Nehir Tunalı | `nehir.tunali@anamnez.local` | `vet123` |
| Veteriner | Burak Kaya | `burak.kaya@anamnez.local` | `vet123` |
| Veteriner | Zeynep Arslan | `zeynep.arslan@anamnez.local` | `vet123` |
| Üye | Kerem Sarıgül | `kerem.sarigul@ornek.com` | `uye123` |
| Üye | Selin Koç | `selin.koc@ornek.com` | `uye123` |

<details>
<summary>Kısa kullanım rehberi</summary>

Kerem'in hesabıyla giriş yapıp **Evcil Hayvanlarım** sayfasından Pamuk'un aşı karnesini açın. Cesur da aynı hesaba kayıtlıdır. Maviş ise Selin'e aittir. Pamuk için Nehir Tunalı'dan bir muayene randevusu alın. Çıkış yapıp Nehir'in hesabıyla girdiğinizde bu talebi hekim panelinden onaylayabilirsiniz. Yönetici panelinde klinikleri, hizmet sürelerini ve ücretleri, hekimlerin çalışma saatlerini, hayvanları, aşıları ve randevuları düzenleyebilirsiniz.

</details>

## Veritabanı ve ER diyagramı

Bir hekim birden çok hizmet verebilir. Aynı hizmeti birden çok hekim de verebildiği için bu ilişkiyi `VeterinarianService` tablosunda tuttum. Randevuda süre ve ücret ayrıca kayıtlıdır. Böylece hizmetin fiyatı değişse de geçmiş muayenenin ücreti değişmez.

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahiptir (OwnerId)"
    ApplicationUser |o--o| Veterinarian : "hekim hesabı (UserId)"
    Clinic ||--o{ ServiceItem : "sunar"
    Clinic ||--o{ Veterinarian : "görevlendirir"
    Clinic ||--o{ Appointment : "ev sahipliği yapar"
    Veterinarian ||--o{ VetAvailability : "çalışma saatleri"
    Veterinarian ||--o{ VeterinarianService : "uzmanlık hizmeti"
    ServiceItem ||--o{ VeterinarianService : "verilebilir"
    Pet ||--o{ VaccinationRecord : "aşı geçmişi"
    Veterinarian |o--o{ VaccinationRecord : "uygulayan hekim"
    Pet ||--o{ Appointment : "randevu alır"
    Veterinarian ||--o{ Appointment : "muayene eder"
    ServiceItem ||--o{ Appointment : "işlem türü"

    ApplicationUser {
        string Id PK
        string FullName
        string Email
        string McpTokenHash "Benzersiz SHA-256 özeti"
        string McpTokenHint
    }

    Clinic {
        int Id PK
        string Name
        string Address
        string Phone
        TimeOnly OpeningTime
        TimeOnly ClosingTime
        bool IsActive
    }

    ServiceItem {
        int Id PK
        int ClinicId FK
        string Name
        string Category
        int DurationMinutes
        decimal Price
        bool IsActive
    }

    Veterinarian {
        int Id PK
        int ClinicId FK
        string UserId FK
        string FullName
        string Title
        string Specialties
        bool IsActive
    }

    VetAvailability {
        int Id PK
        int VeterinarianId FK
        DayOfWeek DayOfWeek
        TimeOnly StartTime
        TimeOnly EndTime
        bool IsAvailable
    }

    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        DateOnly BirthDate
        decimal WeightKg
    }

    VaccinationRecord {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        DateOnly AdministeredDate
        DateOnly NextDueDate
        string BatchNumber
    }

    Appointment {
        int Id PK
        int ClinicId FK
        int PetId FK
        int VeterinarianId FK
        int ServiceItemId FK
        DateTime StartAt
        DateTime EndAt
        int DurationMinutes
        decimal Price
        AppointmentStatus Status
        string ExaminationNote
    }
```

## Ekran görüntüleri

### Ana Sayfa ve Aktif Klinikler
![Ana Sayfa](docs/screenshots/01-anasayfa.png)

### Yönetici paneli ve ciro özeti
![Admin Yönetim Paneli](docs/screenshots/02-admin-panel.png)

### Veteriner Hekim Uzmanlık, Hizmet ve Haftalık Müsaitlik Tanımı
![Hekim Müsaitlik Tanımı](docs/screenshots/03-hekim-musaitlik.png)

### Evcil Hayvan (`Pamuk`) Aşı Takvimi ve Muayene Karnesi
![Pamuk Aşı Karnesi](docs/screenshots/04-pamuk-asi-karnesi.png)

### Randevu için boş saat seçimi
![Canlı Randevu Saat Seçici](docs/screenshots/05-randevu-slot-secici.png)

### Veteriner Hekim Randevu Onay ve Muayene Notu Paneli
![Veteriner Hekim Paneli](docs/screenshots/07-veteriner-paneli.png)

## REST API

Adreslerin başına `/api/v1` gelir. Hekim ve boş saat sorguları herkese açıktır. Diğer isteklerde oturum bilgisi veya `Authorization: Bearer <anahtar>` gerekir. Sonuçlar LINQ ile filtrelenir ve DTO olarak döner.

| İstek | Sonuç |
| --- | --- |
| `GET /veterinarians` | `clinicId`, `serviceId` ve `specialty` ile hekim arama |
| `GET /appointments/available-slots?serviceId=1&date=2027-04-12` | Seçilen günün boş saatleri. İstenirse `veterinarianId` verilebilir. |
| `GET /pets/{petId}/vaccinations?upcomingOnly=false` | Hayvanın aşı karnesi |
| `GET /reports/service-revenue` | Yönetici için hizmet bazında ciro. Filtreler: `clinicId`, `fromDate`, `toDate` |
| `GET /appointments` | Üyenin kendi randevuları veya hekime atanan randevular |
| `GET /appointments/{id}` | Tek randevunun ayrıntıları |
| `POST /appointments` | `petId`, `serviceItemId`, `veterinarianId`, `startAt` ve isteğe bağlı `ownerNote` ile yeni randevu |

Yeni kayıt `201`, çakışma `409`, geçersiz istek `400`, eksik oturum veya anahtar `401`, yetkisiz erişim `403`, bulunamayan kayıt `404` döndürür.

### Örnek istek

```http
GET /api/v1/veterinarians?specialty=Cerrahi HTTP/1.1
Host: localhost:5140
Accept: application/json
```

### Örnek Cevap (`HTTP 200 OK`)

```json
{
  "success": true,
  "data": [
    {
      "id": 2,
      "fullName": "Burak Kaya",
      "title": "Op. Vet. Hekim",
      "specialties": "Cerrahi, Ortopedi, Diş Sağlığı",
      "clinicId": 1,
      "clinicName": "Serdivan Merkez Veteriner Polikliniği",
      "offeredServices": [
        "Diş Taşı Temizliği ve Bakım",
        "Genel Klinik Muayene",
        "Kısırlaştırma Operasyonu"
      ]
    }
  ],
  "message": null
}
```

## MCP araçları

Profil sayfasından kişisel bir anahtar üretin. `anm_` ile başlayan anahtarın tamamı yalnızca üretildiğinde gösterilir. Veritabanında doğrulama için SHA-256 özeti, ekranda tanımak için son dört karakteri ve oluşturma tarihi tutulur. Anahtarı aynı sayfadan iptal edebilirsiniz. Anahtarsız `/mcp` isteği `401` döner.

- `hayvanlarim_ve_ozet()` hayvanlarınızı, son beş randevunuzu ve hizmetlerle hekimlerin numaralarını listeler.
- `uygun_saatler(hizmetId, tarih)` seçilen günün boş saatlerini gösterir. Tarihi `YYYY-MM-DD` biçiminde yazın.
- `asi_takvimi(hayvanAdi, hayvanId?)` yapılan aşıları ve sonraki dozları gösterir. Aynı isimde iki hayvan varsa `hayvanId` ile seçim yapın.
- `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat, not?, hayvanId?)` gerçek bir randevu kaydeder. `tarihSaat` biçimi `YYYY-MM-DD HH:mm` olmalıdır.

Önce profil sayfasındaki konsolda **Araçları Listele** düğmesine basın. Ardından Kerem'in hesabıyla `asi_takvimi` aracını Pamuk için deneyin. Harici istemci örneklerinde `anm_<profil_sayfasindan_uretilen_anahtar>` yerine kendi anahtarınızın tamamını yazın. Anahtarı depoya eklemeyin.

### MCP Inspector, Claude Code ve VS Code Bağlantısı

**MCP Inspector** ile test etmek için:

```bash
npx @modelcontextprotocol/inspector
```

- **Transport Type:** `Streamable HTTP`
- **URL:** `http://localhost:5140/mcp`
- **Custom Header:** `Authorization: Bearer anm_<profil_sayfasindan_uretilen_anahtar>`

**Claude Code** üzerinden doğrudan bağlamak için:

```bash
claude mcp add --transport http anamnez http://localhost:5140/mcp --header "Authorization: Bearer anm_<profil_sayfasindan_uretilen_anahtar>"
```

**VS Code** (`.vscode/mcp.json`) üzerinden bağlamak için:

```json
{
  "servers": {
    "anamnez": {
      "type": "http",
      "url": "http://localhost:5140/mcp",
      "headers": {
        "Authorization": "Bearer anm_<profil_sayfasindan_uretilen_anahtar>"
      }
    }
  }
}
```

### MCP İstemcisinden Canlı `asi_takvimi("Pamuk")` Çağrısı

![MCP İstemci Çağrısı](docs/screenshots/06-mcp-istemci-cagrisi.png)
