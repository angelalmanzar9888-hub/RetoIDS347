using System.Text.Json;

namespace QuantumLicense.Api.Licensing;

public sealed class LicensingDatabase
{
    public KeyPairDto? MasterKeyPair { get; set; }
    public List<ApplicationRecord> Applications { get; set; } = [];
    public List<CustomerRecord> Customers { get; set; } = [];
    public List<LicenseRecord> Licenses { get; set; } = [];
    public List<ValidationRecord> Validations { get; set; } = [];
    public List<AuditRecord> AuditLogs { get; set; } = [];
}

public sealed class ApplicationRecord
{
    public string Id { get; set; } = Ids.New("app");
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string DefaultSuccessUrl { get; set; } = "https://example.com/access?license={license_id}";
    public string DefaultErrorUrl { get; set; } = "https://example.com/license-error?reason={reason}";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CustomerRecord
{
    public string Id { get; set; } = Ids.New("cus");
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class LicenseRecord
{
    public string Id { get; set; } = Ids.New("lic");
    public string ApplicationId { get; set; } = "";
    public string CustomerId { get; set; } = "";
    public string Status { get; set; } = LicenseStatuses.Active;
    public string StatusReason { get; set; } = "";
    public DateTimeOffset IssuedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NotBefore { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.UtcNow.AddYears(1);
    public DateTimeOffset? CancelledAt { get; set; }
    public string Algorithm { get; set; } = CryptoManager.DefaultAlgorithm;
    public JsonElement Payload { get; set; }
    public string Signature { get; set; } = "";
}

public sealed class ValidationRecord
{
    public string Id { get; set; } = Ids.New("val");
    public string LicenseId { get; set; } = "";
    public string ApplicationId { get; set; } = "";
    public string Result { get; set; } = "";
    public string Reason { get; set; } = "";
    public string HardwareHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AuditRecord
{
    public string Id { get; set; } = Ids.New("aud");
    public string Action { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record GenerateLicenseRequest(
    string ApplicationCode,
    string ApplicationName,
    string CustomerName,
    string CustomerEmail,
    DateTimeOffset? ExpiresAt,
    string? LicenseType,
    string? HardwareHash,
    List<string>? Features,
    Dictionary<string, JsonElement>? Limits,
    Dictionary<string, JsonElement>? Claims,
    string? SuccessUrl,
    string? ErrorUrl);

public sealed record CancelLicenseRequest(string? Reason);

public sealed record SignedLicenseDocument(string Algorithm, JsonElement Payload, string Signature);

public sealed record ValidationResultDto(
    bool Valid,
    string Reason,
    string? LicenseId,
    string? ApplicationId,
    string? CustomerId,
    DateTimeOffset? ExpiresAt,
    string? Status,
    JsonElement? Payload);

public static class LicenseStatuses
{
    public const string Active = "active";
    public const string Cancelled = "cancelled";
    public const string Expired = "expired";
}

public static class Ids
{
    public static string New(string prefix)
    {
        return $"{prefix}_{Guid.NewGuid():N}";
    }
}
