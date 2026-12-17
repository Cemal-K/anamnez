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
public sealed class ClinicsController : Controller
{
    private readonly ApplicationDbContext _db;

    public ClinicsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clinics = await _db.Clinics
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new AdminClinicListItemViewModel(
                c.Id,
                c.Name,
                c.Address,
                c.Phone,
                c.OpeningTime,
                c.ClosingTime,
                c.IsActive,
                c.Services.Count,
                c.Veterinarians.Count))
            .ToListAsync(cancellationToken);

        return View(clinics);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new Clinic());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Clinic model, CancellationToken cancellationToken)
    {
        if (model.ClosingTime <= model.OpeningTime)
        {
            ModelState.AddModelError(nameof(Clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var entity = new Clinic
        {
            Name = model.Name.Trim(),
            Address = model.Address.Trim(),
            Phone = model.Phone.Trim(),
            Description = model.Description?.Trim(),
            OpeningTime = model.OpeningTime,
            ClosingTime = model.ClosingTime,
            IsActive = model.IsActive
        };

        _db.Clinics.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Klinik kaydı oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var clinic = await _db.Clinics.FindAsync([id], cancellationToken);
        if (clinic is null)
        {
            return NotFound();
        }

        return View("Form", clinic);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Clinic model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (model.ClosingTime <= model.OpeningTime)
        {
            ModelState.AddModelError(nameof(Clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var existing = await _db.Clinics.FindAsync([id], cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        existing.Name = model.Name.Trim();
        existing.Address = model.Address.Trim();
        existing.Phone = model.Phone.Trim();
        existing.Description = model.Description?.Trim();
        existing.OpeningTime = model.OpeningTime;
        existing.ClosingTime = model.ClosingTime;
        existing.IsActive = model.IsActive;

        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Klinik bilgileri güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var clinic = await _db.Clinics.FindAsync([id], cancellationToken);
        if (clinic is null)
        {
            return NotFound();
        }

        try
        {
            _db.Clinics.Remove(clinic);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "Klinik silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu kliniğe bağlı hizmet, hekim veya randevu kayıtları bulunduğu için silinemez; durumu Pasif yapabilirsiniz.";
        }

        return RedirectToAction(nameof(Index));
    }
}
