using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class ServiceItem : BaseEntity
{
    [Required(ErrorMessage = "Klinik seçin."), Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [MinLength(3, ErrorMessage = "Hizmet adı en az 3 karakter olmalıdır.")]
    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Hizmet Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kategori zorunludur.")]
    [MaxLength(60, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Kategori")]
    public string Category { get; set; } = "Muayene";

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Range(10, 240, ErrorMessage = "Hizmet süresi 10 ile 240 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Range(1, 100000, ErrorMessage = "Ücret 1 ile 100.000 TL arasında olmalıdır."), Display(Name = "Ücret (TL)")]
    public decimal Price { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
    public Clinic? Clinic { get; set; }

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
