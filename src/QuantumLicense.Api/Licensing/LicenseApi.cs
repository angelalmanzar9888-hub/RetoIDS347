using System.Text;
using System.Text.Json;

namespace QuantumLicense.Api.Licensing;

public static class LicenseApi
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static void MapLicenseApi(this WebApplication app)
    {
        var group = app.MapGroup("/api/licensing");

        group.MapGet("/dashboard", async (LicenseService licenses) =>
        {
            return Results.Json(await licenses.GetDashboardAsync());
        });

        group.MapGet("/applications", async (LicenseService licenses) =>
        {
            return Results.Json(await licenses.GetApplicationsAsync());
        });

        group.MapGet("/customers", async (LicenseService licenses) =>
        {
            return Results.Json(await licenses.GetCustomersAsync());
        });

        group.MapGet("/licenses", async (LicenseService licenses) =>
        {
            return Results.Json(await licenses.GetLicensesAsync());
        });

        group.MapGet("/licenses/{licenseId}", async (string licenseId, LicenseService licenses) =>
        {
            var detail = await licenses.GetLicenseDetailAsync(licenseId);
            return detail is null ? Results.NotFound() : Results.Json(detail);
        });

        group.MapGet("/validations", async (LicenseService licenses) =>
        {
            return Results.Json(await licenses.GetValidationsAsync());
        });

        group.MapPost("/licenses", async (GenerateLicenseRequest request, LicenseService licenses) =>
        {
            var result = await licenses.GenerateLicenseAsync(request);
            return Results.Json(new
            {
                license = result.License,
                document = result.Document,
                fileName = $"{result.License.Id}.lic"
            });
        });

        group.MapGet("/licenses/{licenseId}/file", async (string licenseId, LicenseService licenses) =>
        {
            var document = await licenses.GetLicenseDocumentAsync(licenseId);
            if (document is null)
            {
                return Results.NotFound();
            }

            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(document, JsonOptions));
            return Results.File(bytes, "application/json", $"{licenseId}.lic");
        });

        group.MapPost("/licenses/{licenseId}/cancel", async (string licenseId, CancelLicenseRequest request, LicenseService licenses) =>
        {
            var cancelled = await licenses.CancelLicenseAsync(licenseId, request.Reason);
            return cancelled ? Results.Ok(new { cancelled = true }) : Results.NotFound();
        });

        group.MapPost("/validate", async (HttpRequest request, LicenseService licenses) =>
        {
            var hardwareHash = request.Query["hardwareHash"].FirstOrDefault();
            var licenseJson = await ReadLicenseJsonAsync(request);
            if (string.IsNullOrWhiteSpace(licenseJson))
            {
                return Results.BadRequest(new { valid = false, reason = "missing_license" });
            }

            return Results.Json(await licenses.ValidateLicenseAsync(licenseJson, hardwareHash));
        });

        group.MapGet("/redirect/{licenseId}", async (string licenseId, LicenseService licenses) =>
        {
            var url = await licenses.GetRedirectUrlAsync(licenseId);
            return Results.Redirect(url);
        });
    }

    private static async Task<string> ReadLicenseJsonAsync(HttpRequest request)
    {
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync();
            var file = form.Files["license"] ?? form.Files.FirstOrDefault();
            if (file is null)
            {
                return form["license"].FirstOrDefault() ?? "";
            }

            using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }

        using var bodyReader = new StreamReader(request.Body, Encoding.UTF8);
        return await bodyReader.ReadToEndAsync();
    }
}
