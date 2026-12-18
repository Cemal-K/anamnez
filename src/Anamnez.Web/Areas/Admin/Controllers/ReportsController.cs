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
public sealed class ReportsController(IAppointmentService appointmentService, ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? clinicId, DateOnly? fromDate, DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        if (fromDate.HasValue && toDate.HasValue && fromDate > toDate)
            (fromDate, toDate) = (toDate, fromDate);

        var clinics = await db.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);
        ViewBag.Clinics = new SelectList(clinics, "Id", "Name", clinicId);
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

        var rows = await appointmentService.GetServiceRevenueReportAsync(clinicId, fromDate, toDate, cancellationToken);
        return View(rows);
    }
}
