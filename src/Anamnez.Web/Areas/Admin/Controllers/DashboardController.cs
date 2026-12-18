using Anamnez.Web.Data;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class DashboardController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var completedPrices = await db.Appointments.AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Completed)
            .Select(a => a.Price)
            .ToListAsync(cancellationToken);

        var recent = await db.Appointments.AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet).ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem)
            .OrderByDescending(a => a.StartAt)
            .Take(8)
            .ToListAsync(cancellationToken);

        var vm = new AdminDashboardViewModel
        {
            ClinicCount = await db.Clinics.CountAsync(cancellationToken),
            ServiceCount = await db.ServiceItems.CountAsync(cancellationToken),
            VeterinarianCount = await db.Veterinarians.CountAsync(cancellationToken),
            PetCount = await db.Pets.CountAsync(cancellationToken),
            PendingAppointmentCount = await db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending, cancellationToken),
            CompletedRevenue = completedPrices.Sum(),
            RecentAppointments = recent
        };

        return View(vm);
    }
}
