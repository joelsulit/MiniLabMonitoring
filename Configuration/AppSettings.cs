using System.Text.Json;
using Npgsql;

namespace MiniLabMonitoring.Configuration;

/// <summary>
/// Reads connection settings from appsettings.json. Environment variables (PLV_DB_HOST, PLV_DB_PORT,
/// PLV_DB_NAME, PLV_DB_USER, PLV_DB_PASSWORD, PLV_SETUP_CODE) override the file, so no credentials
/// ever need to live in source code.
/// </summary>
public static class AppSettings
{
    public static string ConnectionString { get; private set; } = "";
    public static string SetupCode { get; private set; } = "";
    public static string AttachmentFolder { get; private set; } = "";

    public static void Load()
    {
        string host = "localhost", database = "plv_ceit_equipment_monitoring", user = "postgres", password = "", setup = "";
        string sslMode = "Prefer";
        int port = 5432;

        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (File.Exists(path))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (root.TryGetProperty("Database", out var db))
            {
                host = Str(db, "Host", host);
                database = Str(db, "Database", database);
                user = Str(db, "Username", user);
                password = Str(db, "Password", password);
                sslMode = Str(db, "SslMode", sslMode);
                if (db.TryGetProperty("Port", out var p) && p.TryGetInt32(out int portValue)) port = portValue;
            }
            if (root.TryGetProperty("Setup", out var s)) setup = Str(s, "Code", setup);
        }

        host = Env("PLV_DB_HOST", host);
        database = Env("PLV_DB_NAME", database);
        user = Env("PLV_DB_USER", user);
        password = Env("PLV_DB_PASSWORD", password);
        setup = Env("PLV_SETUP_CODE", setup);
        sslMode = Env("PLV_DB_SSLMODE", sslMode);
        if (int.TryParse(Environment.GetEnvironmentVariable("PLV_DB_PORT"), out int envPort)) port = envPort;

        ConnectionString = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = port,
            Database = database,
            Username = user,
            Password = password,
            SslMode = Enum.TryParse<SslMode>(sslMode, true, out var parsedMode) ? parsedMode : SslMode.Prefer,
            Timeout = 15,
            CommandTimeout = 30
        }.ConnectionString;

        SetupCode = setup;
        AttachmentFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PLV-CEIT-LabMonitoring", "Attachments");
    }

    private static string Str(JsonElement e, string name, string fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    private static string Env(string name, string fallback)
    {
        string? v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }
}
