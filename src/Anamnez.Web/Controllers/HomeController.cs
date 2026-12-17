using System.Diagnostics;
using Anamnez.Web.Data;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Controllers;

public sealed class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clinics = await _db.Clinics
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Include(c => c.Services.Where(s => s.IsActive))
            .Include(c => c.Veterinarians.Where(v => v.IsActive))
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        return View(clinics);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext?.TraceIdentifier
        });
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HttpStatus(int code)
    {
        Response.StatusCode = code is >= 400 and <= 599 ? code : StatusCodes.Status404NotFound;
        ViewBag.StatusCode = Response.StatusCode;
        return View("StatusCode");
    }
}
