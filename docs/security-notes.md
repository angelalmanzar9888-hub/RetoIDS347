# Notas De Seguridad

## Estado actual

- Firma postcuantica: ML-DSA-65 mediante BouncyCastle.
- Validacion offline: disponible en `QuantumLicense.ClientValidator`.
- Validacion online: disponible en `/api/licensing/validate`.
- Persistencia inicial: JSON local en `data/licensing/store.json`.

## Riesgos conocidos

1. La clave privada se genera automaticamente y queda en el store local.
2. La cancelacion de una licencia solo se detecta offline si la app cliente consulta online periodicamente.
3. La expiracion offline depende del reloj local de la maquina cliente.
4. No hay autenticacion todavia en el panel admin.
5. No hay separacion multiempresa/tenant todavia.

## Siguientes pasos recomendados

1. Agregar autenticacion y roles.
2. Migrar persistencia a SQL Server.
3. Mover la clave privada a Azure Key Vault, AWS KMS, HSM o DPAPI local.
4. Agregar rotacion de llaves por aplicacion.
5. Agregar validacion hibrida: offline siempre, online cada cierto intervalo.
6. Agregar auditoria completa con IP, user-agent, usuario admin y razon de cancelacion.
