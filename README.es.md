# Cloud Alert Hub

[English](./README.md) | [Español](./README.es.md)

> **Inteligencia unificada del estado de proveedores cloud, correlación de incidentes y monitoreo de servicios en tiempo real.**

[![CI](https://github.com/miguelitoelreal/Cloud-Alert-Hub/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelitoelreal/Cloud-Alert-Hub/actions/workflows/ci.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![React 18](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/)
[![Firestore](https://img.shields.io/badge/Firebase-Firestore-FFCA28?logo=firebase&logoColor=black)](https://firebase.google.com/docs/firestore)
[![Docker](https://img.shields.io/badge/Docker-Ready-2496ED?logo=docker&logoColor=white)](./docker-compose.yml)

Cloud Alert Hub agrega feeds de estado de proveedores cloud externos, correlaciona incidentes activos con tus endpoints monitoreados, calcula health scores de servicio y transmite actualizaciones en vivo a un dashboard con tema oscuro mediante SignalR.

---

## ¿Por qué Cloud Alert Hub?

La mayoría de monitores de uptime solo te avisan *que* un endpoint se cayó. Cloud Alert Hub conecta **tu infraestructura** con **las caídas de proveedores cloud** para que tu equipo sepa *por qué* ocurrió y *a quién* afecta:

- **Agregación y correlación de estado cloud:** Ingresa eventos de estado (incluyendo integraciones con Microsoft Graph), agrupa incidentes relacionados y evalúa el impacto en tus servicios.
- **Dashboard en tiempo real (SignalR):** Actualizaciones en vivo, mapas geográficos interactivos, analíticas de uptime y reportes exportables sin recargar la página.
- **Monitoreo de endpoints, RSS y red:** Rastrea URLs HTTP/HTTPS y feeds RSS con intervalos configurables, además de inspección WHOIS y certificados SSL.
- **Health Scores y alertas automáticas:** Cálculo continuo de health score, seguimiento de SLA, reglas de alerta, resúmenes periódicos y formato nativo de webhooks para **Slack, Discord, Microsoft Teams y Telegram**.
- **Estado Público y Badge SVG embebible:** Endpoint JSON público (`/api/public/status/{slug}`) y badge SVG en vivo (`/api/public/status/{slug}/badge.svg`) para cualquier workspace.
- **Proveedores Cloud personalizados:** Agrega cualquier feed Statuspage API, RSS, Atom o JSON API directamente desde la interfaz.
- **Aislamiento multi-tenant:** Monitores, preferencias y dashboards por tenant respaldados por Cloud Firestore y autenticación JWT.

---

## Arquitectura

El backend sigue **Clean Architecture** con cuatro capas desacopladas, acompañado de una SPA en React + TypeScript:

| Capa | Responsabilidad |
|------|-----------------|
| `MonitoringPlatform.Domain` | Entidades centrales y reglas de dominio sin dependencias externas. |
| `MonitoringPlatform.Application` | Casos de uso, DTOs, interfaces de servicio y contratos de repositorio. |
| `MonitoringPlatform.Infrastructure` | Persistencia en Cloud Firestore (`Google.Cloud.Firestore`, `FirebaseAdmin`) y adaptadores de estado cloud. |
| `MonitoringPlatform.API` | Controladores ASP.NET Core Web API, autenticación JWT, hubs de SignalR, caché con Redis y workers en segundo plano. |
| `frontend/` | SPA en React 18 + Vite + Tailwind CSS v4 con Recharts, `react-simple-maps` y cliente SignalR. |

---

## Stack Tecnológico

- **Backend:** .NET 8, ASP.NET Core Web API, SignalR, JWT Bearer Authentication, Swashbuckle (Swagger)
- **Base de datos y caché:** Google Cloud Firestore (`FirebaseAdmin`), Redis (`StackExchange.Redis`)
- **Frontend:** React 18, TypeScript, Vite, Tailwind CSS v4, Recharts, `react-simple-maps`, Axios, `@microsoft/signalr`
- **Testing:** xUnit (tests unitarios y de integración), Vitest + React Testing Library

---

## Inicio Rápido

### Opción 1: Docker Compose (Recomendado)

Levanta toda la aplicación con un solo comando:

```bash
git clone https://github.com/miguelitoelreal/Cloud-Alert-Hub.git
cd Cloud-Alert-Hub
docker compose up --build
```

La aplicación completa (dashboard + API) estará disponible en `http://localhost:8080` en **modo Demo sin configuración** (almacenamiento en memoria, sin credenciales de Firebase).

Inicia sesión con la cuenta demo precargada:
- **Correo:** `demo@cloudalerthub.dev`
- **Contraseña:** `Demo1234!`

> **Nota:** Configura `JWT_SECRET` en tu entorno antes de ejecutar en producción (ver [docker-compose.yml](./docker-compose.yml)).

---

### Opción 2: Desarrollo Local

#### Requisitos previos

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 18+](https://nodejs.org/)
- Un proyecto de Firebase / Google Cloud Firestore (ver [DEPLOY.md](./DEPLOY.md) y [TROUBLESHOOTING.md](./TROUBLESHOOTING.md) para configurar el entorno)

#### 1. Backend (.NET 8 API)

```bash
cp src/MonitoringPlatform.API/appsettings.Development.json.example src/MonitoringPlatform.API/appsettings.Development.json
dotnet restore MonitoringPlatform.sln
cd src/MonitoringPlatform.API
dotnet run
```

#### 2. Frontend (React + Vite)

En otra terminal:

```bash
cd frontend
npm install
npm run dev
```

---

## Ejecutar Tests

**Backend (.NET):**

```bash
dotnet test MonitoringPlatform.sln
```

**Frontend (Vitest):**

```bash
cd frontend
npm test
```

---

## Estructura del Repositorio

```text
Cloud-Alert-Hub/
├── src/
│   ├── MonitoringPlatform.API/            # Controladores, SignalR hubs, servicios en segundo plano, Program.cs
│   ├── MonitoringPlatform.Application/    # Servicios de aplicación, DTOs, interfaces
│   ├── MonitoringPlatform.Domain/         # Entidades de dominio puro y enums
│   └── MonitoringPlatform.Infrastructure/ # Repositorios Firestore y adaptadores de estado cloud
├── frontend/                              # SPA en React 18 + TypeScript + Vite
├── tests/
│   ├── MonitoringPlatform.UnitTests/      # Tests unitarios (xUnit)
│   └── MonitoringPlatform.IntegrationTests/
├── docker-compose.yml
├── Dockerfile
├── firebase.json
├── firestore.rules
└── MonitoringPlatform.sln
```

---

## Documentación

- [Guía de Despliegue](./DEPLOY.md)
- [Solución de Problemas](./TROUBLESHOOTING.md)
