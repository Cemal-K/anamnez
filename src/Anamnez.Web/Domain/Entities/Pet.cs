using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class Pet : BaseEntity
{
    [Required]
    [MaxLength(450)]
    public string OwnerId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [MaxLength(80)]
    [Display(Name = "Hayvan Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
    [MaxLength(50)]
    [Display(Name = "Tür")]
    public string Species { get; set; } = "Kedi";

    [Required(ErrorMessage = "Irk bilgisi zorunludur.")]
    [MaxLength(80)]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly BirthDate { get; set; }

    [Range(typeof(decimal), "0.05", "250", ErrorMessage = "Kilo 0.05 ile 250 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; }

    [MaxLength(300)]
    [Display(Name = "Fotoğraf Adresi")]
    public string? PhotoUrl { get; set; }

    [MaxLength(500)]
    [Display(Name = "Özel Notlar")]
    public string? Notes { get; set; }

    public ApplicationUser? Owner { get; set; }

    public ICollection<VaccinationRecord> VaccinationRecords { get; set; } = new List<VaccinationRecord>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
