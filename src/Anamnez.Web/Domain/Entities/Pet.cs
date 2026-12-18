using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;
using Anamnez.Web.Domain.Constants;

namespace Anamnez.Web.Domain.Entities;

public class Pet : BaseEntity
{
    [Required]
    [MaxLength(450, ErrorMessage = "En fazla {1} karakter girebilirsiniz.")]
    public string OwnerId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [MinLength(2, ErrorMessage = "Hayvan adı en az 2 karakter olmalıdır.")]
    [RegularExpression(PetCatalog.PetNamePattern, ErrorMessage = "Hayvan adı yalnızca harflerden oluşmalıdır.")]
    [MaxLength(80, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Hayvan Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
    [MaxLength(50, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Tür")]
    public string Species { get; set; } = "Kedi";

    [Required(ErrorMessage = "Irk bilgisi zorunludur.")]
    [MaxLength(80, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur."), Display(Name = "Doğum Tarihi")]
    public DateOnly BirthDate { get; set; }

    [Range(0.02, 120, ErrorMessage = "Kilo 0,02 ile 120 kg arasında olmalıdır."), Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; }

    [MaxLength(300, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Fotoğraf Adresi")]
    public string? PhotoUrl { get; set; }

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Özel Notlar")]
    public string? Notes { get; set; }
    public ApplicationUser? Owner { get; set; }

    public ICollection<VaccinationRecord> VaccinationRecords { get; set; } = new List<VaccinationRecord>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
