# Troubleshooting — Errores Comunes

## 1. Error o advertencia de Firebase / Firestore al iniciar en local

**Síntoma:**
Al ejecutar `dotnet run` en local falla la conexión a Cloud Firestore o aparece un error de credenciales (`GOOGLE_APPLICATION_CREDENTIALS` / `DefaultCredentials`).

**Causa:**
`appsettings.json` tiene un `Firebase:ProjectId` configurado, pero no tienes credenciales locales de cuenta de servicio o no estás usando el emulador.

**Solución (elige una opción):**
- **Opción A — Modo Demo / En memoria (sin Firebase):**
  Ejecuta con variables de entorno vacías para `Firebase:ProjectId`:
  ```powershell
  $env:Firebase__ProjectId=""
  $env:DemoMode__Enabled="true"
  dotnet run --project src/MonitoringPlatform.API
  ```
  O usa directamente `docker compose up --build` (ya viene configurado así).
- **Opción B — Usar proyecto real de Firebase:**
  Configura `GOOGLE_APPLICATION_CREDENTIALS` apuntando al JSON de tu service account o `Firebase:CredentialsPath` en `src/MonitoringPlatform.API/appsettings.Development.json`.
- **Opción C — Firestore Emulator:**
  Configura `"UseEmulator": true` y `"EmulatorHost": "127.0.0.1:8085"` en `Firebase` dentro de `appsettings.Development.json`.

---

## 2. Error: `concurrently` no encontrado al correr `npm run dev` desde la raíz

**Síntoma:**
```text
'concurrently' no se reconoce como un comando interno o externo...
```

**Causa:**
No se instalaron las dependencias de Node de la raíz del proyecto (donde vive `concurrently` para levantar backend + frontend juntos).

**Solución:**
```powershell
npm install
npm --prefix frontend install
```

---

## 3. Error: El frontend no se comunica con el backend (404 o `ECONNREFUSED` en `/api` o `/hubs`)

**Síntoma:**
Las peticiones del frontend al backend fallan con 404 o `ECONNREFUSED`.

**Causa:**
El backend ASP.NET Core en desarrollo corre por defecto en `http://localhost:5242` (según `launchSettings.json`) y el proxy de Vite debe apuntar a ese puerto.

**Solución:**
Verifica que `frontend/vite.config.ts` apunte a `http://localhost:5242` para `/api` y `/hubs` (con `ws: true` para SignalR).

---

## 4. Error: `Failed to bind to address http://127.0.0.1:5242: address already in use`

**Síntoma:**
```text
System.IO.IOException: Failed to bind to address http://127.0.0.1:5242: address already in use.
```

**Causa:**
Una instancia anterior del backend (`MonitoringPlatform.API.exe`) quedó abierta ocupando el puerto `5242`.

**Solución (PowerShell):**
```powershell
$procIds = (Get-NetTCPConnection -LocalPort 5242 -ErrorAction SilentlyContinue).OwningProcess
if ($procIds) { Stop-Process -Id $procIds -Force }
```

---

## 5. Error: "Microsoft 365: No se pudieron cargar las incidencias" o 401 al probar integración

**Causa:**
El `401` proviene de **Microsoft Graph** cuando:
- `TenantId`, `ClientId` o `ClientSecret` son incorrectos.
- La app en Azure AD no tiene el permiso de aplicación `ServiceHealth.Read.All` (Application permission, no Delegated).
- Falta **Grant admin consent** en Azure AD.
- Tu sesión JWT en la plataforma expiró.

**Solución:**
1. Verifica que tu sesión en la plataforma esté activa.
2. En [portal.azure.com](https://portal.azure.com) → **App registrations** → **API permissions**, confirma `ServiceHealth.Read.All` (Application) con **Admin consent** otorgado.
3. Vuelve a guardar la integración y prueba la conexión.

---

## Resumen rápido para levantar en local

```powershell
# 1. Instalar dependencias Node (raíz y frontend)
npm install
npm --prefix frontend install

# 2. Levantar backend (.NET) + frontend (Vite)
npm run dev
```

Frontend en `http://localhost:5173` y backend en `http://localhost:5242`.
