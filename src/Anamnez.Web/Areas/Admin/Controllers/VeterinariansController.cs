using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class VeterinariansController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinariansController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var vets = await _db.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.ServiceItem)
            .Include(v => v.Availabilities)
            .OrderBy(v => v.Clinic!.Name)
            .ThenBy(v => v.FullName)
            .ToListAsync(cancellationToken);

        return View(vets);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var vm = new VeterinarianFormViewModel
        {
            AvailabilityDays = VeterinarianFormViewModel.CreateDefaultWeek()
        };
        await PopulateLookupsAsync(null, cancellationToken);
        return View("Form", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianFormViewModel model, CancellationToken cancellationToken)
    {
        if (!await _db.Clinics.AnyAsync(c => c.Id == model.ClinicId, cancellationToken))
        {
            ModelState.AddModelError(nameof(VeterinarianFormViewModel.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        ValidateAvailabilityDays(model);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.ClinicId, cancellationToken);
            return View("Form", model);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var (accountOk, linkedUserId) = await ResolveOrCreateVetAccountAsync(model, currentVetId: null, cancellationToken);
        if (!accountOk)
        {
            await tx.RollbackAsync(cancellationToken);
            await PopulateLookupsAsync(model.ClinicId, cancellationToken);
            return View("Form", model);
        }

        var vet = new Veterinarian
        {
            ClinicId = model.ClinicId,
            UserId = linkedUserId,
            FullName = model.FullName.Trim(),
            Title = model.Title.Trim(),
            Specialties = model.Specialties.Trim(),
            Phone = model.Phone?.Trim(),
            Biography = model.Biography?.Trim(),
            IsActive = model.IsActive
        };

        _db.Veterinarians.Add(vet);
        await _db.SaveChangesAsync(cancellationToken);

        await SyncServicesAndAvailabilityAsync(vet.Id, model.ClinicId, model.SelectedServiceIds, model.AvailabilityDays, cancellationToken);
        await tx.CommitAsync(cancellationToken);

        TempData["SuccessMessage"] = "Veteriner hekim, hizmet yetkileri ve müsaitlik takvimi kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var vet = await _db.Veterinarians
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

        if (vet is null)
        {
            return NotFound();
        }

        var days = VeterinarianFormViewModel.CreateDefaultWeek();
        foreach (var day in days)
        {
            var existing = vet.Availabilities.FirstOrDefault(a => a.DayOfWeek == day.DayOfWeek);
            if (existing is not null)
            {
                day.IsAvailable = existing.IsAvailable;
                day.StartTime = existing.StartTime;
                day.EndTime = existing.EndTime;
            }
            else
            {
                day.IsAvailable = false;
            }
        }

        var vm = new VeterinarianFormViewModel
        {
            Id = vet.Id,
            ClinicId = vet.ClinicId,
            FullName = vet.FullName,
            Title = vet.Title,
            Specialties = vet.Specialties,
            Phone = vet.Phone,
            Biography = vet.Biography,
            IsActive = vet.IsActive,
            AccountEmail = vet.User?.Email,
            SelectedServiceIds = vet.VeterinarianServices.Select(vs => vs.ServiceItemId).ToList(),
            AvailabilityDays = days
        };

        await PopulateLookupsAsync(vet.ClinicId, cancellationToken);
        return View("Form", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!await _db.Clinics.AnyAsync(c => c.Id == model.ClinicId, cancellationToken))
        {
            ModelState.AddModelError(nameof(VeterinarianFormViewModel.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        ValidateAvailabilityDays(model);
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.ClinicId, cancellationToken);
            return View("Form", model);
        }

        var vet = await _db.Veterinarians.FindAsync([id], cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        if (string.IsNullOrEmpty(vet.UserId) && !string.IsNullOrWhiteSpace(model.AccountEmail))
        {
            var (accountOk, linkedUserId) = await ResolveOrCreateVetAccountAsync(model, currentVetId: vet.Id, cancellationToken);
            if (!accountOk)
            {
                await tx.RollbackAsync(cancellationToken);
                await PopulateLookupsAsync(model.ClinicId, cancellationToken);
                return View("Form", model);
            }

            vet.UserId = linkedUserId;
        }

        vet.ClinicId = model.ClinicId;
        vet.FullName = model.FullName.Trim();
        vet.Title = model.Title.Trim();
        vet.Specialties = model.Specialties.Trim();
        vet.Phone = model.Phone?.Trim();
        vet.Biography = model.Biography?.Trim();
        vet.IsActive = model.IsActive;

        await _db.SaveChangesAsync(cancellationToken);
        await SyncServicesAndAvailabilityAsync(vet.Id, model.ClinicId, model.SelectedServiceIds, model.AvailabilityDays, cancellationToken);
        await tx.CommitAsync(cancellationToken);

        TempData["SuccessMessage"] = "Veteriner hekim bilgileri ve çalışma saatleri güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<(bool Ok, string? UserId)> ResolveOrCreateVetAccountAsync(
        VeterinarianFormViewModel model,
        int? currentVetId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model.AccountEmail))
        {
            return (true, null);
        }

        var email = model.AccountEmail.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            var alreadyLinked = await _db.Veterinarians
                .AsNoTracking()
                .AnyAsync(v => v.UserId == existingUser.Id && (!currentVetId.HasValue || v.Id != currentVetId.Value), cancellationToken);
            if (alreadyLinked)
            {
                ModelState.AddModelError(nameof(VeterinarianFormViewModel.AccountEmail), "Bu e-posta adresi zaten başka bir veteriner hekime bağlıdır.");
                return (false, null);
            }

            if (await _userManager.IsInRoleAsync(existingUser, RoleNames.Admin))
            {
                ModelState.AddModelError(nameof(VeterinarianFormViewModel.AccountEmail), "Admin hesabı bir veteriner hekim kaydına bağlanamaz.");
                return (false, null);
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(model.AccountPassword) || model.AccountPassword.Trim().Length < 4)
            {
                ModelState.AddModelError(nameof(VeterinarianFormViewModel.AccountPassword), "Yeni hekim giriş hesabı için en az 4 karakterli bir şifre belirleyiniz.");
                return (false, null);
            }

            existingUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = $"{model.Title.Trim()} {model.FullName.Trim()}",
                EmailConfirmed = true
            };
            var createResult = await _userManager.CreateAsync(existingUser, model.AccountPassword.Trim());
            if (!createResult.Succeeded)
            {
                foreach (var err in createResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, err.Description);
                }

                return (false, null);
            }
        }

        if (!await _userManager.IsInRoleAsync(existingUser, RoleNames.Veterinarian))
        {
            await _userManager.AddToRoleAsync(existingUser, RoleNames.Veterinarian);
        }

        return (true, existingUser.Id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var vet = await _db.Veterinarians.FindAsync([id], cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        try
        {
            _db.Veterinarians.Remove(vet);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "Veteriner hekim kaydı silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu hekime bağlı randevu kayıtları bulunduğu için silinemez; durumu Pasif yapabilirsiniz.";
        }

        return RedirectToAction(nameof(Index));
    }

    private void ValidateAvailabilityDays(VeterinarianFormViewModel model)
    {
        if (model.AvailabilityDays.Count == 0)
        {
            model.AvailabilityDays = VeterinarianFormViewModel.CreateDefaultWeek();
        }

        foreach (var day in model.AvailabilityDays)
        {
            day.DayLabel = VeterinarianFormViewModel.GetTurkishDayName(day.DayOfWeek);
            if (day.IsAvailable && day.EndTime <= day.StartTime)
            {
                ModelState.AddModelError(string.Empty, $"{day.DayLabel} günü için bitiş saati başlangıç saatinden sonra olmalıdır.");
            }
        }
    }

    private async Task SyncServicesAndAvailabilityAsync(
        int vetId,
        int clinicId,
        IReadOnlyCollection<int> selectedServiceIds,
        IReadOnlyCollection<AvailabilityDayInput> availabilityDays,
        CancellationToken cancellationToken)
    {
        var validServiceIds = await _db.ServiceItems
            .Where(s => s.ClinicId == clinicId && selectedServiceIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var oldLinks = await _db.VeterinarianServices
            .Where(vs => vs.VeterinarianId == vetId)
            .ToListAsync(cancellationToken);
        _db.VeterinarianServices.RemoveRange(oldLinks);

        foreach (var svcId in validServiceIds.Distinct())
        {
            _db.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = vetId,
                ServiceItemId = svcId
            });
        }

        var oldAvail = await _db.VetAvailabilities
            .Where(va => va.VeterinarianId == vetId)
            .ToListAsync(cancellationToken);
        _db.VetAvailabilities.RemoveRange(oldAvail);

        foreach (var day in availabilityDays.GroupBy(d => d.DayOfWeek).Select(g => g.First()))
        {
            _db.VetAvailabilities.Add(new VetAvailability
            {
                VeterinarianId = vetId,
                DayOfWeek = day.DayOfWeek,
                IsAvailable = day.IsAvailable,
                StartTime = day.StartTime,
                EndTime = day.EndTime
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task PopulateLookupsAsync(int? selectedClinicId, CancellationToken cancellationToken)
    {
        var clinics = await _db.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);
        var services = await _db.ServiceItems
            .AsNoTracking()
            .Include(s => s.Clinic)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);

        ViewBag.Clinics = new SelectList(clinics, "Id", "Name", selectedClinicId);
        ViewBag.AllServices = services;
    }
}
