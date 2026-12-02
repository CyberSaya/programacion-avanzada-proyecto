using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PAW.DataAccess.Dashboard;

/// <summary>
/// Lo usa solo la herramienta de EF (dotnet ef / Add-Migration) en tiempo de diseño,
/// para poder crear migraciones con PAW.DataAccess como proyecto de inicio.
/// En ejecución, la cadena de conexión sale de appsettings.json (ConnectionStrings:DashboardDb).
/// </summary>
public class DashboardDbContextFactory : IDesignTimeDbContextFactory<DashboardDbContext>
{
    public const string DefaultConnection =
        "Server=localhost\\SQLEXPRESS;Database=PawDashboardDB;Trusted_Connection=True;TrustServerCertificate=True;";

    public DashboardDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("PAW_DASHBOARD_DB") ?? DefaultConnection;
        var options = new DbContextOptionsBuilder<DashboardDbContext>()
            .UseSqlServer(connection)
            .Options;
        return new DashboardDbContext(options);
    }
}
