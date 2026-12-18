using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Anamnez.Web.Data;
using System.ComponentModel.DataAnnotations;

namespace Anamnez.Web.ViewModels;

public sealed class BookAppointmentViewModel : AppointmentForm
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur."), Display(Name = "Evcil Hayvanınız")]
    public int PetId { get; set; }
}

public class AppointmentForm
{
    [Required(ErrorMessage = "Hizmet seçimi zorunludur."), Display(Name = "Hizmet")]
    public int ServiceItemId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur."), Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur."), Display(Name = "Randevu Tarihi")]
    public DateOnly Date { get; set; }

    [Required(ErrorMessage = "Randevu saati zorunludur."), Display(Name = "Randevu Saati")]
    public TimeOnly Time { get; set; }

    [MaxLength(500, ErrorMessage = "En fazla {1} karakter girebilirsiniz.")]
    [Display(Name = "Şikayet / Not (İsteğe Bağlı)")]
    public string? OwnerNote { get; set; }
    public SelectList? Services { get; private set; }
    public SelectList? Veterinarians { get; private set; }
    public string? ServiceVetMap { get; private set; }
    public async Task LoadOptionsAsync(ApplicationDbContext db, CancellationToken token)
    {
        var services = await db.ServiceItems.Where(s => s.IsActive && s.Clinic!.IsActive)
            .OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Name)
            .Select(s => new { s.Id, Label = $"{s.Clinic!.Name} · {s.Name} ({s.DurationMinutes} dk · {s.Price:N2} TL)" })
            .ToListAsync(token);
        var vets = await db.Veterinarians.Where(v => v.IsActive && v.Clinic!.IsActive)
            .OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName)
            .Select(v => new
            {
                v.Id, Label = $"{v.Title} {v.FullName} ({v.Clinic!.Name} · {v.Specialties})",
                ServiceIds = v.VeterinarianServices.Select(link => link.ServiceItemId).ToList()
            }).ToListAsync(token);
        Services = new SelectList(services, "Id", "Label", ServiceItemId);
        Veterinarians = new SelectList(vets, "Id", "Label", VeterinarianId);
        ServiceVetMap = System.Text.Json.JsonSerializer.Serialize(services.ToDictionary(s => s.Id,
            s => vets.Where(v => v.ServiceIds.Contains(s.Id)).Select(v => v.Id)));
    }
}

public sealed class CompleteAppointmentViewModel
{
    [Required]
    public int AppointmentId { get; set; }

    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [MinLength(5, ErrorMessage = "Muayene notu en az 5 karakter olmalıdır.")]
    [MaxLength(2000, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Hekim Muayene Notu")]
    public string ExaminationNote { get; set; } = string.Empty;

    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz.")]
    [Display(Name = "Uygulanan Aşı Adı (Varsa)")]
    public string? VaccineName { get; set; }

    [Display(Name = "Sonraki Aşı Doz Tarihi")]
    public DateOnly? NextVaccineDueDate { get; set; }
}
