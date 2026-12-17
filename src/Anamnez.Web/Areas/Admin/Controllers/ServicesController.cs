using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class ServicesController : Controller
{
    private readonly ApplicationDbContext _db;

    public ServicesController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var services = await _db.ServiceItems
            .AsNoTracking()
            .Include(s => s.Clinic)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);

        return View(services);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await PopulateClinicsAsync(null, cancellationToken);
        return View("Form", new ServiceItem { DurationMinutes = 30, Price = 500m });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceItem model, CancellationToken cancellationToken)
    {
        if (!await _db.Clinics.AnyAsync(c => c.Id == model.ClinicId, cancellationToken))
        {
            ModelState.AddModelError(nameof(ServiceItem.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateClinicsAsync(model.ClinicId, cancellationToken);
            return View("Form", model);
        }

        var entity = new ServiceItem
        {
            ClinicId = model.ClinicId,
            Name = model.Name.Trim(),
            Category = model.Category.Trim(),
            Description = model.Description?.Trim(),
            DurationMinutes = model.DurationMinutes,
            Price = model.Price,
            IsActive = model.IsActive
        };

        _db.ServiceItems.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Hizmet tanımı eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var service = await _db.ServiceItems.FindAsync([id], cancellationToken);
        if (service is null)
        {
            return NotFound();
        }

        await PopulateClinicsAsync(service.ClinicId, cancellationToken);
        return View("Form", service);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ServiceItem model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!await _db.Clinics.AnyAsync(c => c.Id == model.ClinicId, cancellationToken))
        {
            ModelState.AddModelError(nameof(ServiceItem.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateClinicsAsync(model.ClinicId, cancellationToken);
            return View("Form", model);
        }

        var existing = await _db.ServiceItems.FindAsync([id], cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        var clinicChanged = existing.ClinicId != model.ClinicId;
        existing.ClinicId = model.ClinicId;
        existing.Name = model.Name.Trim();
        existing.Category = model.Category.Trim();
        existing.Description = model.Description?.Trim();
        existing.DurationMinutes = model.DurationMinutes;
        existing.Price = model.Price;
        existing.IsActive = model.IsActive;

        if (clinicChanged)
        {
            var staleVetLinks = await _db.VeterinarianServices
                .Where(vs => vs.ServiceItemId == existing.Id && vs.Veterinarian!.ClinicId != model.ClinicId)
                .ToListAsync(cancellationToken);
            if (staleVetLinks.Count > 0)
            {
                _db.VeterinarianServices.RemoveRange(staleVetLinks);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Hizmet tanımı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var service = await _db.ServiceItems.FindAsync([id], cancellationToken);
        if (service is null)
        {
            return NotFound();
        }

        try
        {
            _db.ServiceItems.Remove(service);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "Hizmet tanımı silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu hizmete ait randevu kayıtları bulunduğu için silinemez; durumu Pasif yapabilirsiniz.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateClinicsAsync(int? selectedId, CancellationToken cancellationToken)
    {
        var clinics = await _db.Clinics
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
        ViewBag.Clinics = new SelectList(clinics, "Id", "Name", selectedId);
    }
}
