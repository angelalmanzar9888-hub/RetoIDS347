# QuantumLicense

Back-office modular para crear, firmar, validar y cancelar licencias con firmas postcuanticas ML-DSA.

## Estructura

```text
src/
  QuantumLicense.Api/              API REST + panel admin estatico
  QuantumLicense.Admin/            Frontend React estilo shadcn
  QuantumLicense.ClientValidator/  Validador offline para incrustar en apps cliente
docs/
  security-notes.md                Notas de seguridad y siguientes pasos
```

## Ejecutar API

```powershell
dotnet run --project .\src\QuantumLicense.Api\QuantumLicense.Api.csproj --urls http://127.0.0.1:5128
```

Abre:

```text
http://127.0.0.1:5128/
```

## Ejecutar Admin React en desarrollo

Instala Node.js si no tienes `npm` disponible.

```powershell
cd .\src\QuantumLicense.Admin
npm install
npm run dev
```

En otra terminal corre la API:

```powershell
dotnet run --project .\src\QuantumLicense.Api\QuantumLicense.Api.csproj --urls http://127.0.0.1:5130
```

Abre:

```text
http://127.0.0.1:5173/
```

## Publicar React dentro de la API

```powershell
cd .\src\QuantumLicense.Admin
npm run build
```

El build se genera en:

```text
src/QuantumLicense.Api/wwwroot
```

Luego la API servira el panel React desde:

```text
http://127.0.0.1:5128/
```

## Endpoints principales

```text
GET  /health
GET  /api/licensing/dashboard
GET  /api/licensing/applications
GET  /api/licensing/customers
GET  /api/licensing/licenses
GET  /api/licensing/licenses/{licenseId}
POST /api/licensing/licenses
GET  /api/licensing/licenses/{licenseId}/file
POST /api/licensing/licenses/{licenseId}/cancel
GET  /api/licensing/validations
POST /api/licensing/validate
GET  /api/licensing/redirect/{licenseId}
```

## Flujo

1. El admin crea una licencia desde el panel.
2. La API crea un payload JSON con app, cliente, expiracion, features y hardware hash.
3. `CryptoManager` firma el payload con ML-DSA.
4. Se descarga un archivo `.lic` con `algorithm`, `payload` y `signature`.
5. La app cliente puede validar offline ese `.lic` con `QuantumLicense.ClientValidator`.

## Validar offline por consola

```powershell
dotnet run --project .\src\QuantumLicense.ClientValidator\QuantumLicense.ClientValidator.csproj -- --license .\app.lic --public-key <public-key>
```

El `public-key` se ve en el dashboard del back-office.

## Advertencia de seguridad

La version actual guarda el par de llaves maestro en `src/QuantumLicense.Api/data/licensing/store.json`.
Ese archivo esta ignorado por Git y no debe subirse. Para produccion, mueve la clave privada a un Key Vault, HSM, DPAPI o secreto administrado.
