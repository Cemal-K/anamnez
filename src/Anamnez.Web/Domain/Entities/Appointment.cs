using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;
using Anamnez.Web.Domain.Enums;

namespace Anamnez.Web.Domain.Entities;

public class Appointment : BaseEntity
{
    [Required]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    [Required]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Required]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    [Required]
    [Display(Name = "Hizmet")]
    public int ServiceItemId { get; set; }

    [Required]
    [Display(Name = "Başlangıç Zamanı")]
    public DateTime StartAt { get; set; }

    [Required]
    [Display(Name = "Bitiş Zamanı")]
    public DateTime EndAt { get; set; }

    [Range(10, 480)]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; }

    [Range(typeof(decimal), "0", "100000")]
    [Display(Name = "Ücret (TL)")]
    public decimal Price { get; set; }

    [Display(Name = "Durum")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [MaxLength(500)]
    [Display(Name = "Hasta Sahibi Notu")]
    public string? OwnerNote { get; set; }

    [MaxLength(2000)]
    [Display(Name = "Hekim Muayene Notu")]
    public string? ExaminationNote { get; set; }

    [MaxLength(500)]
    [Display(Name = "Onay / Red Açıklaması")]
    public string? DecisionReason { get; set; }

    public Clinic? Clinic { get; set; }

    public Pet? Pet { get; set; }

    public Veterinarian? Veterinarian { get; set; }

    public ServiceItem? ServiceItem { get; set; }
}
