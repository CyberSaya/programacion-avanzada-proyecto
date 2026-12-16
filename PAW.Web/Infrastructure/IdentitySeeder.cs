using Microsoft.AspNetCore.Identity;

namespace PAW.Web.Infrastructure;

/// <summary>
/// Se ejecuta al arrancar el Web:
///  1. Crea los roles Admin, Editor y Lector si no existen.
///  2. Crea el usuario administrador inicial con los datos de "AdminSeed" (User Secrets o appsettings).
///  3. Pasa a Lector cualquier cuenta que haya quedado sin rol (por ejemplo, las creadas antes de este cambio).
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var adminEmail = configuration["AdminSeed:Email"];
        var adminPassword = configuration["AdminSeed:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("No hay AdminSeed:Email / AdminSeed:Password configurados: no se creó el administrador inicial.");
        }
        else
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                admin = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
                var created = await userManager.CreateAsync(admin, adminPassword);
                if (!created.Succeeded)
                {
                    logger.LogError("No se pudo crear el administrador: {Errors}",
                        string.Join(" ", created.Errors.Select(e => e.Description)));
                    admin = null;
                }
            }

            if (admin is not null && !await userManager.IsInRoleAsync(admin, AppRoles.Admin))
                await userManager.AddToRoleAsync(admin, AppRoles.Admin);
        }

        // Cuentas sin ningún rol → Lector (nadie queda con permisos "por accidente").
        foreach (var user in userManager.Users.ToList())
        {
            if ((await userManager.GetRolesAsync(user)).Count == 0)
                await userManager.AddToRoleAsync(user, AppRoles.Lector);
        }
    }
}
