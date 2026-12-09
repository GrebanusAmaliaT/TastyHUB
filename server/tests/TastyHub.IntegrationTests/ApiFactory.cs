using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace TastyHub.IntegrationTests;

/// <summary>
/// Pornește API-ul real (în memorie) pe o bază PostgreSQL de test (implicit tastyhub_test pe localhost),
/// recreată la fiecare rulare și populată cu seed-ul de demo (aceleași conturi și rețete ca în aplicație).
/// Conexiunea se poate schimba cu variabila ConnectionStrings__Test.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "TastyHub2026";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string ConnectionString { get; } = Environment.GetEnvironmentVariable("ConnectionStrings__Test")
        ?? "Host=localhost;Port=5432;Database=tastyhub_test;Username=postgres;Password=postgres";
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "tastyhub-it-" + Guid.NewGuid().ToString("N")[..8]);

    public ApiFactory()
    {
        DropDatabase();
    }

    private void DropDatabase()
    {
        var b = new NpgsqlConnectionStringBuilder(ConnectionString);
        var db = b.Database!;
        b.Database = "postgres";
        using var conn = new NpgsqlConnection(b.ConnectionString);
        conn.Open();
        using (var kill = conn.CreateCommand())
        {
            kill.CommandText = $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{db}' AND pid <> pg_backend_pid()";
            kill.ExecuteNonQuery();
        }
        using var drop = conn.CreateCommand();
        drop.CommandText = $"DROP DATABASE IF EXISTS \"{db}\"";
        drop.ExecuteNonQuery();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        // UseSetting (nu ConfigureAppConfiguration): Program.cs citește configurația imediat, la construirea serviciilor.
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Images:Path", Path.Combine(tempDir, "images"));
        builder.UseSetting("Smtp:DevOutbox", Path.Combine(tempDir, "mail"));
        builder.UseSetting("Seed:Enabled", "true");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }

    public HttpClient Anonymous() => CreateClient();

    public async Task<HttpClient> LoginAsync(string userOrEmail, string password = Password)
    {
        var email = userOrEmail.Contains('@') ? userOrEmail : $"{userOrEmail}@tastyhub.ro";
        var c = CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email, password });
        r.EnsureSuccessStatusCode();
        var body = await r.Content.ReadFromJsonAsync<JsonElement>(Json);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return c;
    }

    public async Task<HttpClient> RegisterAsync(string name)
    {
        var email = $"{name.ToLowerInvariant()}.{Guid.NewGuid().ToString("N")[..6]}@test.ro";
        var c = CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/register", new { email, password = "parola2026", displayName = name, gdprConsent = true });
        r.EnsureSuccessStatusCode();
        var body = await r.Content.ReadFromJsonAsync<JsonElement>(Json);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return c;
    }

    public NpgsqlConnection OpenDb()
    {
        _ = Services; // pornește aplicația (migrare + seed) înainte de accesul direct la bază
        var c = new NpgsqlConnection(ConnectionString);
        c.Open();
        return c;
    }

    public async Task<int> IngredientIdAsync(string name)
    {
        await using var db = OpenDb();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id FROM ingredients WHERE name = @n";
        cmd.Parameters.AddWithValue("n", name);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<object?> ScalarAsync(string sql)
    {
        await using var db = OpenDb();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return await cmd.ExecuteScalarAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(tempDir, true); } catch { /* ignorăm */ }
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

public static class HttpExtensions
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text)) return default;
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    public static async Task<JsonElement> GetJsonAsync(this HttpClient c, string url)
    {
        var r = await c.GetAsync(url);
        Assert.True(r.IsSuccessStatusCode, $"GET {url} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return await r.JsonAsync();
    }

    public static async Task<JsonElement> PostOkAsync(this HttpClient c, string url, object? body = null)
    {
        var r = await c.PostAsJsonAsync(url, body ?? new { });
        Assert.True(r.IsSuccessStatusCode, $"POST {url} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return await r.JsonAsync();
    }
}
