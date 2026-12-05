using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class Veterinarian : BaseEntity
{
    [Required]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    [Required(ErrorMessage = "Hekim adı soyadı zorunludur.")]
    [MaxLength(120)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ünvan zorunludur.")]
    [MaxLength(80)]
    [Display(Name = "Ünvan")]
    public string Title { get; set; } = "Vet. Hekim";

    [Required(ErrorMessage = "Uzmanlık alanları zorunludur.")]
    [MaxLength(250)]
    [Display(Name = "Uzmanlık Alanları")]
    public string Specialties { get; set; } = string.Empty;

    [MaxLength(30)]
    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [MaxLength(600)]
    [Display(Name = "Özgeçmiş / Not")]
    public string? Biography { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public Clinic? Clinic { get; set; }

    public ApplicationUser? User { get; set; }

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();

    public ICollection<VetAvailability> Availabilities { get; set; } = new List<VetAvailability>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
