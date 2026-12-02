using Microsoft.EntityFrameworkCore;

namespace PAW.DataAccess.Dashboard;

/// <summary>
/// Prepara la base al arrancar la API: aplica migraciones (o crea la base si todavía no hay
/// migraciones) y crea/actualiza el procedimiento almacenado de estadísticas.
/// </summary>
public static class DashboardDatabaseInitializer
{
    public const string StatsProcedureSql = """
        CREATE OR ALTER PROCEDURE dbo.sp_GetFavoriteStats
            @UserId NVARCHAR(450)
        AS
        BEGIN
            SET NOCOUNT ON;

            SELECT  f.Category              AS Category,
                    f.MediaType             AS MediaType,
                    COUNT(*)                AS Total,
                    MAX(f.SavedAt)          AS LastSavedAt
            FROM    dbo.Favorites f
            WHERE   f.UserId = @UserId
            GROUP BY f.Category, f.MediaType
            ORDER BY Total DESC, f.Category;
        END
        """;

    public static async Task InitializeAsync(DashboardDbContext db, CancellationToken ct = default)
    {
        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct); // respaldo si aún no se generó la migración

        await db.Database.ExecuteSqlRawAsync(StatsProcedureSql, ct);
    }
}
