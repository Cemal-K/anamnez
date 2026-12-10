using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class ReportsController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly ApplicationDbContext _db;

    public ReportsController(IAppointmentService appointmentService, ApplicationDbContext db)
    {
        _appointmentService = appointmentService;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? clinicId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        var clinics = await _db.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);
        ViewBag.Clinics = new SelectList(clinics, "Id", "Name", clinicId);
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

        var rows = await _appointmentService.GetServiceRevenueReportAsync(clinicId, fromDate, toDate, cancellationToken);
        return View(rows);
    }
}
