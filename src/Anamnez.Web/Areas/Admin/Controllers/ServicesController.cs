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
public sealed class ServicesController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await db.ServiceItems.AsNoTracking().Include(s => s.Clinic)
            .OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadClinicsAsync(null, ct);
        return View("Form", new ServiceItem { DurationMinutes = 30, Price = 500m });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(ServiceItem model, CancellationToken ct) => SaveAsync(null, model, ct);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var service = await db.ServiceItems.FindAsync([id], ct);
        if (service is null) return NotFound();
        await LoadClinicsAsync(service.ClinicId, ct);
        return View("Form", service);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, ServiceItem model, CancellationToken ct) => SaveAsync(id, model, ct);

    private async Task<IActionResult> SaveAsync(int? id, ServiceItem model, CancellationToken ct)
    {
        if (id.HasValue && id != model.Id) return BadRequest();
        if (string.IsNullOrWhiteSpace(model.Name) || model.Name.Trim().Length < 3)
            ModelState.AddModelError(nameof(ServiceItem.Name), "Hizmet adı en az 3 karakter olmalıdır.");
        if (!await db.Clinics.AnyAsync(c => c.Id == model.ClinicId, ct))
            ModelState.AddModelError(nameof(ServiceItem.ClinicId), "Geçerli bir klinik seçin.");
        if (!PetCatalog.ServiceCategories.Contains(model.Category?.Trim()))
            ModelState.AddModelError(nameof(ServiceItem.Category), "Listeden geçerli bir kategori seçin.");

        if (!ModelState.IsValid)
        {
            await LoadClinicsAsync(model.ClinicId, ct);
            return View("Form", model);
        }

        var item = id == null ? new ServiceItem() : await db.ServiceItems.FindAsync([id.Value], ct);
        if (item is null) return NotFound();

        var clinicChanged = id.HasValue && item.ClinicId != model.ClinicId;
        item.ClinicId = model.ClinicId;
        item.Name = model.Name.Trim();
        item.Category = (model.Category ?? "").Trim();
        item.Description = model.Description?.Trim();
        item.DurationMinutes = model.DurationMinutes;
        item.Price = model.Price;
        item.IsActive = model.IsActive;

        if (clinicChanged)
        {
            var stale = await db.VeterinarianServices
                .Where(vs => vs.ServiceItemId == item.Id && vs.Veterinarian!.ClinicId != model.ClinicId).ToListAsync(ct);
            db.VeterinarianServices.RemoveRange(stale);
        }

        if (id == null) db.ServiceItems.Add(item);
        await db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = "Hizmet kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var item = await db.ServiceItems.FindAsync([id], ct);
        if (item is null) return NotFound();
        try
        {
            db.ServiceItems.Remove(item);
            await db.SaveChangesAsync(ct);
            TempData["SuccessMessage"] = "Hizmet tanımı silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Randevu kaydı bulunan hizmet silinemez; durumu Pasif yapabilirsiniz.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadClinicsAsync(int? selectedId, CancellationToken ct) =>
        ViewBag.Clinics = new SelectList(await db.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct), "Id", "Name", selectedId);
}
