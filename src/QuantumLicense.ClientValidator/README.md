# QuantumLicense Client Validator

Validador local offline para apps cliente.

## Uso como CLI

```powershell
dotnet run --project .\src\QuantumLicense.ClientValidator\QuantumLicense.ClientValidator.csproj -- --license .\licencia.lic --public-key <public-key-del-backoffice>
```

## Uso como libreria .NET

Copia `LocalLicenseValidator.cs` o referencia el proyecto `QuantumLicense.ClientValidator.csproj` desde tu app.

```csharp
var validator = new LocalLicenseValidator(publicKeyBase64Url);
var result = validator.ValidateFile("app.lic");
if (!result.Valid)
{
    throw new Exception(result.Reason);
}
```

## Hardware hash

El hash se calcula localmente con:

- Windows: `MachineGuid` + nombre de maquina + dominio.
- Linux/macOS: `/etc/machine-id` si existe, con fallback al sistema operativo.

Para licencias ligadas a hardware, usa el valor de `HardwareFingerprint.GetHardwareHash()` al emitir la licencia.
