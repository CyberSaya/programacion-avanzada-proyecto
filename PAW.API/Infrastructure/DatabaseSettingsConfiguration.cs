using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;

namespace PAW.API.Infrastructure;

/// <summary>
/// Cifra y descifra los secrets de la tabla Settings con ASP.NET Data Protection.
/// En Windows las llaves quedan en %LOCALAPPDATA%\ASP.NET\DataProtection-Keys protegidas con
/// DPAPI (fuera del repo). Si se pierden, los secrets guardados ya no se pueden leer y el
/// Admin solo tiene que volver a guardarlos.
/// </summary>
public static class SettingsProtector
{
    private static readonly IDataProtector Protector =
        DataProtectionProvider.Create("MediaHub").CreateProtector("Settings.ApiKeys.v1");

    public static string Protect(string value) => Protector.Protect(value);

    public static bool TryUnprotect(string value, out string result)
    {
        try
        {
            result = Protector.Unprotect(value);
            return true;
        }
        catch (CryptographicException)
        {
            result = string.Empty;
            return false;
        }
    }

    /// <summary>••••1234 (solo los últimos 4 si el valor es largo). Nunca devuelve el valor completo.</summary>
    public static string Mask(string value) =>
        value.Length > 8 ? $"••••{value[^4..]}" : "••••";
}

/// <summary>
/// Fuente de configuración que lee la tabla Settings. Se agrega al final de builder.Configuration,
/// así un secret guardado en la base tiene prioridad sobre User Secrets / appsettings, y si no
/// existe en la base se sigue usando el de User Secrets como siempre.
/// Los conectores no cambian: siguen leyendo configuration["ApiKeys:Giphy"].
/// Por seguridad solo se cargan llaves bajo "ApiKeys:" (la base no puede pisar la cadena de
/// conexión ni la llave interna).
/// </summary>
public class DatabaseSettingsSource(string? connectionString) : IConfigurationSource
{
    public const string Prefix = "ApiKeys:";

    public DatabaseSettingsProvider? Provider { get; private set; }

    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        Provider = new DatabaseSettingsProvider(connectionString);

    /// <summary>Vuelve a leer la tabla (después de guardar o borrar un secret).</summary>
    public void Reload() => Provider?.Reload();
}

public class DatabaseSettingsProvider(string? connectionString) : ConfigurationProvider
{
    /// <summary>Llaves que están en la base pero no se pudieron descifrar.</summary>
    public IReadOnlyCollection<string> UnreadableKeys { get; private set; } = Array.Empty<string>();

    public override void Load()
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var unreadable = new List<string>();

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            try
            {
                // Timeout corto: si SQL Server no está corriendo, la API no se queda 15 s esperando al arrancar.
                var builder = new SqlConnectionStringBuilder(connectionString) { ConnectTimeout = 5 };
                using var connection = new SqlConnection(builder.ConnectionString);
                connection.Open();
                using var command = new SqlCommand(
                    "IF OBJECT_ID(N'dbo.Settings', N'U') IS NOT NULL SELECT [Key], [Value] FROM dbo.Settings", connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var key = reader.GetString(0);
                    if (!key.StartsWith(DatabaseSettingsSource.Prefix, StringComparison.OrdinalIgnoreCase)) continue;

                    if (SettingsProtector.TryUnprotect(reader.GetString(1), out var value))
                        data[key] = value;
                    else
                        unreadable.Add(key);
                }
            }
            catch (SqlException)
            {
                // La base todavía no existe (primer arranque): se usa User Secrets / appsettings.
                // DashboardDatabaseInitializer la crea y luego Program.cs llama a Reload().
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                // Cadena de conexión inválida: mismo caso, se sigue con User Secrets / appsettings.
            }
        }

        Data = data;
        UnreadableKeys = unreadable;
    }

    public void Reload()
    {
        Load();
        OnReload();
    }
}
