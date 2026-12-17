using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Entities;

namespace Anamnez.Web.ViewModels;

public sealed class AdminDashboardViewModel
{
    public int ClinicCount { get; set; }
    public int ServiceCount { get; set; }
    public int VeterinarianCount { get; set; }
    public int PetCount { get; set; }
    public int PendingAppointmentCount { get; set; }
    public decimal CompletedRevenue { get; set; }
    public IReadOnlyList<Appointment> RecentAppointments { get; set; } = Array.Empty<Appointment>();
}

public sealed record AdminClinicListItemViewModel(
    int Id,
    string Name,
    string Address,
    string Phone,
    TimeOnly OpeningTime,
    TimeOnly ClosingTime,
    bool IsActive,
    int ServiceCount,
    int VeterinarianCount);

public sealed class AdminEditAppointmentViewModel
{
    public int Id { get; set; }

    public string PetDisplay { get; set; } = string.Empty;

    public string CurrentStatusLabel { get; set; } = string.Empty;

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    [Display(Name = "Hizmet")]
    public int ServiceItemId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly Date { get; set; }

    [Required(ErrorMessage = "Randevu saati zorunludur.")]
    [Display(Name = "Randevu Saati")]
    public TimeOnly Time { get; set; }

    [MaxLength(500)]
    [Display(Name = "Hasta Sahibi Notu")]
    public string? OwnerNote { get; set; }
}

public sealed class AvailabilityDayInput
{
    public DayOfWeek DayOfWeek { get; set; }

    public string DayLabel { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;

    public TimeOnly StartTime { get; set; } = new(9, 0);

    public TimeOnly EndTime { get; set; } = new(17, 0);
}

public sealed class VeterinarianFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Display(Name = "Görevli Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [MaxLength(120)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ünvan zorunludur.")]
    [MaxLength(80)]
    [Display(Name = "Ünvan")]
    public string Title { get; set; } = "Vet. Hekim";

    [Required(ErrorMessage = "Uzmanlık alanları zorunludur.")]
    [MaxLength(250)]
    [Display(Name = "Uzmanlık Alanları (virgülle ayırın)")]
    public string Specialties { get; set; } = string.Empty;

    [MaxLength(30)]
    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [MaxLength(600)]
    [Display(Name = "Özgeçmiş / Not")]
    public string? Biography { get; set; }

    [Display(Name = "Aktif Görevde")]
    public bool IsActive { get; set; } = true;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Hekim Giriş E-postası (İsteğe Bağlı)")]
    public string? AccountEmail { get; set; }

    [DataType(DataType.Password)]
    [Display(Name = "Hekim Giriş Şifresi (Yeni hesap için)")]
    public string? AccountPassword { get; set; }

    public List<int> SelectedServiceIds { get; set; } = new();

    public List<AvailabilityDayInput> AvailabilityDays { get; set; } = new();

    public static List<AvailabilityDayInput> CreateDefaultWeek()
    {
        return new List<AvailabilityDayInput>
        {
            new() { DayOfWeek = DayOfWeek.Monday, DayLabel = "Pazartesi", IsAvailable = true, StartTime = new(9, 0), EndTime = new(17, 30) },
            new() { DayOfWeek = DayOfWeek.Tuesday, DayLabel = "Salı", IsAvailable = true, StartTime = new(9, 0), EndTime = new(17, 30) },
            new() { DayOfWeek = DayOfWeek.Wednesday, DayLabel = "Çarşamba", IsAvailable = true, StartTime = new(9, 0), EndTime = new(17, 30) },
            new() { DayOfWeek = DayOfWeek.Thursday, DayLabel = "Perşembe", IsAvailable = true, StartTime = new(9, 0), EndTime = new(17, 30) },
            new() { DayOfWeek = DayOfWeek.Friday, DayLabel = "Cuma", IsAvailable = true, StartTime = new(9, 0), EndTime = new(17, 30) },
            new() { DayOfWeek = DayOfWeek.Saturday, DayLabel = "Cumartesi", IsAvailable = true, StartTime = new(9, 30), EndTime = new(15, 0) },
            new() { DayOfWeek = DayOfWeek.Sunday, DayLabel = "Pazar", IsAvailable = false, StartTime = new(10, 0), EndTime = new(14, 0) }
        };
    }

    public static string GetTurkishDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        _ => "Pazar"
    };
}
