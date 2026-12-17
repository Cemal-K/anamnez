using System.Security.Claims;
using System.Text.Json;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Implementations;
using Anamnez.Web.Services.Interfaces;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(ApplicationDbContext db, IAppointmentService appointmentService)
    {
        _db = db;
        _appointmentService = appointmentService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken cancellationToken)
    {
        var query = _db.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem)
            .AsQueryable();

        if (status.HasValue && Enum.IsDefined(status.Value))
        {
            query = query.Where(a => a.Status == status.Value);
        }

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
        var appointment = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (appointment is null)
        {
            return NotFound();
        }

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

        await PopulateEditLookupsAsync(vm, cancellationToken);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminEditAppointmentViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await PopulateEditLookupsAsync(model, cancellationToken);
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _appointmentService.RescheduleAppointmentAsync(
            id,
            model.ServiceItemId,
            model.VeterinarianId,
            model.Date.ToDateTime(model.Time),
            model.OwnerNote,
            userId,
            isAdmin: true,
            cancellationToken);

        if (result.AccessStatus == ResourceAccessStatus.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateEditLookupsAsync(model, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        AppointmentStatus status,
        string? note,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(status) || status is not (AppointmentStatus.Approved or AppointmentStatus.Rejected))
        {
            TempData["ErrorMessage"] = "Yalnızca 'Bekliyor' durumundaki randevular onaylanabilir veya reddedilebilir.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _appointmentService.DecideAppointmentAsync(
            id,
            approve: status == AppointmentStatus.Approved,
            decisionReason: note,
            callerUserId: userId,
            isAdmin: true,
            cancellationToken);

        if (result.AccessStatus == ResourceAccessStatus.NotFound)
        {
            return NotFound();
        }

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var appointment = await _db.Appointments.FindAsync([id], cancellationToken);
        if (appointment is null)
        {
            return NotFound();
        }

        _db.Appointments.Remove(appointment);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateEditLookupsAsync(AdminEditAppointmentViewModel model, CancellationToken cancellationToken)
    {
        var services = await _db.ServiceItems
            .AsNoTracking()
            .Where(s => s.IsActive && s.Clinic!.IsActive)
            .Include(s => s.Clinic)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .Select(s => new
            {
                s.Id,
                Label = $"{s.Clinic!.Name} · {s.Name} ({s.DurationMinutes} dk · {s.Price:N0} TL)"
            })
            .ToListAsync(cancellationToken);

        var vets = await _db.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive && v.Clinic!.IsActive)
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
            .OrderBy(v => v.Clinic!.Name)
            .ThenBy(v => v.FullName)
            .Select(v => new
            {
                v.Id,
                Label = $"{v.Title} {v.FullName} ({v.Clinic!.Name} · {v.Specialties})",
                ServiceIds = v.VeterinarianServices.Select(vs => vs.ServiceItemId).ToList()
            })
            .ToListAsync(cancellationToken);

        var serviceToVets = services.ToDictionary(
            s => s.Id,
            s => vets.Where(v => v.ServiceIds.Contains(s.Id)).Select(v => v.Id).ToList());

        ViewBag.Services = new SelectList(services, "Id", "Label", model.ServiceItemId);
        ViewBag.Veterinarians = new SelectList(vets, "Id", "Label", model.VeterinarianId);
        ViewBag.ServiceVetMapJson = JsonSerializer.Serialize(serviceToVets);
    }
}
