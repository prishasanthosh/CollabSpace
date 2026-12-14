using System.Text.Json;

namespace CollabSpace.Util;

public static class PropertyUtil
{
    public static string GetPropertyString()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path))
            path = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
        if (!File.Exists(path))
            throw new InvalidOperationException("appsettings.json was not found.");

        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement db = json.RootElement.GetProperty("Database");
        string server = db.GetProperty("Server").GetString()!;
        string name = db.GetProperty("DatabaseName").GetString()!;
        string user = db.GetProperty("Username").GetString()!;
        string password = db.GetProperty("Password").GetString()!;
        int port = db.GetProperty("Port").GetInt32();

        return $"Server={server},{port};Database={name};User Id={user};Password={password};Encrypt=True;TrustServerCertificate=True";
    }
}
