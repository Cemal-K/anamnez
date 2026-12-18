using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Constants;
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

public sealed class AdminEditAppointmentViewModel : AppointmentForm
{
    public int Id { get; set; }
    public string PetDisplay { get; set; } = string.Empty;

    public string CurrentStatusLabel { get; set; } = string.Empty;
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

    [Required(ErrorMessage = "Klinik seçimi zorunludur."), Display(Name = "Görevli Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [RegularExpression(PetCatalog.PersonNamePattern, ErrorMessage = "Ad soyad yalnızca harflerden oluşmalıdır.")]
    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ünvan zorunludur.")]
    [MaxLength(80, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Ünvan")]
    public string Title { get; set; } = "Vet. Hekim";

    [Required(ErrorMessage = "Uzmanlık alanları zorunludur.")]
    [RegularExpression(PetCatalog.SpecialtiesPattern, ErrorMessage = "Uzmanlık alanlarını yalnızca harf ve virgülle girin.")]
    [MaxLength(250, ErrorMessage = "En fazla {1} karakter girebilirsiniz.")]
    [Display(Name = "Uzmanlık Alanları (virgülle ayırın)")]
    public string Specialties { get; set; } = string.Empty;

    [RegularExpression(PetCatalog.PhonePattern, ErrorMessage = "Geçerli bir telefon girin (örnek: 0532 410 11 22).")]
    [MaxLength(30, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [MaxLength(600, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Özgeçmiş / Not")]
    public string? Biography { get; set; }

    [Display(Name = "Aktif Görevde")]
    public bool IsActive { get; set; } = true;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Hekim Giriş E-postası (İsteğe Bağlı)")]
    public string? AccountEmail { get; set; }

    [DataType(DataType.Password), Display(Name = "Hekim Giriş Şifresi (Yeni hesap için)")]
    public string? AccountPassword { get; set; }
    public List<int> SelectedServiceIds { get; set; } = new();

    public List<AvailabilityDayInput> AvailabilityDays { get; set; } = new();

    public static List<AvailabilityDayInput> CreateDefaultWeek()
    {
        var days = new List<AvailabilityDayInput>();
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
            days.Add(new() { DayOfWeek = day, DayLabel = GetTurkishDayName(day), EndTime = new(17, 30) });
        days.Add(new() { DayOfWeek = DayOfWeek.Saturday, DayLabel = "Cumartesi", StartTime = new(9, 30), EndTime = new(15, 0) });
        days.Add(new() { DayOfWeek = DayOfWeek.Sunday, DayLabel = "Pazar", IsAvailable = false, StartTime = new(10, 0), EndTime = new(14, 0) });
        return days;
    }

    public static string GetTurkishDayName(DayOfWeek day) =>
        System.Globalization.CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(day);
}
