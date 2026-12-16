using System.Security.Claims;

namespace PAW.Web.Infrastructure;

/// <summary>
/// Roles de la aplicación. Registrarse NO da permiso para modificar datos:
///  - Lector: rol por defecto al crear cuenta. Solo puede ver y descargar.
///  - Editor: puede guardar/quitar favoritos, guardar el mix e importar JSON.
///  - Admin: todo lo anterior + administrar usuarios y roles.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Editor = "Editor";
    public const string Lector = "Lector";

    public static readonly string[] All = [Admin, Editor, Lector];

    /// <summary>Nombre de la política que protege toda acción que modifica la base de datos.</summary>
    public const string CanModifyPolicy = "PuedeModificar";

    public static bool CanModify(ClaimsPrincipal user) => user.IsInRole(Admin) || user.IsInRole(Editor);

    public static string Describe(string role) => role switch
    {
        Admin => "Administra usuarios y roles; puede modificar todo.",
        Editor => "Puede guardar, quitar e importar favoritos.",
        _ => "Solo lectura: puede ver y descargar."
    };
}
