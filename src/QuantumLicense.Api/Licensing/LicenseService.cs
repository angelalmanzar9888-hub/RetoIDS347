using System.Text.Json;

namespace QuantumLicense.Api.Licensing;

public sealed class LicenseService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly JsonLicenseStore store;
    private readonly CryptoManager crypto;

    public LicenseService(JsonLicenseStore store, CryptoManager crypto)
    {
        this.store = store;
        this.crypto = crypto;
    }

    public Task<object> GetDashboardAsync()
    {
        return store.UpdateAsync<object>(db =>
        {
            var now = DateTimeOffset.UtcNow;
            var active = db.Licenses.Count(license => license.Status == LicenseStatuses.Active && license.ExpiresAt > now);
            return new
            {
                publicKey = EnsureKeys(db).PublicKey,
                applications = db.Applications.Count,
                customers = db.Customers.Count,
                activeLicenses = active,
                cancelledLicenses = db.Licenses.Count(license => license.Status == LicenseStatuses.Cancelled),
                expiredLicenses = db.Licenses.Count(license => license.Status == LicenseStatuses.Expired || license.ExpiresAt <= now),
                validations24h = db.Validations.Count(validation => validation.CreatedAt >= now.AddHours(-24)),
                invalid24h = db.Validations.Count(validation => validation.CreatedAt >= now.AddHours(-24) && validation.Result != "valid"),
                expiringSoon = db.Licenses.Count(license => license.Status == LicenseStatuses.Active && license.ExpiresAt > now && license.ExpiresAt <= now.AddDays(14)),
                recentValidations = db.Validations.OrderByDescending(validation => validation.CreatedAt).Take(8).ToList()
            };
        });
    }

    public Task<List<ApplicationRecord>> GetApplicationsAsync()
    {
        return store.ReadAsync(db => db.Applications.OrderBy(app => app.Name).ToList());
    }

    public Task<List<object>> GetCustomersAsync()
    {
        return store.ReadAsync(db => db.Customers
            .OrderByDescending(customer => customer.CreatedAt)
            .Select(customer =>
            {
                var licenses = db.Licenses.Where(license => license.CustomerId == customer.Id).ToList();
                return (object)new
                {
                    customer.Id,
                    customer.Name,
                    customer.Email,
                    customer.CreatedAt,
                    licenses = licenses.Count,
                    activeLicenses = licenses.Count(license => license.Status == LicenseStatuses.Active && license.ExpiresAt > DateTimeOffset.UtcNow),
                    expiredLicenses = licenses.Count(license => license.Status == LicenseStatuses.Expired || license.ExpiresAt <= DateTimeOffset.UtcNow),
                    cancelledLicenses = licenses.Count(license => license.Status == LicenseStatuses.Cancelled)
                };
            })
            .ToList());
    }

    public Task<List<object>> GetLicensesAsync()
    {
        return store.ReadAsync(db => db.Licenses
            .OrderByDescending(license => license.IssuedAt)
            .Select(license =>
            {
                var app = db.Applications.FirstOrDefault(item => item.Id == license.ApplicationId);
                var customer = db.Customers.FirstOrDefault(item => item.Id == license.CustomerId);
                return (object)new
                {
                    license.Id,
                    license.Status,
                    license.StatusReason,
                    license.IssuedAt,
                    license.ExpiresAt,
                    application = app?.Name ?? license.ApplicationId,
                    applicationCode = app?.Code ?? "",
                    customer = customer?.Name ?? license.CustomerId,
                    customerEmail = customer?.Email ?? ""
                };
            })
            .ToList());
    }

    public Task<object?> GetLicenseDetailAsync(string licenseId)
    {
        return store.ReadAsync<object?>(db =>
        {
            var license = db.Licenses.FirstOrDefault(item => item.Id == licenseId);
            if (license is null)
            {
                return null;
            }

            var app = db.Applications.FirstOrDefault(item => item.Id == license.ApplicationId);
            var customer = db.Customers.FirstOrDefault(item => item.Id == license.CustomerId);
            var validations = db.Validations
                .Where(validation => validation.LicenseId == license.Id)
                .OrderByDescending(validation => validation.CreatedAt)
                .Take(25)
                .ToList();

            return new
            {
                license.Id,
                license.Status,
                license.StatusReason,
                license.IssuedAt,
                license.NotBefore,
                license.ExpiresAt,
                license.CancelledAt,
                license.Algorithm,
                license.Signature,
                Payload = license.Payload.Clone(),
                application = app,
                customer = customer,
                validations
            };
        });
    }

    public Task<List<object>> GetValidationsAsync()
    {
        return store.ReadAsync(db => db.Validations
            .OrderByDescending(validation => validation.CreatedAt)
            .Take(250)
            .Select(validation =>
            {
                var license = db.Licenses.FirstOrDefault(item => item.Id == validation.LicenseId);
                var app = db.Applications.FirstOrDefault(item =>
                    item.Id == validation.ApplicationId || (license is not null && item.Id == license.ApplicationId));
                var customer = license is null ? null : db.Customers.FirstOrDefault(item => item.Id == license.CustomerId);
                return (object)new
                {
                    validation.Id,
                    validation.LicenseId,
                    validation.ApplicationId,
                    application = app?.Name ?? validation.ApplicationId,
                    customer = customer?.Name ?? "",
                    customerEmail = customer?.Email ?? "",
                    validation.Result,
                    validation.Reason,
                    validation.HardwareHash,
                    validation.CreatedAt
                };
            })
            .ToList());
    }

    public async Task<(LicenseRecord License, SignedLicenseDocument Document)> GenerateLicenseAsync(GenerateLicenseRequest request)
    {
        return await store.UpdateAsync(db =>
        {
            var keyPair = EnsureKeys(db);
            var now = DateTimeOffset.UtcNow;
            var application = FindOrCreateApplication(db, request);
            var customer = FindOrCreateCustomer(db, request);
            var expiresAt = request.ExpiresAt?.ToUniversalTime() ?? now.AddYears(1);
            var licenseId = Ids.New("lic");

            var payload = new
            {
                schema_version = "1.0",
                license_id = licenseId,
                application_id = application.Id,
                application_code = application.Code,
                customer_id = customer.Id,
                customer_email = customer.Email,
                issued_at = now,
                not_before = now,
                expires_at = expiresAt,
                license_type = string.IsNullOrWhiteSpace(request.LicenseType) ? "standard" : request.LicenseType,
                hardware_binding = new
                {
                    mode = string.IsNullOrWhiteSpace(request.HardwareHash) ? "none" : "machine",
                    hardware_hash = request.HardwareHash ?? ""
                },
                features = request.Features?.Where(feature => !string.IsNullOrWhiteSpace(feature)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [],
                limits = request.Limits ?? new Dictionary<string, JsonElement>(),
                claims = request.Claims ?? new Dictionary<string, JsonElement>(),
                redirect = new
                {
                    success_url = string.IsNullOrWhiteSpace(request.SuccessUrl) ? application.DefaultSuccessUrl : request.SuccessUrl,
                    error_url = string.IsNullOrWhiteSpace(request.ErrorUrl) ? application.DefaultErrorUrl : request.ErrorUrl
                },
                nonce = Base64Url.Encode(Guid.NewGuid().ToByteArray()),
                issuer = "universal-license-office"
            };

            var payloadElement = JsonSerializer.SerializeToElement(payload, JsonOptions);
            var signature = crypto.SignPayload(payloadElement, keyPair.PrivateKey, keyPair.Algorithm);
            var license = new LicenseRecord
            {
                Id = licenseId,
                ApplicationId = application.Id,
                CustomerId = customer.Id,
                Status = LicenseStatuses.Active,
                IssuedAt = now,
                NotBefore = now,
                ExpiresAt = expiresAt,
                Algorithm = keyPair.Algorithm,
                Payload = payloadElement.Clone(),
                Signature = signature
            };

            db.Licenses.Add(license);
            db.AuditLogs.Add(new AuditRecord
            {
                Action = "license.generated",
                EntityId = license.Id,
                Detail = $"Generated for {application.Code} / {customer.Email}"
            });

            return (license, new SignedLicenseDocument(keyPair.Algorithm, payloadElement.Clone(), signature));
        });
    }

    public async Task<ValidationResultDto> ValidateLicenseAsync(string licenseJson, string? hardwareHash = null)
    {
        SignedLicenseDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<SignedLicenseDocument>(licenseJson, JsonOptions);
        }
        catch
        {
            return Invalid("malformed_license", null, null, null, null);
        }

        if (document is null)
        {
            return Invalid("malformed_license", null, null, null, null);
        }

        return await store.UpdateAsync(db =>
        {
            var keyPair = EnsureKeys(db);
            var licenseId = GetPayloadString(document.Payload, "license_id");
            var appId = GetPayloadString(document.Payload, "application_id");
            var customerId = GetPayloadString(document.Payload, "customer_id");
            var license = db.Licenses.FirstOrDefault(item => item.Id == licenseId);
            var signatureOk = crypto.VerifyPayload(document.Payload, document.Signature, keyPair.PublicKey, document.Algorithm);
            var now = DateTimeOffset.UtcNow;
            var reason = "valid";

            if (!signatureOk)
            {
                reason = "bad_signature";
            }
            else if (license is null)
            {
                reason = "not_found";
            }
            else if (license.Status == LicenseStatuses.Cancelled)
            {
                reason = "cancelled";
            }
            else if (license.ExpiresAt <= now)
            {
                license.Status = LicenseStatuses.Expired;
                license.StatusReason = "automatic_expiration";
                reason = "expired";
            }
            else if (!HardwareMatches(document.Payload, hardwareHash))
            {
                reason = "hardware_mismatch";
            }

            db.Validations.Add(new ValidationRecord
            {
                LicenseId = licenseId ?? "",
                ApplicationId = appId ?? "",
                HardwareHash = hardwareHash ?? "",
                Result = reason == "valid" ? "valid" : "invalid",
                Reason = reason
            });

            if (reason != "valid")
            {
                return Invalid(reason, licenseId, appId, customerId, license?.ExpiresAt);
            }

            return new ValidationResultDto(true, "valid", licenseId, appId, customerId, license?.ExpiresAt, license?.Status, document.Payload.Clone());
        });
    }

    public async Task<bool> CancelLicenseAsync(string licenseId, string? reason)
    {
        return await store.UpdateAsync(db =>
        {
            var license = db.Licenses.FirstOrDefault(item => item.Id == licenseId);
            if (license is null)
            {
                return false;
            }

            license.Status = LicenseStatuses.Cancelled;
            license.StatusReason = string.IsNullOrWhiteSpace(reason) ? "manual_cancel" : reason;
            license.CancelledAt = DateTimeOffset.UtcNow;
            db.AuditLogs.Add(new AuditRecord
            {
                Action = "license.cancelled",
                EntityId = license.Id,
                Detail = license.StatusReason
            });
            return true;
        });
    }

    public Task<SignedLicenseDocument?> GetLicenseDocumentAsync(string licenseId)
    {
        return store.ReadAsync(db =>
        {
            var license = db.Licenses.FirstOrDefault(item => item.Id == licenseId);
            return license is null ? null : new SignedLicenseDocument(license.Algorithm, license.Payload.Clone(), license.Signature);
        });
    }

    public Task<string> GetRedirectUrlAsync(string licenseId)
    {
        return store.ReadAsync(db =>
        {
            var license = db.Licenses.FirstOrDefault(item => item.Id == licenseId);
            if (license is null)
            {
                return "https://example.com/license-error?reason=not_found";
            }

            var payload = license.Payload;
            var reason = license.Status == LicenseStatuses.Active && license.ExpiresAt > DateTimeOffset.UtcNow
                ? "valid"
                : license.ExpiresAt <= DateTimeOffset.UtcNow ? LicenseStatuses.Expired : license.Status;
            var redirect = payload.GetProperty("redirect");
            var url = reason == "valid"
                ? redirect.GetProperty("success_url").GetString()
                : redirect.GetProperty("error_url").GetString();

            return ApplyRedirectTokens(url ?? "", license.Id, reason);
        });
    }

    private static string ApplyRedirectTokens(string url, string licenseId, string reason)
    {
        return url
            .Replace("{license_id}", Uri.EscapeDataString(licenseId), StringComparison.Ordinal)
            .Replace("{reason}", Uri.EscapeDataString(reason), StringComparison.Ordinal);
    }

    private KeyPairDto EnsureKeys(LicensingDatabase database)
    {
        database.MasterKeyPair ??= crypto.GenerateKeys();
        return database.MasterKeyPair;
    }

    private static ApplicationRecord FindOrCreateApplication(LicensingDatabase db, GenerateLicenseRequest request)
    {
        var code = NormalizeCode(request.ApplicationCode, "default-app");
        var application = db.Applications.FirstOrDefault(app => app.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (application is not null)
        {
            return application;
        }

        application = new ApplicationRecord
        {
            Code = code,
            Name = string.IsNullOrWhiteSpace(request.ApplicationName) ? code : request.ApplicationName.Trim(),
            DefaultSuccessUrl = string.IsNullOrWhiteSpace(request.SuccessUrl) ? "https://example.com/access?license={license_id}" : request.SuccessUrl!,
            DefaultErrorUrl = string.IsNullOrWhiteSpace(request.ErrorUrl) ? "https://example.com/license-error?reason={reason}" : request.ErrorUrl!
        };
        db.Applications.Add(application);
        return application;
    }

    private static CustomerRecord FindOrCreateCustomer(LicensingDatabase db, GenerateLicenseRequest request)
    {
        var email = string.IsNullOrWhiteSpace(request.CustomerEmail) ? "unknown@example.com" : request.CustomerEmail.Trim().ToLowerInvariant();
        var customer = db.Customers.FirstOrDefault(item => item.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
        if (customer is not null)
        {
            return customer;
        }

        customer = new CustomerRecord
        {
            Email = email,
            Name = string.IsNullOrWhiteSpace(request.CustomerName) ? email : request.CustomerName.Trim()
        };
        db.Customers.Add(customer);
        return customer;
    }

    private static string NormalizeCode(string value, string fallback)
    {
        var code = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToLowerInvariant();
        return string.Concat(code.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-');
    }

    private static bool HardwareMatches(JsonElement payload, string? suppliedHardwareHash)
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
        return !string.IsNullOrWhiteSpace(expected)
            && !string.IsNullOrWhiteSpace(suppliedHardwareHash)
            && CryptographicEquals(expected, suppliedHardwareHash);
    }

    private static bool CryptographicEquals(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(left),
            System.Text.Encoding.UTF8.GetBytes(right));
    }

    private static string? GetPayloadString(JsonElement payload, string property)
    {
        return payload.TryGetProperty(property, out var value) ? value.GetString() : null;
    }

    private static ValidationResultDto Invalid(string reason, string? licenseId, string? applicationId, string? customerId, DateTimeOffset? expiresAt)
    {
        return new ValidationResultDto(false, reason, licenseId, applicationId, customerId, expiresAt, null, null);
    }
}
