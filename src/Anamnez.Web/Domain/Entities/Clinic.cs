using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;
using Anamnez.Web.Domain.Constants;

namespace Anamnez.Web.Domain.Entities;

public class Clinic : BaseEntity
{
    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [MinLength(3, ErrorMessage = "Klinik adı en az 3 karakter olmalıdır.")]
    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Klinik Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres alanı zorunludur.")]
    [MinLength(10, ErrorMessage = "Adres en az 10 karakter olmalıdır.")]
    [MaxLength(300, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Adres")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [RegularExpression(PetCatalog.PhonePattern, ErrorMessage = "Geçerli bir telefon girin (örnek: 0264 211 40 10).")]
    [MaxLength(30, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Display(Name = "Açılış Saati")]
    public TimeOnly OpeningTime { get; set; } = new(9, 0);

    [Display(Name = "Kapanış Saati")]
    public TimeOnly ClosingTime { get; set; } = new(18, 0);

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
    public ICollection<ServiceItem> Services { get; set; } = new List<ServiceItem>();

    public ICollection<Veterinarian> Veterinarians { get; set; } = new List<Veterinarian>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
