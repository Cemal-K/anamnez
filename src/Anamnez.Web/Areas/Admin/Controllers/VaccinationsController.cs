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
public sealed class VaccinationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public VaccinationsController(ApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var records = await _db.VaccinationRecords
            .AsNoTracking()
            .Include(v => v.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .OrderBy(v => v.NextDueDate == null)
            .ThenBy(v => v.NextDueDate)
            .ToListAsync(cancellationToken);

        return View(records);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await PopulateLookupsAsync(null, null, cancellationToken);
        var today = _clock.TodayLocal;
        return View("Form", new VaccinationRecord
        {
            AdministeredDate = today,
            NextDueDate = today.AddYears(1)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccinationRecord model, CancellationToken cancellationToken)
    {
        await ValidateForeignKeysAndDatesAsync(model, cancellationToken);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.PetId, model.VeterinarianId, cancellationToken);
            return View("Form", model);
        }

        var entity = new VaccinationRecord
        {
            PetId = model.PetId,
            VeterinarianId = model.VeterinarianId,
            VaccineName = model.VaccineName.Trim(),
            AdministeredDate = model.AdministeredDate,
            NextDueDate = model.NextDueDate,
            BatchNumber = model.BatchNumber?.Trim(),
            Notes = model.Notes?.Trim()
        };

        _db.VaccinationRecords.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Aşı kaydı eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var record = await _db.VaccinationRecords.FindAsync([id], cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        await PopulateLookupsAsync(record.PetId, record.VeterinarianId, cancellationToken);
        return View("Form", record);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VaccinationRecord model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ValidateForeignKeysAndDatesAsync(model, cancellationToken);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.PetId, model.VeterinarianId, cancellationToken);
            return View("Form", model);
        }

        var existing = await _db.VaccinationRecords.FindAsync([id], cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        existing.PetId = model.PetId;
        existing.VeterinarianId = model.VeterinarianId;
        existing.VaccineName = model.VaccineName.Trim();
        existing.AdministeredDate = model.AdministeredDate;
        existing.NextDueDate = model.NextDueDate;
        existing.BatchNumber = model.BatchNumber?.Trim();
        existing.Notes = model.Notes?.Trim();

        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var record = await _db.VaccinationRecords.FindAsync([id], cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        _db.VaccinationRecords.Remove(record);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLookupsAsync(int? selectedPetId, int? selectedVetId, CancellationToken cancellationToken)
    {
        var pets = await _db.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, Label = $"{p.Name} ({p.Species} - {p.Owner!.FullName})" })
            .ToListAsync(cancellationToken);

        var vets = await _db.Veterinarians
            .AsNoTracking()
            .OrderBy(v => v.FullName)
            .Select(v => new { v.Id, Label = $"{v.Title} {v.FullName}" })
            .ToListAsync(cancellationToken);

        ViewBag.Pets = new SelectList(pets, "Id", "Label", selectedPetId);
        ViewBag.Veterinarians = new SelectList(vets, "Id", "Label", selectedVetId);
    }

    private async Task ValidateForeignKeysAndDatesAsync(VaccinationRecord model, CancellationToken cancellationToken)
    {
        if (model.NextDueDate.HasValue && model.NextDueDate.Value < model.AdministeredDate)
        {
            ModelState.AddModelError(nameof(VaccinationRecord.NextDueDate), "Sonraki doz tarihi uygulama tarihinden önce olamaz.");
        }

        if (!await _db.Pets.AnyAsync(p => p.Id == model.PetId, cancellationToken))
        {
            ModelState.AddModelError(nameof(VaccinationRecord.PetId), "Geçerli bir evcil hayvan seçiniz.");
        }

        if (model.VeterinarianId.HasValue &&
            !await _db.Veterinarians.AnyAsync(v => v.Id == model.VeterinarianId.Value, cancellationToken))
        {
            ModelState.AddModelError(nameof(VaccinationRecord.VeterinarianId), "Geçerli bir veteriner hekim seçiniz.");
        }
    }
}
