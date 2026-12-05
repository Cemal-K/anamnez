using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class ServiceItem : BaseEntity
{
    [Required]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [MaxLength(120)]
    [Display(Name = "Hizmet Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kategori zorunludur.")]
    [MaxLength(60)]
    [Display(Name = "Kategori")]
    public string Category { get; set; } = "Muayene";

    [MaxLength(500)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Range(10, 480, ErrorMessage = "Hizmet süresi 10 ile 480 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Range(typeof(decimal), "0", "100000", ErrorMessage = "Ücret 0 veya pozitif bir değer olmalıdır.")]
    [Display(Name = "Ücret (TL)")]
    public decimal Price { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public Clinic? Clinic { get; set; }

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
