using System.Security.Claims;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Implementations;
using Anamnez.Web.Services.Interfaces;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class AppointmentsController(ApplicationDbContext db, IAppointmentService appointmentService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken cancellationToken)
    {
        var query = db.Appointments.AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet).ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem)
            .AsQueryable();

        if (status.HasValue && Enum.IsDefined(status.Value))
            query = query.Where(a => a.Status == status.Value);

        var list = await query
            .OrderByDescending(a => a.StartAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        ViewBag.SelectedStatus = status;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.AsNoTracking()
            .Include(a => a.Pet).ThenInclude(p => p!.Owner)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (appointment is null) return NotFound();

        var vm = new AdminEditAppointmentViewModel
        {
            Id = appointment.Id,
            PetDisplay = $"{appointment.Pet?.Name} ({appointment.Pet?.Species} - {appointment.Pet?.Owner?.FullName})",
            CurrentStatusLabel = PetService.FormatAppointmentStatus(appointment.Status),
            ServiceItemId = appointment.ServiceItemId,
            VeterinarianId = appointment.VeterinarianId,
            Date = DateOnly.FromDateTime(appointment.StartAt),
            Time = TimeOnly.FromDateTime(appointment.StartAt),
            OwnerNote = appointment.OwnerNote
        };

        await vm.LoadOptionsAsync(db, cancellationToken);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminEditAppointmentViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest();

        if (!ModelState.IsValid)
        {
            await model.LoadOptionsAsync(db, cancellationToken);
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await appointmentService.RescheduleAppointmentAsync(id, model.ServiceItemId,
            model.VeterinarianId, model.Date.ToDateTime(model.Time), model.OwnerNote, userId, isAdmin: true,
            cancellationToken);
        if (result.AccessStatus == ResourceAccessStatus.NotFound) return NotFound();

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await model.LoadOptionsAsync(db, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, AppointmentStatus status, string? note,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(status) || status is not (AppointmentStatus.Approved or AppointmentStatus.Rejected))
        {
            TempData["ErrorMessage"] = "Yalnızca 'Bekliyor' durumundaki randevular onaylanabilir veya reddedilebilir.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await appointmentService.DecideAppointmentAsync(id,
            approve: status == AppointmentStatus.Approved, decisionReason: note, callerUserId: userId,
            isAdmin: true, cancellationToken);
        if (result.AccessStatus == ResourceAccessStatus.NotFound) return NotFound();

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.FindAsync([id], cancellationToken);
        if (appointment is null) return NotFound();
        if (appointment.Status == AppointmentStatus.Completed)
        {
            TempData["ErrorMessage"] = "Tamamlanan muayene ve ciro kaydı silinemez.";
            return RedirectToAction(nameof(Index));
        }

        db.Appointments.Remove(appointment);
        await db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }
}
