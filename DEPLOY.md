# Guía de Despliegue (Docker & Cloud Firestore)

## Arquitectura de despliegue

El proyecto incluye un `Dockerfile` multi-stage que compila el frontend (`frontend/dist`) y lo sirve directamente desde el backend ASP.NET Core (`wwwroot`) en un único servicio en el puerto `8080`.

| Archivo | Propósito |
|---------|-----------|
| `Dockerfile` | Multi-stage: build de Node (React + Vite) + build de .NET 8 y runtime unificado. |
| `docker-compose.yml` | Levanta la aplicación en modo Demo sin credenciales en `http://localhost:8080`. |
| `.dockerignore` | Excluye `node_modules`, `bin`, `obj` y logs de la imagen Docker. |
| `firebase.json` / `firestore.rules` / `firestore.indexes.json` | Reglas e índices de Cloud Firestore. |

---

## 1. Despliegue rápido con Docker (Modo Demo)

Ideal para pruebas o demostraciones sin configurar Firebase:

```bash
docker compose up --build
```

- URL: `http://localhost:8080`
- Usuario demo precargado: `demo@cloudalerthub.dev` / `Demo1234!`
- Usa el almacenamiento en memoria integrado (`Firebase__ProjectId=` vacío y `DemoMode__Enabled=true`).

---

## 2. Despliegue en Producción (Render / Cloud Run / VPS con Docker)

1. Crea un servicio Docker apuntando al `./Dockerfile` de la raíz.
2. Configura el puerto `8080` (`ASPNETCORE_URLS=http://+:8080`).
3. Configura las variables de entorno de producción:

| Variable | Obligatoria | Descripción |
|----------|:-----------:|-------------|
| `ASPNETCORE_ENVIRONMENT` | Sí | `Production` |
| `ASPNETCORE_URLS` | Sí | `http://+:8080` |
| `Jwt__Secret` | Sí | Secreto largo y aleatorio (32+ caracteres) para firmar tokens JWT. |
| `Firebase__ProjectId` | Sí (prod) | ID de tu proyecto de Firebase / Google Cloud Firestore. |
| `Firebase__CredentialsPath` o `GOOGLE_APPLICATION_CREDENTIALS` | Sí (prod) | Ruta al JSON de la cuenta de servicio de Firebase dentro del contenedor. |
| `DemoMode__Enabled` | No | `false` en producción (por defecto es `false` en `appsettings.json`). |
| `Email__SmtpHost` / `Email__SmtpUsername` / `Email__SmtpPassword` / `Email__SenderEmail` | No | Configuración SMTP para notificaciones por correo. |
| `MicrosoftGraph__Enabled` / `TenantId` / `ClientId` / `ClientSecret` | No | Credenciales de Azure AD para ingesta de estado de Microsoft 365. |

4. Si despliegas reglas e índices de Firestore:
   ```bash
   firebase deploy --only firestore:rules,firestore:indexes
   ```

---

## Notas

- Frontend y backend corren en el **mismo dominio y puerto (`8080`)**, evitando problemas de CORS en producción.
- El primer usuario registrado en un entorno vacío recibe automáticamente el rol `Admin`.
