using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class ClinicsController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clinics = await db.Clinics.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new AdminClinicListItemViewModel(c.Id, c.Name, c.Address, c.Phone, c.OpeningTime,
                c.ClosingTime, c.IsActive, c.Services.Count, c.Veterinarians.Count))
            .ToListAsync(cancellationToken);

        return View(clinics);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new Clinic());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(Clinic model, CancellationToken cancellationToken) =>
        SaveAsync(null, model, cancellationToken);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var clinic = await db.Clinics.FindAsync([id], cancellationToken);
        if (clinic is null) return NotFound();

        return View("Form", clinic);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, Clinic model, CancellationToken cancellationToken) =>
        SaveAsync(id, model, cancellationToken);

    private async Task<IActionResult> SaveAsync(int? id, Clinic model, CancellationToken cancellationToken)
    {
        if (id.HasValue && id != model.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(model.Name) || model.Name.Trim().Length < 3)
            ModelState.AddModelError(nameof(Clinic.Name), "Klinik adı en az 3 karakter olmalıdır.");
        if (string.IsNullOrWhiteSpace(model.Address) || model.Address.Trim().Length < 10)
            ModelState.AddModelError(nameof(Clinic.Address), "Adres en az 10 karakter olmalıdır.");
        if (model.ClosingTime <= model.OpeningTime)
            ModelState.AddModelError(nameof(Clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");
        if (!ModelState.IsValid) return View("Form", model);

        var existing = id == null ? new Clinic() : await db.Clinics.FindAsync([id.Value], cancellationToken);
        if (existing is null) return NotFound();

        existing.Name = model.Name.Trim();
        existing.Address = model.Address.Trim();
        existing.Phone = model.Phone.Trim();
        existing.Description = model.Description?.Trim();
        existing.OpeningTime = model.OpeningTime;
        existing.ClosingTime = model.ClosingTime;
        existing.IsActive = model.IsActive;

        if (id == null) db.Clinics.Add(existing);
        await db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Klinik kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var clinic = await db.Clinics.FindAsync([id], cancellationToken);
        if (clinic is null) return NotFound();

        try
        {
            db.Clinics.Remove(clinic);
            await db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "Klinik silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu kliniğe bağlı hizmet, hekim veya randevu kayıtları bulunduğu için silinemez; durumu Pasif yapabilirsiniz.";
        }

        return RedirectToAction(nameof(Index));
    }
}
