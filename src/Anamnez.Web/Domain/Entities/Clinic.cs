using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class Clinic : BaseEntity
{
    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [MaxLength(120)]
    [Display(Name = "Klinik Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres alanı zorunludur.")]
    [MaxLength(300)]
    [Display(Name = "Adres")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [MaxLength(30)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(500)]
    [Display(Name = "Açıklama")]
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
