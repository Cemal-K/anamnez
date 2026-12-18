using System.ComponentModel.DataAnnotations;

namespace Anamnez.Web.DTOs;

public sealed class CreateAppointmentApiRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir PetId belirtilmelidir.")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir ServiceItemId belirtilmelidir.")]
    public int ServiceItemId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir VeterinarianId belirtilmelidir.")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu başlangıç zamanı zorunludur.")]
    public DateTime StartAt { get; set; }

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz.")]
    public string? OwnerNote { get; set; }
}
