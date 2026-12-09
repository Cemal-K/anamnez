using System.Security.Claims;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs;
using Anamnez.Web.Services.Interfaces;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Anamnez.Web.Controllers;

[Authorize(Roles = $"{RoleNames.Veterinarian},{RoleNames.Admin}")]
public sealed class VetPanelController : Controller
{
    private readonly IAppointmentService _appointmentService;

    public VetPanelController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken cancellationToken)
    {
        var items = await _appointmentService.GetAppointmentsForVeterinarianUserAsync(
            GetUserId(),
            status,
            cancellationToken);

        ViewBag.SelectedStatus = status;
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(
        int id,
        bool approve,
        string? decisionReason,
        CancellationToken cancellationToken)
    {
        var result = await _appointmentService.DecideAppointmentAsync(
            id,
            approve,
            decisionReason,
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

    [HttpGet]
    public async Task<IActionResult> Complete(int id, CancellationToken cancellationToken)
    {
        var (status, appt) = await _appointmentService.GetAppointmentDetailAsync(
            id,
            GetUserId(),
            User.IsInRole(RoleNames.Admin),
            User.IsInRole(RoleNames.Veterinarian),
            cancellationToken);

        if (status == ResourceAccessStatus.NotFound)
        {
            return NotFound();
        }

        if (status == ResourceAccessStatus.Forbidden)
        {
            return Forbid();
        }

        ViewBag.Appointment = appt!;
        return View(new CompleteAppointmentViewModel
        {
            AppointmentId = appt!.Id,
            ExaminationNote = appt.ExaminationNote ?? string.Empty
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(CompleteAppointmentViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var (_, appt) = await _appointmentService.GetAppointmentDetailAsync(
                model.AppointmentId,
                GetUserId(),
                User.IsInRole(RoleNames.Admin),
                User.IsInRole(RoleNames.Veterinarian),
                cancellationToken);
            ViewBag.Appointment = appt;
            return View(model);
        }

        var result = await _appointmentService.CompleteAppointmentWithNoteAsync(
            model.AppointmentId,
            model.ExaminationNote,
            model.VaccineName,
            model.NextVaccineDueDate,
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

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Oturum kullanıcısı bulunamadı.");
}
