using QuantumLicense.ClientValidator;

var licensePath = GetArg("--license") ?? args.FirstOrDefault();
var publicKey = GetArg("--public-key");
var hardwareHash = GetArg("--hardware");

if (string.IsNullOrWhiteSpace(licensePath) || string.IsNullOrWhiteSpace(publicKey))
{
    Console.WriteLine("Uso: QuantumLicense.ClientValidator --license app.lic --public-key <ML-DSA-public-key> [--hardware <hash>]");
    return 2;
}

var validator = new LocalLicenseValidator(publicKey);
var result = validator.ValidateFile(licensePath, hardwareHash);
Console.WriteLine($"{(result.Valid ? "VALID" : "INVALID")} {result.Reason}");
return result.Valid ? 0 : 1;

string? GetArg(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
