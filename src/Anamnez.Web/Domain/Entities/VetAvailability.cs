using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Common;

namespace Anamnez.Web.Domain.Entities;

public class VetAvailability : BaseEntity
{
    [Required]
    public int VeterinarianId { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; }

    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; } = new(17, 0);

    [Display(Name = "Müsait")]
    public bool IsAvailable { get; set; } = true;

    public Veterinarian? Veterinarian { get; set; }
}
