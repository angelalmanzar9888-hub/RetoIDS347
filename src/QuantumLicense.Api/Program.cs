using QuantumLicense.Api.Licensing;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<CryptoManager>();
builder.Services.AddSingleton<JsonLicenseStore>();
builder.Services.AddSingleton<LicenseService>();

var app = builder.Build();

var defaultFiles = new DefaultFilesOptions();
defaultFiles.DefaultFileNames.Clear();
defaultFiles.DefaultFileNames.Add("index.html");
defaultFiles.DefaultFileNames.Add("license.html");

app.UseDefaultFiles(defaultFiles);
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new
{
    ok = true,
    service = "QuantumLicense.Api",
    utc = DateTimeOffset.UtcNow
}));

app.MapLicenseApi();

app.Run();
