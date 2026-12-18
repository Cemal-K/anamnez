using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class VaccinationsController(ApplicationDbContext db, IDateTimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await db.VaccinationRecords.AsNoTracking()
            .Include(v => v.Pet).ThenInclude(p => p!.Owner).Include(v => v.Veterinarian)
            .OrderBy(v => v.NextDueDate == null).ThenBy(v => v.NextDueDate).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, null, ct);
        return View("Form", new VaccinationRecord { AdministeredDate = clock.TodayLocal });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(VaccinationRecord model, CancellationToken ct) => SaveAsync(null, model, ct);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var record = await db.VaccinationRecords.FindAsync([id], ct);
        if (record is null) return NotFound();
        await LoadLookupsAsync(record.PetId, record.VeterinarianId, ct);
        return View("Form", record);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, VaccinationRecord model, CancellationToken ct) => SaveAsync(id, model, ct);

    private async Task<IActionResult> SaveAsync(int? id, VaccinationRecord model, CancellationToken ct)
    {
        if (id.HasValue && id != model.Id) return BadRequest();
        await ValidateAsync(model, ct);
        if (!ModelState.IsValid)
        {
            await LoadLookupsAsync(model.PetId, model.VeterinarianId, ct);
            return View("Form", model);
        }

        var item = id == null ? new VaccinationRecord() : await db.VaccinationRecords.FindAsync([id.Value], ct);
        if (item is null) return NotFound();

        item.PetId = model.PetId;
        item.VeterinarianId = model.VeterinarianId;
        item.VaccineName = model.VaccineName.Trim();
        item.AdministeredDate = model.AdministeredDate;
        item.NextDueDate = model.NextDueDate;
        item.BatchNumber = model.BatchNumber?.Trim();
        item.Notes = model.Notes?.Trim();

        if (id == null) db.VaccinationRecords.Add(item);
        await db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = "Aşı kaydı kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var item = await db.VaccinationRecords.FindAsync([id], ct);
        if (item is null) return NotFound();
        db.VaccinationRecords.Remove(item);
        await db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(int? petId, int? vetId, CancellationToken ct)
    {
        var pets = await db.Pets.AsNoTracking().Include(p => p.Owner).OrderBy(p => p.Name)
            .Select(p => new { p.Id, Label = $"{p.Name} ({p.Species} - {p.Owner!.FullName})" }).ToListAsync(ct);
        var vets = await db.Veterinarians.AsNoTracking().OrderBy(v => v.FullName)
            .Select(v => new { v.Id, Label = $"{v.Title} {v.FullName}" }).ToListAsync(ct);
        ViewBag.Pets = new SelectList(pets, "Id", "Label", petId);
        ViewBag.Veterinarians = new SelectList(vets, "Id", "Label", vetId);
    }

    private async Task ValidateAsync(VaccinationRecord model, CancellationToken ct)
    {
        if (!PetCatalog.CommonVaccines.Contains(model.VaccineName?.Trim()))
            ModelState.AddModelError(nameof(VaccinationRecord.VaccineName), "Listeden geçerli bir aşı seçin.");

        if (model.AdministeredDate > clock.TodayLocal)
            ModelState.AddModelError(nameof(VaccinationRecord.AdministeredDate), "Uygulama tarihi bugünden sonra olamaz.");
        else if (model.NextDueDate is { } due)
        {
            if (due < model.AdministeredDate)
                ModelState.AddModelError(nameof(VaccinationRecord.NextDueDate), "Sonraki doz tarihi uygulamadan önce olamaz.");
            else if (due > model.AdministeredDate.AddYears(5))
                ModelState.AddModelError(nameof(VaccinationRecord.NextDueDate), "Sonraki doz tarihi en fazla 5 yıl sonrası olabilir.");
        }

        var pet = await db.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == model.PetId, ct);
        if (pet is null)
            ModelState.AddModelError(nameof(VaccinationRecord.PetId), "Geçerli bir evcil hayvan seçin.");
        else if (model.AdministeredDate < pet.BirthDate)
            ModelState.AddModelError(nameof(VaccinationRecord.AdministeredDate), "Aşı tarihi hayvanın doğum tarihinden önce olamaz.");

        if (model.VeterinarianId.HasValue && !await db.Veterinarians.AnyAsync(v => v.Id == model.VeterinarianId.Value, ct))
            ModelState.AddModelError(nameof(VaccinationRecord.VeterinarianId), "Geçerli bir veteriner hekim seçin.");
    }
}
