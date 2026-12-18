using System.Security.Claims;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Implementations;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Anamnez.Web.Controllers;

[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin},{RoleNames.Veterinarian}")]
public sealed class PetsController(IPetService petService, IDateTimeProvider clock) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);

    [HttpGet, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await petService.GetPetsForOwnerAsync(UserId, ct, IsAdmin));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var (status, detail) = await petService.GetPetDetailAsync(id, UserId, IsAdmin, User.IsInRole(RoleNames.Veterinarian), ct);
        return status switch { ResourceAccessStatus.NotFound => NotFound(), ResourceAccessStatus.Forbidden => Forbid(), _ => View(detail!) };
    }

    [HttpGet, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public IActionResult Create() =>
        View("Form", new Pet { Species = "Kedi", Breed = "Tekir", BirthDate = clock.TodayLocal.AddYears(-1), WeightKg = 3.50m });

    [HttpPost, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Pet model, CancellationToken ct)
    {
        ValidatePet(model);
        if (!ModelState.IsValid) return View("Form", model);

        var created = await petService.CreatePetAsync(model, UserId, ct);
        TempData["SuccessMessage"] = $"{created.Name} sisteme kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    [HttpGet, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var (status, entity) = await petService.GetEditablePetAsync(id, UserId, IsAdmin, ct);
        return status switch { ResourceAccessStatus.NotFound => NotFound(), ResourceAccessStatus.Forbidden => Forbid(), _ => View("Form", entity!) };
    }

    [HttpPost, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Pet model, CancellationToken ct)
    {
        if (id != model.Id) return BadRequest();
        ValidatePet(model);
        if (!ModelState.IsValid) return View("Form", model);

        var status = await petService.UpdatePetAsync(id, model, UserId, IsAdmin, ct);
        if (status == ResourceAccessStatus.NotFound) return NotFound();
        if (status == ResourceAccessStatus.Forbidden) return Forbid();

        TempData["SuccessMessage"] = "Evcil hayvan bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var (status, error) = await petService.DeletePetAsync(id, UserId, IsAdmin, ct);
        if (status == ResourceAccessStatus.NotFound) return NotFound();
        if (status == ResourceAccessStatus.Forbidden) return Forbid();
        if (!string.IsNullOrEmpty(error))
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Details), new { id });
        }
        TempData["SuccessMessage"] = "Evcil hayvan kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private void ValidatePet(Pet model)
    {
        ModelState.Remove(nameof(Pet.OwnerId));
        if (!PetCatalog.BreedsBySpecies.ContainsKey(model.Species?.Trim() ?? ""))
            ModelState.AddModelError(nameof(Pet.Species), "Listeden geçerli bir tür seçin.");
        else if (!PetCatalog.IsValidBreed(model.Species, model.Breed))
            ModelState.AddModelError(nameof(Pet.Breed), "Seçilen tür için listeden geçerli bir ırk seçin.");

        var today = clock.TodayLocal;
        if (model.BirthDate > today)
            ModelState.AddModelError(nameof(Pet.BirthDate), "Doğum tarihi bugünden sonra olamaz.");
        else if (model.BirthDate < today.AddYears(-30))
            ModelState.AddModelError(nameof(Pet.BirthDate), "Doğum tarihi son 30 yıl içinde olmalıdır.");

        if (!PetService.IsSafePhotoUrlOrEmpty(model.PhotoUrl))
            ModelState.AddModelError(nameof(Pet.PhotoUrl), "Fotoğraf adresi geçerli bir http(s) veya yerel bağlantı olmalıdır.");
    }
}
