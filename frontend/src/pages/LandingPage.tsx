import { Link } from "react-router-dom";
import { useAuth } from "../hooks/useAuth";

function IconArrowRight(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <line x1="5" y1="12" x2="19" y2="12" />
      <polyline points="12 5 19 12 12 19" />
    </svg>
  );
}

const CAPABILITIES = [
  {
    title: "Correlación de incidentes cloud",
    description:
      "Cruza automáticamente el estado de AWS, Azure, GCP, Cloudflare, OpenAI y tus proveedores personalizados con tus endpoints monitoreados.",
  },
  {
    title: "Proveedores de tu preferencia",
    description:
      "Agrega cualquier feed Statuspage API, RSS, Atom o JSON API en segundos, además de integración opcional con Microsoft 365 Graph.",
  },
  {
    title: "Telemetría en vivo y alertas",
    description:
      "Actualizaciones en tiempo real vía SignalR, cálculo continuo de health score, reglas de alerta, digest y notificaciones por correo o webhook.",
  },
];

const WORKFLOW_STEPS = [
  {
    step: "01",
    title: "Conecta tus servicios y proveedores",
    description:
      "Registra endpoints HTTP/RSS y selecciona los proveedores cloud que usa tu arquitectura.",
  },
  {
    step: "02",
    title: "Correlaciona causa raíz e impacto",
    description:
      "Identifica en segundos si una caída viene de tu código o de una interrupción regional de tu proveedor cloud.",
  },
  {
    step: "03",
    title: "Notifica con contexto completo",
    description:
      "Dispara alertas priorizadas por severidad, SLA y clientes afectados desde un centro unificado.",
  },
];

const SAMPLE_FEED = [
  { name: "AWS · us-east-1 (API Gateway)", status: "Degradado", latency: "412 ms", tone: "warning" as const },
  { name: "Payments API", status: "Operativo", latency: "118 ms", tone: "success" as const },
  { name: "Auth Gateway", status: "Operativo", latency: "142 ms", tone: "success" as const },
  { name: "Checkout Webhook", status: "Caído · 503", latency: "920 ms", tone: "danger" as const },
];

export function LandingPage() {
  const { isAuthenticated } = useAuth();

  return (
    <div>
      {/* Hero */}
      <section className="border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto max-w-6xl px-4 py-16 sm:px-6 lg:py-24">
          <div className="grid gap-12 lg:grid-cols-[1.1fr_0.9fr] lg:items-center">
            <div>
              <div className="text-xs font-semibold uppercase tracking-[0.14em] text-blue-600 dark:text-blue-400">
                Observabilidad &amp; Estado Cloud
              </div>
              <h1 className="mt-3 text-3xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50 sm:text-5xl">
                Deja de depurar tu código cuando la caída es de tu proveedor cloud
              </h1>
              <p className="mt-4 max-w-xl text-base leading-7 text-zinc-600 dark:text-zinc-400">
                Centraliza el monitoreo de tus endpoints, feeds de estado de cualquier proveedor cloud, correlación de incidentes y alertas en tiempo real.
              </p>

              <div className="mt-8 flex flex-wrap items-center gap-3">
                {isAuthenticated ? (
                  <Link
                    to="/centro-estado-cloud"
                    className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-5 py-2.5 text-sm font-medium text-white transition-colors hover:bg-blue-500"
                  >
                    Ir al Centro de Estado
                    <IconArrowRight className="h-4 w-4" />
                  </Link>
                ) : (
                  <>
                    <Link
                      to="/register"
                      className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-5 py-2.5 text-sm font-medium text-white transition-colors hover:bg-blue-500"
                    >
                      Comenzar gratis
                      <IconArrowRight className="h-4 w-4" />
                    </Link>
                    <Link
                      to="/login"
                      className="rounded-md border border-zinc-300 bg-white px-5 py-2.5 text-sm font-medium text-zinc-700 transition-colors hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-200 dark:hover:bg-zinc-800"
                    >
                      Iniciar sesión
                    </Link>
                  </>
                )}
              </div>

              <div className="mt-8 flex flex-wrap gap-6 border-t border-zinc-200 pt-6 text-xs text-zinc-500 dark:border-zinc-800 dark:text-zinc-400">
                <span>Multi-tenant aislado</span>
                <span>SignalR en tiempo real</span>
                <span>Modo Demo Docker sin configuración</span>
              </div>
            </div>

            {/* Clean Telemetry Preview */}
            <div className="rounded-lg border border-zinc-200 bg-zinc-50 p-4 dark:border-zinc-800 dark:bg-zinc-900">
              <div className="flex items-center justify-between border-b border-zinc-200 pb-3 dark:border-zinc-800">
                <div className="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
                  Telemetría consolidada
                </div>
                <span className="tabular-nums text-[11px] font-medium text-zinc-500 dark:text-zinc-400">
                  4 señales activas
                </span>
              </div>

              <div className="mt-3 divide-y divide-zinc-200 rounded-md border border-zinc-200 bg-white dark:divide-zinc-800 dark:border-zinc-800 dark:bg-zinc-950">
                {SAMPLE_FEED.map((row) => (
                  <div key={row.name} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-xs">
                    <div className="flex items-center gap-2.5 min-w-0">
                      <span
                        className={`h-2 w-2 shrink-0 rounded-full ${
                          row.tone === "success"
                            ? "bg-emerald-500"
                            : row.tone === "warning"
                              ? "bg-amber-500"
                              : "bg-rose-500"
                        }`}
                      />
                      <span className="truncate font-medium text-zinc-900 dark:text-zinc-100">
                        {row.name}
                      </span>
                    </div>
                    <div className="flex shrink-0 items-center gap-3 tabular-nums">
                      <span className="font-mono text-zinc-500 dark:text-zinc-400">{row.latency}</span>
                      <span
                        className={`rounded border px-2 py-0.5 text-[11px] font-medium ${
                          row.tone === "success"
                            ? "border-emerald-200 bg-emerald-50 text-emerald-700 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300"
                            : row.tone === "warning"
                              ? "border-amber-200 bg-amber-50 text-amber-700 dark:border-amber-900/40 dark:bg-amber-950/30 dark:text-amber-300"
                              : "border-rose-200 bg-rose-50 text-rose-700 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300"
                        }`}
                      >
                        {row.status}
                      </span>
                    </div>
                  </div>
                ))}
              </div>

              <div className="mt-3 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-800 dark:border-amber-900/40 dark:bg-amber-950/30 dark:text-amber-300">
                Correlación detectada: incidente activo en <span className="font-medium">us-east-1</span> coincide con error 503 en Checkout Webhook.
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Capabilities */}
      <section id="features" className="mx-auto max-w-6xl px-4 py-16 sm:px-6">
        <div className="max-w-xl">
          <h2 className="text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            Diseñado para operación real, sin ruido visual
          </h2>
          <p className="mt-2 text-sm text-zinc-600 dark:text-zinc-400">
            Cada módulo responde una pregunta concreta durante un incidente.
          </p>
        </div>

        <div className="mt-8 grid gap-4 md:grid-cols-3">
          {CAPABILITIES.map((cap) => (
            <div
              key={cap.title}
              className="rounded-lg border border-zinc-200 bg-white p-5 dark:border-zinc-800 dark:bg-zinc-900"
            >
              <h3 className="text-sm font-semibold text-zinc-900 dark:text-zinc-100">{cap.title}</h3>
              <p className="mt-2 text-sm leading-6 text-zinc-600 dark:text-zinc-400">{cap.description}</p>
            </div>
          ))}
        </div>
      </section>

      {/* Workflow */}
      <section id="how-it-works" className="border-t border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto max-w-6xl px-4 py-16 sm:px-6">
          <h2 className="text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            Cómo funciona
          </h2>
          <div className="mt-8 grid gap-4 md:grid-cols-3">
            {WORKFLOW_STEPS.map((item) => (
              <div
                key={item.step}
                className="rounded-lg border border-zinc-200 bg-zinc-50 p-5 dark:border-zinc-800 dark:bg-zinc-900"
              >
                <div className="font-mono text-xs font-semibold text-blue-600 dark:text-blue-400">
                  {item.step}
                </div>
                <h3 className="mt-2 text-sm font-semibold text-zinc-900 dark:text-zinc-100">
                  {item.title}
                </h3>
                <p className="mt-2 text-sm leading-6 text-zinc-600 dark:text-zinc-400">
                  {item.description}
                </p>
              </div>
            ))}
          </div>
        </div>
      </section>
    </div>
  );
}
