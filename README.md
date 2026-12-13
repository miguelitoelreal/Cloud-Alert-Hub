# Cloud Alert Hub

[English](./README.md) | [Español](./README.es.md)

> **Unified cloud provider status intelligence, incident correlation, and real-time service monitoring.**

[![CI](https://github.com/miguelitoelreal/Cloud-Alert-Hub/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelitoelreal/Cloud-Alert-Hub/actions/workflows/ci.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![React 18](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/)
[![Firestore](https://img.shields.io/badge/Firebase-Firestore-FFCA28?logo=firebase&logoColor=black)](https://firebase.google.com/docs/firestore)
[![Docker](https://img.shields.io/badge/Docker-Ready-2496ED?logo=docker&logoColor=white)](./docker-compose.yml)

Cloud Alert Hub aggregates third-party cloud provider status feeds, correlates active incidents against your monitored endpoints, calculates service health scores, and streams live updates to a dark-themed dashboard via SignalR.

---

## Why Cloud Alert Hub?

Most uptime monitors only tell you *that* an endpoint is down. Cloud Alert Hub connects the dots between **your infrastructure** and **upstream cloud outages** so your team knows *why* it happened and *who* is affected:

- **Cloud Status Aggregation & Correlation:** Ingests status events (including Microsoft Graph cloud status integrations), groups related incidents, and assesses downstream impact on your services.
- **Real-Time Dashboard (SignalR):** Live status updates, interactive geographic maps, uptime analytics, and exportable reports without page reloads.
- **Endpoint, RSS & Network Monitoring:** Track HTTP/HTTPS endpoints and RSS feeds with configurable intervals, plus built-in WHOIS and SSL certificate inspection.
- **Health Scores & Automated Alerting:** Continuous health score calculation, SLA tracking, alert rules, summary digests, and native webhook formatting for **Slack, Discord, Microsoft Teams, and Telegram**.
- **Public Status & Embeddable SVG Badge:** Shareable JSON status (`/api/public/status/{slug}`) and live SVG badge (`/api/public/status/{slug}/badge.svg`) for any workspace.
- **Custom Cloud Providers:** Add any Statuspage API, RSS, Atom, or JSON status feed directly from the UI.
- **Multi-Tenant Isolation:** Tenant-scoped monitors, preferences, and dashboards backed by Cloud Firestore and JWT authentication.

---

## Architecture

The backend follows **Clean Architecture** with four decoupled layers, paired with a React + TypeScript SPA:

| Layer | Responsibility |
|-------|----------------|
| `MonitoringPlatform.Domain` | Core entities and domain rules with zero external dependencies. |
| `MonitoringPlatform.Application` | Use cases, DTOs, service interfaces, and repository contracts. |
| `MonitoringPlatform.Infrastructure` | Cloud Firestore persistence (`Google.Cloud.Firestore`, `FirebaseAdmin`) and external cloud status adapters. |
| `MonitoringPlatform.API` | ASP.NET Core Web API controllers, JWT auth, SignalR hubs, Redis caching, and background workers. |
| `frontend/` | React 18 + Vite + Tailwind CSS v4 SPA with Recharts, `react-simple-maps`, and SignalR client. |

---

## Tech Stack

- **Backend:** .NET 8, ASP.NET Core Web API, SignalR, JWT Bearer Authentication, Swashbuckle (Swagger)
- **Database & Cache:** Google Cloud Firestore (`FirebaseAdmin`), Redis (`StackExchange.Redis`)
- **Frontend:** React 18, TypeScript, Vite, Tailwind CSS v4, Recharts, `react-simple-maps`, Axios, `@microsoft/signalr`
- **Testing:** xUnit (Unit & Integration Tests), Vitest + React Testing Library

---

## Quick Start

### Option 1: Docker Compose (Recommended)

Run the full application in a single command:

```bash
git clone https://github.com/miguelitoelreal/Cloud-Alert-Hub.git
cd Cloud-Alert-Hub
docker compose up --build
```

The full app (dashboard + API) will be available at `http://localhost:8080` in **zero-config Demo Mode** (in-memory store, no Firebase credentials required).

Sign in with the pre-seeded demo account:
- **Email:** `demo@cloudalerthub.dev`
- **Password:** `Demo1234!`

> **Note:** Set `JWT_SECRET` in your environment before running in production (see [docker-compose.yml](./docker-compose.yml)).

---

### Option 2: Local Development

#### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 18+](https://nodejs.org/)
- A Firebase / Google Cloud Firestore project (see [DEPLOY.md](./DEPLOY.md) and [TROUBLESHOOTING.md](./TROUBLESHOOTING.md) for environment setup)

#### 1. Backend (.NET 8 API)

```bash
cp src/MonitoringPlatform.API/appsettings.Development.json.example src/MonitoringPlatform.API/appsettings.Development.json
dotnet restore MonitoringPlatform.sln
cd src/MonitoringPlatform.API
dotnet run
```

#### 2. Frontend (React + Vite)

In a separate terminal:

```bash
cd frontend
npm install
npm run dev
```

---

## Running Tests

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

## Repository Structure

```text
Cloud-Alert-Hub/
├── src/
│   ├── MonitoringPlatform.API/            # Controllers, SignalR hubs, background services, Program.cs
│   ├── MonitoringPlatform.Application/    # Application services, DTOs, interfaces
│   ├── MonitoringPlatform.Domain/         # Pure domain entities and enums
│   └── MonitoringPlatform.Infrastructure/ # Firestore repositories & cloud status adapters
├── frontend/                              # React 18 + TypeScript + Vite SPA
├── tests/
│   ├── MonitoringPlatform.UnitTests/      # xUnit unit tests
│   └── MonitoringPlatform.IntegrationTests/
├── docker-compose.yml
├── Dockerfile
├── firebase.json
├── firestore.rules
└── MonitoringPlatform.sln
```

---

## Documentation

- [Deployment Guide](./DEPLOY.md)
- [Troubleshooting](./TROUBLESHOOTING.md)
