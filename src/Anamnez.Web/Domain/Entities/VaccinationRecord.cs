using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class VaccinationRecord : BaseEntity
{
    [Required(ErrorMessage = "Hayvan seçin."), Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Display(Name = "Uygulayan Hekim")]
    public int? VeterinarianId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Aşı Adı")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Uygulama tarihi zorunludur."), Display(Name = "Yapıldığı Tarih")]
    public DateOnly AdministeredDate { get; set; }

    [Display(Name = "Sonraki Doz Tarihi")]
    public DateOnly? NextDueDate { get; set; }

    [MaxLength(60, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Seri / Lot No")]
    public string? BatchNumber { get; set; }

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Not")]
    public string? Notes { get; set; }
    public Pet? Pet { get; set; }

    public Veterinarian? Veterinarian { get; set; }
}
