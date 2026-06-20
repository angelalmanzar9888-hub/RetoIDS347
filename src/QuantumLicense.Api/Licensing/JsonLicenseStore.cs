using System.Text.Json;

namespace QuantumLicense.Api.Licensing;

public sealed class JsonLicenseStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string storePath;
    private readonly SemaphoreSlim gate = new(1, 1);

    public JsonLicenseStore(IWebHostEnvironment environment)
    {
        var directory = Path.Combine(environment.ContentRootPath, "data", "licensing");
        Directory.CreateDirectory(directory);
        storePath = Path.Combine(directory, "store.json");
    }

    public async Task<T> ReadAsync<T>(Func<LicensingDatabase, T> reader)
    {
        await gate.WaitAsync();
        try
        {
            var database = await LoadAsync();
            return reader(database);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<T> UpdateAsync<T>(Func<LicensingDatabase, T> writer)
    {
        await gate.WaitAsync();
        try
        {
            var database = await LoadAsync();
            var result = writer(database);
            await SaveAsync(database);
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<LicensingDatabase> LoadAsync()
    {
        if (!File.Exists(storePath))
        {
            return new LicensingDatabase();
        }

        await using var stream = File.OpenRead(storePath);
        return await JsonSerializer.DeserializeAsync<LicensingDatabase>(stream, JsonOptions) ?? new LicensingDatabase();
    }

    private async Task SaveAsync(LicensingDatabase database)
    {
        var tempPath = storePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, database, JsonOptions);
        }

        File.Copy(tempPath, storePath, overwrite: true);
        File.Delete(tempPath);
    }
}
