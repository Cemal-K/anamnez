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
public sealed class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;

    public DashboardController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var completedPrices = await _db.Appointments
            .AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Completed)
            .Select(a => a.Price)
            .ToListAsync(cancellationToken);

        var recent = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.ServiceItem)
            .OrderByDescending(a => a.StartAt)
            .Take(8)
            .ToListAsync(cancellationToken);

        var vm = new AdminDashboardViewModel
        {
            ClinicCount = await _db.Clinics.CountAsync(cancellationToken),
            ServiceCount = await _db.ServiceItems.CountAsync(cancellationToken),
            VeterinarianCount = await _db.Veterinarians.CountAsync(cancellationToken),
            PetCount = await _db.Pets.CountAsync(cancellationToken),
            PendingAppointmentCount = await _db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending, cancellationToken),
            CompletedRevenue = completedPrices.Sum(),
            RecentAppointments = recent
        };

        return View(vm);
    }
}
