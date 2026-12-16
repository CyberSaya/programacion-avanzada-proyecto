using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PAW.Web.Infrastructure;
using PAW.Web.Models;

namespace PAW.Web.Controllers;

/// <summary>Registro, inicio y cierre de sesión con ASP.NET Identity.</summary>
public class AccountController(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    ILogger<AccountController> logger) : ControllerBase
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded) return RedirectToLocal(model.ReturnUrl);

            ModelState.AddModelError(string.Empty, result.IsLockedOut
                ? "La cuenta quedó bloqueada unos minutos por varios intentos fallidos."
                : "Correo o contraseña incorrectos.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al iniciar sesión");
            ModelState.AddModelError(string.Empty, "No se pudo conectar con la base de datos. Verifique que SQL Server esté corriendo y que PAW.API haya creado PawDashboardDB.");
        }
        return View(model);
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null) => View(new RegisterViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            var user = new IdentityUser { UserName = model.Email, Email = model.Email };
            var result = await userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                // Toda cuenta nueva entra como Lector: puede ver, pero no modificar.
                // Un Admin le asigna Editor desde "Usuarios" si corresponde.
                await userManager.AddToRoleAsync(user, AppRoles.Lector);
                await signInManager.SignInAsync(user, isPersistent: false);
                TempData["Message"] = "Cuenta creada. Por ahora es de solo lectura: un administrador debe darte el rol Editor para guardar o importar.";
                return RedirectToLocal(model.ReturnUrl);
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, Translate(error));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al registrar usuario");
            ModelState.AddModelError(string.Empty, "No se pudo conectar con la base de datos. Verifique que SQL Server esté corriendo y que PAW.API haya creado PawDashboardDB.");
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Dashboard");

    /// <summary>Los mensajes de Identity vienen en inglés: se traducen los más comunes.</summary>
    private static string Translate(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Ya existe una cuenta con ese correo.",
        "PasswordTooShort" => "La contraseña es muy corta.",
        "PasswordRequiresDigit" => "La contraseña debe tener al menos un número.",
        "InvalidEmail" => "El correo no es válido.",
        _ => error.Description
    };
}
