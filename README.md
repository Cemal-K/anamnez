# Anamnez - Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası:** B241210047
- **Adı Soyadı:** Cemal Koparan
- **Ders Grubu:** 1. Öğretim B Grubu
- **GitHub Bağlantısı:** https://github.com/Cemal-K/anamnez

---

## 1. Genel Bakış ve Mimari

Sakarya Üniversitesi Web Programlama dersi projesi olarak geliştirilen **Anamnez**; birden fazla veteriner kliniğinin sunduğu hizmetleri, hekim uzmanlık ve haftalık çalışma saatlerini, evcil hayvanların aşı takvimlerini ve hasta randevu süreçlerini yöneten bütünleşik bir web uygulamasıdır.

İş kuralları (`Services/` katmanı) tek bir merkezde toplanmıştır. Böylece Razor MVC ekranları, LINQ filtreli REST API uçları (`/api/v1/...`) ve yapay zeka asistanlarının bağlandığı MCP sunucusu (`/mcp`) birebir aynı randevu çakışma hesabı, süre doğrulaması ve sahiplik (IDOR) kurallarını çalıştırır.

### Kullanılan Teknolojiler

- **Çatı ve Dil:** ASP.NET Core MVC (.NET 10 LTS), C#
- **Veri Katmanı:** Entity Framework Core 10 (Code First, Migration), SQLite, LINQ
- **Kimlik ve Yetkilendirme:** ASP.NET Core Identity (`Admin`, `Veteriner`, `Uye` rolleri, lockout koruması, kullanıcı/IP bazlı `RateLimiter`) ve `SHA-256` özetli kişisel MCP `Bearer` anahtar doğrulaması
- **Yapay Zeka Protokolü:** `ModelContextProtocol.AspNetCore` (v2.4.1, Streamable HTTP)
- **Ön Yüz:** HTML5, CSS3, Bootstrap 5.3 (site geneli Açık/Koyu tema), JavaScript, jQuery ve Türkçe ondalık destekli jQuery Unobtrusive Validation
- **Güvenlik ve Test:** Strict CSP (`unsafe-inline`'sız `script-src`), xUnit ve `WebApplicationFactory` HTTP/MCP entegrasyon testleri (`tests/Anamnez.Tests`, 19 test)

---

## 2. Kurulum ve Çalıştırma

Depoda herhangi bir veritabanı parolası veya gizli API anahtarı tutulmaz. Uygulama ilk kez çalıştırıldığında EF Core Migration tablolarını otomatik oluşturur ve `DbSeeder` ile örnek klinikleri, hekimleri, hizmetleri ve kullanıcıları yükler.

```bash
dotnet restore Anamnez.sln
dotnet build Anamnez.sln --configuration Release
dotnet test Anamnez.sln --configuration Release
dotnet run --project src/Anamnez.Web/Anamnez.Web.csproj
```

Tarayıcıdan `http://localhost:5140` adresine giderek sistemi kullanabilirsiniz.

### Hazır Demo Hesapları

| Rol | E-posta Adresi | Şifre | Yetki Kapsamı |
| :--- | :--- | :--- | :--- |
| **Admin** | `b241210047@sakarya.edu.tr` | `sau` | Klinik, hizmet, veteriner, aşı, randevu CRUD ve ciro raporları |
| **Veteriner** | `elif.yilmaz@anamnez.local` | `vet123` | Kendisine atanan randevuları onaylama/reddetme ve muayene notu girme |
| **Veteriner** | `burak.kaya@anamnez.local` | `vet123` | Cerrahi ve diş sağlığı randevu yönetimi |
| **Üye (Hayvan Sahibi)** | `ahmet.demir@ornek.com` | `uye123` | `Pamuk` ve `Cesur` aşı karnesi, randevu alma ve kişisel MCP anahtarı |
| **Üye (Hayvan Sahibi)** | `selin.koc@ornek.com` | `uye123` | `Maviş` kaydı (üyeler arası IDOR erişim engeli testi için) |

---

## 3. Veritabanı Modeli (ER Diyagramı)

Veritabanı şeması Code First yaklaşımıyla modellenmiş; para birimi alanlarında `decimal(10,2)`, yabancı anahtarlarda açık indeksler ve finansal/klinik geçmişi koruyan `DeleteBehavior.Restrict` kuralları uygulanmıştır.

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahiptir (OwnerId)"
    ApplicationUser ||--o| Veterinarian : "hekim hesabi (UserId)"
    Clinic ||--o{ ServiceItem : "sunar"
    Clinic ||--o{ Veterinarian : "gorevlendirir"
    Clinic ||--o{ Appointment : "ev sahipligi yapar"
    Veterinarian ||--o{ VetAvailability : "calisma saatleri"
    Veterinarian ||--o{ VeterinarianService : "uzmanlik hizmeti"
    ServiceItem ||--o{ VeterinarianService : "verilebilir"
    Pet ||--o{ VaccinationRecord : "asi gecmisi"
    Veterinarian ||--o{ VaccinationRecord : "uygulayan hekim"
    Pet ||--o{ Appointment : "randevu alir"
    Veterinarian ||--o{ Appointment : "muayene eder"
    ServiceItem ||--o{ Appointment : "islem turu"

    ApplicationUser {
        string Id PK
        string FullName
        string Email
        string McpTokenHash "Unique SHA-256"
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

---

## 4. Ekran Görüntüleri

### Ana Sayfa ve Aktif Klinikler
![Ana Sayfa](docs/screenshots/01-anasayfa.png)

### Admin Yönetim Paneli ve Ciro Özeti
![Admin Yönetim Paneli](docs/screenshots/02-admin-panel.png)

### Veteriner Hekim Uzmanlık, Hizmet ve Haftalık Müsaitlik Tanımı
![Hekim Müsaitlik Tanımı](docs/screenshots/03-hekim-musaitlik.png)

### Evcil Hayvan (`Pamuk`) Aşı Takvimi ve Muayene Karnesi
![Pamuk Aşı Karnesi](docs/screenshots/04-pamuk-asi-karnesi.png)

### Süre ve Çakışma Hesaplı Canlı Randevu Saat Seçici
![Canlı Randevu Saat Seçici](docs/screenshots/05-randevu-slot-secici.png)

### Veteriner Hekim Randevu Onay ve Muayene Notu Paneli
![Veteriner Hekim Paneli](docs/screenshots/07-veteriner-paneli.png)

---

## 5. REST API Uçları ve Örnek İstek / Cevap

API katmanı doğrudan veritabanı varlıklarını (`Entity`) döndürmez; tüm çıktılar DTO kayıtlarına (`VeterinarianDirectoryDto`, `AvailableVetSlotsDto`, `PetVaccinationScheduleDto`, `ServiceRevenueReportItemDto`) dönüştürülür ve hatalarda RFC 9457 `ProblemDetails` (`400`, `401`, `403`, `404`, `409`) kullanılır.

| Metot ve Uç | Yetki | LINQ İşlevi ve Durum Kodları |
| :--- | :--- | :--- |
| `GET /api/v1/veterinarians?clinicId=&serviceId=&specialty=` | Herkese Açık | Klinik, hizmet veya uzmanlık alanına göre aktif hekimleri filtreler (`200`) |
| `GET /api/v1/appointments/available-slots?serviceId=1&date=2026-12-15` | Herkese Açık | Hizmet süresini ve mevcut randevuları hesaba katarak boş saatleri listeler (`200`, `400`, `404`) |
| `GET /api/v1/pets/{petId}/vaccinations?upcomingOnly=false` | Üye / Hekim / Admin | Hayvanın geçmiş ve yaklaşan aşılarını döndürür; IDOR kontrolü uygular (`200`, `401`, `403`, `404`) |
| `GET /api/v1/reports/service-revenue?clinicId=&fromDate=&toDate=` | Admin | Hizmet türüne göre randevu adedi ve tamamlanan ciro raporu üretir (`200`, `401`, `403`) |
| `POST /api/v1/appointments` | Üye / Admin | Çakışma kontrolü yaparak `Bekliyor` durumunda yeni randevu açar (`201`, `400`, `403`, `409`) |

### Örnek İstek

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

---

## 6. Yapay Zeka Entegrasyonu - MCP Sunucusu (`/mcp`)

Uygulama, resmî `ModelContextProtocol.AspNetCore` paketiyle `/mcp` adresinde yetkilendirilmiş bir MCP sunucusu barındırır. Her üye kendi profil ekranından tek tıkla `anm_...` biçiminde kişisel bir `Bearer` anahtarı üretir; veritabanında bu anahtarın yalnızca `SHA-256` özeti saklanır. Anahtar olmadan yapılan tüm `/mcp` çağrıları `HTTP 401 Unauthorized` ile reddedilir.

### Sunulan MCP Araçları

1. **`hayvanlarim_ve_ozet()`**: Oturum sahibi üyenin kayıtlı evcil hayvanlarını, son muayene notlarını ve aktif `hizmetId` / `veterinerId` listesini döner.
2. **`uygun_saatler(hizmetId, tarih)`**: Seçilen tarihte ilgili hizmeti verebilen hekimlerin çakışmasız boş randevu saatlerini listeler.
3. **`asi_takvimi(hayvanAdi)`**: Yalnızca oturum sahibi üyeye ait olan hayvanın (örneğin `"Pamuk"`) geçmiş aşılarını ve kalan gün hesabıyla yaklaşan doz tarihlerini döner.
4. **`randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat, not)`** *(Veri Yazan Araç)*: `AppointmentService` üzerinden `"Bekliyor"` durumunda yeni randevu oluşturur; hekim mesaisi dışında veya mevcut bir randevu ile süre çakışması varsa açık Türkçe nedenini döner.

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
