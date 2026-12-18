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
public sealed class VeterinariansController(ApplicationDbContext db, UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await db.Veterinarians.AsNoTracking().AsSplitQuery()
            .Include(v => v.Clinic).Include(v => v.User).Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices).ThenInclude(vs => vs.ServiceItem)
            .OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, ct);
        return View("Form", new VeterinarianFormViewModel { AvailabilityDays = VeterinarianFormViewModel.CreateDefaultWeek() });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var vet = await db.Veterinarians.AsSplitQuery()
            .Include(v => v.User).Include(v => v.VeterinarianServices).Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vet is null) return NotFound();

        var days = VeterinarianFormViewModel.CreateDefaultWeek();
        foreach (var day in days)
        {
            var row = vet.Availabilities.FirstOrDefault(a => a.DayOfWeek == day.DayOfWeek);
            day.IsAvailable = row?.IsAvailable ?? false;
            if (row is not null) { day.StartTime = row.StartTime; day.EndTime = row.EndTime; }
        }

        await LoadLookupsAsync(vet.ClinicId, ct);
        return View("Form", new VeterinarianFormViewModel
        {
            Id = vet.Id, ClinicId = vet.ClinicId, FullName = vet.FullName, Title = vet.Title,
            Specialties = vet.Specialties, Phone = vet.Phone, Biography = vet.Biography,
            IsActive = vet.IsActive, AccountEmail = vet.User?.Email,
            SelectedServiceIds = vet.VeterinarianServices.Select(vs => vs.ServiceItemId).ToList(),
            AvailabilityDays = days
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(VeterinarianFormViewModel model, CancellationToken ct) => SaveAsync(null, model, ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, VeterinarianFormViewModel model, CancellationToken ct) => SaveAsync(id, model, ct);

    private async Task<IActionResult> SaveAsync(int? id, VeterinarianFormViewModel model, CancellationToken ct)
    {
        if (id.HasValue && id != model.Id) return BadRequest();
        var vet = id == null ? new Veterinarian() : await db.Veterinarians.AsSplitQuery()
            .Include(v => v.VeterinarianServices).Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vet is null) return NotFound();

        var clinic = await db.Clinics.AsNoTracking().FirstOrDefaultAsync(c => c.Id == model.ClinicId, ct);
        if (clinic is null) ModelState.AddModelError(nameof(model.ClinicId), "Geçerli bir klinik seçin.");
        if (!PetCatalog.VetTitles.Contains(model.Title?.Trim()))
            ModelState.AddModelError(nameof(model.Title), "Listeden geçerli bir ünvan seçin.");

        var days = model.AvailabilityDays;
        if (days.Count != 7 || days.Select(d => d.DayOfWeek).Distinct().Count() != 7 || days.Any(d => !Enum.IsDefined(d.DayOfWeek)))
        {
            ModelState.AddModelError("", "Haftanın her günü için bir satır olmalı.");
            model.AvailabilityDays = VeterinarianFormViewModel.CreateDefaultWeek();
        }
        foreach (var day in model.AvailabilityDays)
        {
            day.DayLabel = VeterinarianFormViewModel.GetTurkishDayName(day.DayOfWeek);
            if (!day.IsAvailable) continue;
            if (day.EndTime <= day.StartTime)
                ModelState.AddModelError("", $"{day.DayLabel} günü bitiş saati başlangıçtan sonra olmalı.");
            else if (clinic is not null && (day.StartTime < clinic.OpeningTime || day.EndTime > clinic.ClosingTime))
                ModelState.AddModelError("", $"{day.DayLabel} saatleri kliniğin çalışma aralığında ({clinic.OpeningTime:HH:mm} - {clinic.ClosingTime:HH:mm}) olmalı.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (ModelState.IsValid && vet.UserId == null && !string.IsNullOrWhiteSpace(model.AccountEmail))
            vet.UserId = await LinkAccountAsync(model, ct);
        if (!ModelState.IsValid)
        {
            await LoadLookupsAsync(model.ClinicId, ct);
            return View("Form", model);
        }

        vet.ClinicId = model.ClinicId;
        vet.FullName = model.FullName.Trim();
        vet.Title = (model.Title ?? "").Trim();
        vet.Specialties = model.Specialties.Trim();
        vet.Phone = model.Phone?.Trim();
        vet.Biography = model.Biography?.Trim();
        vet.IsActive = model.IsActive;

        // Yalnızca seçilen kliniğin hizmetleri hekime bağlanabilir.
        var validIds = await db.ServiceItems.Where(s => s.ClinicId == model.ClinicId && model.SelectedServiceIds.Contains(s.Id))
            .Select(s => s.Id).ToListAsync(ct);
        db.VeterinarianServices.RemoveRange(vet.VeterinarianServices.Where(v => !validIds.Contains(v.ServiceItemId)).ToList());
        foreach (var serviceId in validIds.Except(vet.VeterinarianServices.Select(v => v.ServiceItemId)).ToList())
            vet.VeterinarianServices.Add(new VeterinarianService { ServiceItemId = serviceId });

        foreach (var day in days)
        {
            var row = vet.Availabilities.FirstOrDefault(d => d.DayOfWeek == day.DayOfWeek);
            if (row is null) { row = new VetAvailability { DayOfWeek = day.DayOfWeek }; vet.Availabilities.Add(row); }
            row.StartTime = day.StartTime;
            row.EndTime = day.EndTime;
            row.IsAvailable = day.IsAvailable;
        }

        if (id == null) db.Veterinarians.Add(vet);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["SuccessMessage"] = "Hekim bilgileri, hizmetler ve çalışma saatleri kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> LinkAccountAsync(VeterinarianFormViewModel model, CancellationToken ct)
    {
        var email = model.AccountEmail!.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
        {
            if (await db.Veterinarians.AnyAsync(v => v.UserId == user.Id, ct))
                ModelState.AddModelError(nameof(model.AccountEmail), "Bu hesap başka bir hekime bağlı.");
            if (await userManager.IsInRoleAsync(user, RoleNames.Admin))
                ModelState.AddModelError(nameof(model.AccountEmail), "Yönetici hesabı hekime bağlanamaz.");
            if (!ModelState.IsValid) return null;
        }
        else
        {
            var password = model.AccountPassword?.Trim();
            if (password is null || password.Length < 4)
            {
                ModelState.AddModelError(nameof(model.AccountPassword), "Yeni hesap için en az 4 karakterli bir şifre girin.");
                return null;
            }
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = $"{model.Title.Trim()} {model.FullName.Trim()}" };
            if (!(await userManager.CreateAsync(user, password)).Succeeded)
            {
                ModelState.AddModelError("", "Hesap oluşturulamadı. E-posta adresini ve şifreyi kontrol edin.");
                return null;
            }
        }
        if (!await userManager.IsInRoleAsync(user, RoleNames.Veterinarian) && !(await userManager.AddToRoleAsync(user, RoleNames.Veterinarian)).Succeeded)
            ModelState.AddModelError("", "Hesaba veteriner rolü verilemedi.");
        return user.Id;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var vet = await db.Veterinarians.FindAsync([id], ct);
        if (vet is null) return NotFound();
        try
        {
            db.Veterinarians.Remove(vet);
            await db.SaveChangesAsync(ct);
            TempData["SuccessMessage"] = "Veteriner hekim kaydı silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Randevu kaydı bulunan hekim silinemez; durumu Pasif yapabilirsiniz.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(int? clinicId, CancellationToken ct)
    {
        ViewBag.Clinics = new SelectList(await db.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct), "Id", "Name", clinicId);
        ViewBag.AllServices = await db.ServiceItems.AsNoTracking().Include(s => s.Clinic)
            .Where(s => s.IsActive).OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Name).ToListAsync(ct);
    }
}
