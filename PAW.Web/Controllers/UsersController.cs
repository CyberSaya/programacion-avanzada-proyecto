using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PAW.Web.Infrastructure;
using PAW.Web.Models;

namespace PAW.Web.Controllers;

/// <summary>Administración de usuarios y roles. Solo el rol Admin puede entrar.</summary>
[Authorize(Roles = AppRoles.Admin)]
public class UsersController(UserManager<IdentityUser> userManager, ILogger<UsersController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var rows = new List<UserRoleRow>();
        foreach (var user in userManager.Users.OrderBy(u => u.Email).ToList())
        {
            var roles = await userManager.GetRolesAsync(user);
            rows.Add(new UserRoleRow
            {
                Id = user.Id,
                Email = user.Email ?? user.UserName ?? "(sin correo)",
                Role = roles.FirstOrDefault() ?? AppRoles.Lector,
                IsLockedOut = await userManager.IsLockedOutAsync(user),
                IsCurrentUser = user.Id == userManager.GetUserId(User)
            });
        }
        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        if (!AppRoles.All.Contains(role))
        {
            TempData["Error"] = "Rol no válido.";
            return RedirectToAction(nameof(Index));
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            TempData["Error"] = "El usuario no existe.";
            return RedirectToAction(nameof(Index));
        }

        // Evita que el admin se quite su propio rol y deje la aplicación sin administrador.
        if (user.Id == userManager.GetUserId(User) && role != AppRoles.Admin)
        {
            TempData["Error"] = "No puedes quitarte tu propio rol de Admin.";
            return RedirectToAction(nameof(Index));
        }

        var current = await userManager.GetRolesAsync(user);
        await userManager.RemoveFromRolesAsync(user, current);
        await userManager.AddToRoleAsync(user, role);

        // Invalida la sesión del usuario afectado para que el nuevo rol aplique de inmediato
        // (el SecurityStampValidator revisa cada minuto, ver Program.cs).
        await userManager.UpdateSecurityStampAsync(user);

        logger.LogInformation("{Admin} cambió el rol de {User} a {Role}", User.Identity?.Name, user.Email, role);
        TempData["Message"] = $"{user.Email} ahora tiene el rol {role}.";
        return RedirectToAction(nameof(Index));
    }
}
