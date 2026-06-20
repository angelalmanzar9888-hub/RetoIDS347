using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace QuantumLicense.ClientValidator;

public sealed class LocalLicenseValidator
{
    private readonly string publicKeyBase64Url;

    public LocalLicenseValidator(string publicKeyBase64Url)
    {
        this.publicKeyBase64Url = publicKeyBase64Url;
    }

    public LocalValidationResult ValidateFile(string licensePath, string? hardwareHashOverride = null)
    {
        if (!File.Exists(licensePath))
        {
            return LocalValidationResult.Invalid("license_file_not_found");
        }

        return ValidateJson(File.ReadAllText(licensePath, Encoding.UTF8), hardwareHashOverride);
    }

    public LocalValidationResult ValidateJson(string licenseJson, string? hardwareHashOverride = null)
    {
        SignedLicenseDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<SignedLicenseDocument>(licenseJson, JsonOptions.Default);
        }
        catch
        {
            return LocalValidationResult.Invalid("malformed_license");
        }

        if (document is null)
        {
            return LocalValidationResult.Invalid("malformed_license");
        }

        if (!VerifySignature(document.Payload, document.Signature, document.Algorithm))
        {
            return LocalValidationResult.Invalid("bad_signature");
        }

        var now = DateTimeOffset.UtcNow;
        var notBefore = ReadDate(document.Payload, "not_before");
        var expiresAt = ReadDate(document.Payload, "expires_at");
        if (notBefore is not null && now < notBefore.Value)
        {
            return LocalValidationResult.Invalid("not_before");
        }
        if (expiresAt is not null && now >= expiresAt.Value)
        {
            return LocalValidationResult.Invalid("expired");
        }
        if (!HardwareMatches(document.Payload, hardwareHashOverride ?? HardwareFingerprint.GetHardwareHash()))
        {
            return LocalValidationResult.Invalid("hardware_mismatch");
        }

        return new LocalValidationResult(
            true,
            "valid",
            ReadString(document.Payload, "license_id"),
            ReadString(document.Payload, "application_id"),
            ReadString(document.Payload, "customer_id"),
            expiresAt);
    }

    private bool VerifySignature(JsonElement payload, string signatureBase64Url, string algorithm)
    {
        try
        {
            var parameters = algorithm.Trim().ToUpperInvariant() switch
            {
                "ML-DSA-44" or "ML_DSA_44" => MLDsaParameters.ml_dsa_44,
                "ML-DSA-87" or "ML_DSA_87" => MLDsaParameters.ml_dsa_87,
                _ => MLDsaParameters.ml_dsa_65
            };
            var publicKey = MLDsaPublicKeyParameters.FromEncoding(parameters, Base64Url.Decode(publicKeyBase64Url));
            var message = Encoding.UTF8.GetBytes(CanonicalJson.Serialize(payload));
            var signature = Base64Url.Decode(signatureBase64Url);
            var verifier = new MLDsaSigner(parameters, false);
            verifier.Init(false, publicKey);
            verifier.BlockUpdate(message, 0, message.Length);
            return verifier.VerifySignature(signature);
        }
        catch
        {
            return false;
        }
    }

    private static bool HardwareMatches(JsonElement payload, string hardwareHash)
    {
        if (!payload.TryGetProperty("hardware_binding", out var binding))
        {
            return true;
        }

        var mode = binding.TryGetProperty("mode", out var modeElement) ? modeElement.GetString() : "none";
        if (mode == "none")
        {
            return true;
        }

        var expected = binding.TryGetProperty("hardware_hash", out var hashElement) ? hashElement.GetString() : "";
        if (string.IsNullOrWhiteSpace(expected) || expected.Length != hardwareHash.Length)
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(expected)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(hardwareHash));
    }

    private static DateTimeOffset? ReadDate(JsonElement payload, string property)
    {
        return payload.TryGetProperty(property, out var element) && element.TryGetDateTimeOffset(out var value) ? value : null;
    }

    private static string? ReadString(JsonElement payload, string property)
    {
        return payload.TryGetProperty(property, out var element) ? element.GetString() : null;
    }
}

public sealed record LocalValidationResult(
    bool Valid,
    string Reason,
    string? LicenseId = null,
    string? ApplicationId = null,
    string? CustomerId = null,
    DateTimeOffset? ExpiresAt = null)
{
    public static LocalValidationResult Invalid(string reason) => new(false, reason);
}

public static class HardwareFingerprint
{
    public static string GetHardwareHash()
    {
        var material = $"{Environment.MachineName}|{Environment.UserDomainName}|{GetMachineGuid()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }

    private static string GetMachineGuid()
    {
        if (!OperatingSystem.IsWindows())
        {
            return File.Exists("/etc/machine-id") ? File.ReadAllText("/etc/machine-id").Trim() : Environment.OSVersion.VersionString;
        }

        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        return key?.GetValue("MachineGuid")?.ToString() ?? Environment.OSVersion.VersionString;
    }
}

internal sealed record SignedLicenseDocument(string Algorithm, JsonElement Payload, string Signature);

internal static class JsonOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}

internal static class Base64Url
{
    public static byte[] Decode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + ((4 - padded.Length % 4) % 4), '=');
        return Convert.FromBase64String(padded);
    }
}

internal static class CanonicalJson
{
    public static string Serialize(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            WriteElement(writer, element);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteElement(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteElement(writer, item);
                }
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText());
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }
}
