using System.Security.Claims;
using System.Text.Json;
using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Controllers;

[Authorize]
public sealed class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public AppointmentsController(
        IAppointmentService appointmentService,
        ApplicationDbContext db,
        IDateTimeProvider clock)
    {
        _appointmentService = appointmentService;
        _db = db;
        _clock = clock;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var items = await _appointmentService.GetAppointmentsForMemberAsync(GetUserId(), cancellationToken: cancellationToken);
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var (status, item) = await _appointmentService.GetAppointmentDetailAsync(
            id,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            User.IsInRole(RoleNames.Veterinarian),
            cancellationToken);

        return status switch
        {
            ResourceAccessStatus.NotFound => NotFound(),
            ResourceAccessStatus.Forbidden => Forbid(),
            _ => View(item!)
        };
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var nextDay = _clock.TodayLocal.AddDays(1);
        if (nextDay.DayOfWeek == DayOfWeek.Sunday)
        {
            nextDay = nextDay.AddDays(1);
        }

        var vm = new BookAppointmentViewModel
        {
            Date = nextDay,
            Time = new TimeOnly(10, 0)
        };

        await PopulateLookupsAsync(vm, cancellationToken);
        return View(vm);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookAppointmentViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model, cancellationToken);
            return View(model);
        }

        var startAt = model.Date.ToDateTime(model.Time);
        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentCommand(
                model.PetId,
                model.ServiceItemId,
                model.VeterinarianId,
                startAt,
                model.OwnerNote),
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        if (result.AccessStatus == ResourceAccessStatus.Forbidden)
        {
            return Forbid();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateLookupsAsync(model, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Appointment!.Id });
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.CancelAppointmentAsync(
            id,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            cancellationToken);

        if (result.AccessStatus == ResourceAccessStatus.Forbidden)
        {
            return Forbid();
        }

        if (result.AccessStatus == ResourceAccessStatus.NotFound)
        {
            return NotFound();
        }

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLookupsAsync(BookAppointmentViewModel model, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var isAdmin = User.IsInRole(RoleNames.Admin);

        var pets = await _db.Pets
            .AsNoTracking()
            .Where(p => isAdmin || p.OwnerId == userId)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, Label = $"{p.Name} ({p.Species} - {p.Breed})" })
            .ToListAsync(cancellationToken);

        var services = await _db.ServiceItems
            .AsNoTracking()
            .Where(s => s.IsActive && s.Clinic!.IsActive)
            .Include(s => s.Clinic)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .Select(s => new
            {
                s.Id,
                s.ClinicId,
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

        ViewBag.Pets = new SelectList(pets, "Id", "Label", model.PetId);
        ViewBag.Services = new SelectList(services, "Id", "Label", model.ServiceItemId);
        ViewBag.Veterinarians = new SelectList(vets, "Id", "Label", model.VeterinarianId);
        ViewBag.ServiceVetMapJson = JsonSerializer.Serialize(serviceToVets);
        ViewBag.HasAnyPets = pets.Count > 0;
    }

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Oturum kullanıcısı bulunamadı.");
}
