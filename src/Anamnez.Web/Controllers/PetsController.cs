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
public sealed class PetsController : Controller
{
    private readonly IPetService _petService;
    private readonly IDateTimeProvider _clock;

    public PetsController(IPetService petService, IDateTimeProvider clock)
    {
        _petService = petService;
        _clock = clock;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var list = await _petService.GetPetsForOwnerAsync(userId, cancellationToken);
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var (status, detail) = await _petService.GetPetDetailAsync(
            id,
            userId,
            User.IsInRole(RoleNames.Admin),
            User.IsInRole(RoleNames.Veterinarian),
            cancellationToken);
        return status switch
        {
            ResourceAccessStatus.NotFound => NotFound(),
            ResourceAccessStatus.Forbidden => Forbid(),
            _ => View(detail!)
        };
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public IActionResult Create()
    {
        return View("Form", new Pet
        {
            BirthDate = _clock.TodayLocal.AddYears(-1),
            WeightKg = 3.50m
        });
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Pet model, CancellationToken cancellationToken)
    {
        ModelState.Remove(nameof(Pet.OwnerId));
        if (model.BirthDate > _clock.TodayLocal)
        {
            ModelState.AddModelError(nameof(Pet.BirthDate), "Doğum tarihi gelecekte bir tarih olamaz.");
        }

        if (!PetService.IsSafePhotoUrlOrEmpty(model.PhotoUrl))
        {
            ModelState.AddModelError(nameof(Pet.PhotoUrl), "Fotoğraf bağlantısı geçerli bir http(s) veya yerel dosya adresi olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var created = await _petService.CreatePetAsync(model, GetUserId(), cancellationToken);
        TempData["SuccessMessage"] = $"{created.Name} sisteme kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var (status, entity) = await _petService.GetEditablePetAsync(
            id,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        return status switch
        {
            ResourceAccessStatus.NotFound => NotFound(),
            ResourceAccessStatus.Forbidden => Forbid(),
            _ => View("Form", entity!)
        };
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Pet model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        ModelState.Remove(nameof(Pet.OwnerId));
        if (model.BirthDate > _clock.TodayLocal)
        {
            ModelState.AddModelError(nameof(Pet.BirthDate), "Doğum tarihi gelecekte bir tarih olamaz.");
        }

        if (!PetService.IsSafePhotoUrlOrEmpty(model.PhotoUrl))
        {
            ModelState.AddModelError(nameof(Pet.PhotoUrl), "Fotoğraf bağlantısı geçerli bir http(s) veya yerel dosya adresi olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var status = await _petService.UpdatePetAsync(
            id,
            model,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        return status switch
        {
            ResourceAccessStatus.NotFound => NotFound(),
            ResourceAccessStatus.Forbidden => Forbid(),
            _ => RedirectWithMessage(id, "Evcil hayvan bilgileri güncellendi.")
        };
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var (status, errorMsg) = await _petService.DeletePetAsync(
            id,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        if (status == ResourceAccessStatus.NotFound)
        {
            return NotFound();
        }

        if (status == ResourceAccessStatus.Forbidden)
        {
            return Forbid();
        }

        if (!string.IsNullOrEmpty(errorMsg))
        {
            TempData["ErrorMessage"] = errorMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Evcil hayvan kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult RedirectWithMessage(int id, string message)
    {
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Oturum kullanıcısı bulunamadı.");
}
