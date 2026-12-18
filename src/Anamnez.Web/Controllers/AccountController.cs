using System.Security.Claims;
using Anamnez.Web.Domain.Constants;
using Anamnez.Web.Domain.Entities;
using Anamnez.Web.Services.Interfaces;
using Anamnez.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Anamnez.Web.Controllers;

public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IMcpTokenService mcpTokenService,
    IDateTimeProvider clock) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Çok fazla hatalı deneme yapıldı. Hesabınız geçici olarak 5 dakika kilitlendi.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "E-posta adresi veya şifre hatalı.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return LocalRedirect(model.ReturnUrl);

        var roles = await userManager.GetRolesAsync(user!);
        return roles.Contains(RoleNames.Admin)
            ? RedirectToAction("Index", "Dashboard", new { area = "Admin" })
            : RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegisterViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(), Email = model.Email.Trim(),
            FullName = model.FullName.Trim(), PhoneNumber = model.PhoneNumber?.Trim(), EmailConfirmed = true
        };

        var create = await userManager.CreateAsync(user, model.Password);
        if (!create.Succeeded)
        {
            var duplicate = create.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName");
            ModelState.AddModelError("", duplicate ? "Bu e-posta adresi zaten kayıtlı." : "Kayıt oluşturulamadı. Bilgilerinizi kontrol edin.");
            return View(model);
        }

        if (!(await userManager.AddToRoleAsync(user, RoleNames.Member)).Succeeded)
        {
            ModelState.AddModelError("", "Üye rolü atanamadı. Lütfen yöneticiye başvurun.");
            return View(model);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["SuccessMessage"] = "Üyeliğiniz oluşturuldu. Evcil hayvanlarınızı ekleyerek randevu alabilirsiniz.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        return View(new ProfileViewModel
        {
            FullName = user.FullName, Email = user.Email ?? "",
            Roles = (await userManager.GetRolesAsync(user)).ToList(),
            McpTokenHint = user.McpTokenHint,
            McpTokenCreatedAtUtc = user.McpTokenCreatedAtUtc is { } utc
                ? clock.ToTurkeyLocal(DateTime.SpecifyKind(utc, DateTimeKind.Utc)) : null,
            NewlyGeneratedToken = TempData["NewMcpToken"] as string,
            McpEndpointUrl = $"{Request.Scheme}://{Request.Host}/mcp"
        });
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateMcpToken()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        TempData["NewMcpToken"] = await mcpTokenService.IssueNewTokenAsync(userId, HttpContext.RequestAborted);
        TempData["SuccessMessage"] = "Yeni kişisel MCP erişim anahtarınız üretildi. Lütfen güvenli bir yere kopyalayın.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeMcpToken()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        await mcpTokenService.RevokeTokenAsync(userId, HttpContext.RequestAborted);
        TempData["SuccessMessage"] = "Kişisel MCP erişim anahtarınız iptal edildi.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
