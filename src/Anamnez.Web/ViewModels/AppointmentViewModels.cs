using System.ComponentModel.DataAnnotations;

namespace Anamnez.Web.ViewModels;

public sealed class BookAppointmentViewModel
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil Hayvanınız")]
    public int PetId { get; set; }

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
    public TimeOnly Time { get; set; } = new(10, 0);

    [MaxLength(500)]
    [Display(Name = "Şikayet / Not (İsteğe Bağlı)")]
    public string? OwnerNote { get; set; }
}

public sealed class CompleteAppointmentViewModel
{
    [Required]
    public int AppointmentId { get; set; }

    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [MaxLength(2000)]
    [Display(Name = "Hekim Muayene Notu")]
    public string ExaminationNote { get; set; } = string.Empty;

    [MaxLength(120)]
    [Display(Name = "Uygulanan Aşı Adı (Varsa)")]
    public string? VaccineName { get; set; }

    [Display(Name = "Sonraki Aşı Doz Tarihi")]
    public DateOnly? NextVaccineDueDate { get; set; }
}
