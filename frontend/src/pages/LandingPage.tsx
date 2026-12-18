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
      "Cruza el estado oficial de AWS, Azure, GCP, Cloudflare, OpenAI y tus proveedores personalizados contra las caídas de tus endpoints HTTP.",
  },
  {
    title: "Proveedores propios y Microsoft 365",
    description:
      "Conecta cualquier feed Statuspage API, RSS, Atom o JSON API junto con la integración opcional de Microsoft 365 Graph.",
  },
  {
    title: "Alertas por severidad y SLA",
    description:
      "Actualizaciones en vivo vía SignalR, cálculo continuo de health score, digest diario y notificaciones por correo o webhook.",
  },
];

const WORKFLOW_STEPS = [
  {
    step: "1.",
    title: "Conecta tus endpoints y proveedores",
    description:
      "Registra tus URLs monitoreadas y selecciona los proveedores cloud y regiones de las que depende tu infraestructura.",
  },
  {
    step: "2.",
    title: "Distingue fallo propio vs. caída regional",
    description:
      "Cuando un check falla, la plataforma cruza el horario y la región con los incidentes activos del proveedor.",
  },
  {
    step: "3.",
    title: "Notifica con causa raíz e impacto",
    description:
      "Envía alertas priorizadas por severidad, SLA y clientes afectados desde un único panel operativo.",
  },
];

const CORRELATION_EXAMPLE = [
  { time: "14:21:08", source: "AWS · us-east-1 (API Gateway)", status: "Degradado", metric: "412 ms", tone: "warning" as const },
  { time: "14:21:14", source: "Checkout Webhook", status: "HTTP 503", metric: "920 ms", tone: "danger" as const },
  { time: "14:21:19", source: "Payments API", status: "Operativo", metric: "118 ms", tone: "success" as const },
  { time: "14:21:22", source: "Auth Gateway", status: "Operativo", metric: "142 ms", tone: "success" as const },
];

export function LandingPage() {
  const { isAuthenticated } = useAuth();

  return (
    <div>
      {/* Hero */}
      <section className="border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto max-w-6xl px-4 py-14 sm:px-6 lg:py-20">
          <div className="grid gap-12 lg:grid-cols-[1.05fr_0.95fr] lg:items-start">
            <div>
              <h1 className="text-3xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50 sm:text-5xl">
                Deja de depurar tu código cuando la caída es de tu proveedor cloud
              </h1>
              <p className="mt-4 max-w-xl text-base leading-7 text-zinc-600 dark:text-zinc-400">
                Centraliza el monitoreo de tus endpoints, los feeds de estado de tus proveedores cloud, la correlación de incidentes y las alertas en tiempo real.
              </p>

              <div className="mt-8">
                {isAuthenticated ? (
                  <Link
                    to="/centro-estado-cloud"
                    className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-5 py-2.5 text-sm font-medium text-white transition-colors hover:bg-blue-500"
                  >
                    Ir al Centro de Estado
                    <IconArrowRight className="h-4 w-4" />
                  </Link>
                ) : (
                  <Link
                    to="/register"
                    className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-5 py-2.5 text-sm font-medium text-white transition-colors hover:bg-blue-500"
                  >
                    Crear espacio de monitoreo
                    <IconArrowRight className="h-4 w-4" />
                  </Link>
                )}
              </div>

              <div className="mt-8 flex flex-wrap gap-x-6 gap-y-2 border-t border-zinc-200 pt-5 text-xs text-zinc-500 dark:border-zinc-800 dark:text-zinc-400">
                <span>Multi-tenant aislado</span>
                <span>SignalR en tiempo real</span>
                <span>Despliegue Docker listo para usar</span>
              </div>
            </div>

            {/* Ejemplo de bitácora de correlación (un solo nivel) */}
            <div className="overflow-hidden rounded-md border border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
              <div className="flex items-center justify-between border-b border-zinc-200 bg-zinc-50 px-4 py-2.5 dark:border-zinc-800 dark:bg-zinc-950">
                <span className="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
                  Ejemplo de correlación de incidente
                </span>
                <span className="font-mono text-[11px] text-zinc-500 dark:text-zinc-400">
                  UTC-5 · demo
                </span>
              </div>

              <div className="divide-y divide-zinc-200 dark:divide-zinc-800">
                {CORRELATION_EXAMPLE.map((row) => (
                  <div
                    key={row.source}
                    className="grid grid-cols-[auto_1fr_auto] items-center gap-3 px-4 py-2.5 text-xs"
                  >
                    <span className="font-mono text-[11px] tabular-nums text-zinc-400 dark:text-zinc-500">
                      {row.time}
                    </span>
                    <div className="flex min-w-0 items-center gap-2">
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
                        {row.source}
                      </span>
                    </div>
                    <div className="flex shrink-0 items-center gap-3 tabular-nums">
                      <span className="font-mono text-zinc-500 dark:text-zinc-400">
                        {row.metric}
                      </span>
                      <span
                        className={`text-[11px] font-medium ${
                          row.tone === "success"
                            ? "text-emerald-700 dark:text-emerald-400"
                            : row.tone === "warning"
                              ? "text-amber-700 dark:text-amber-400"
                              : "text-rose-700 dark:text-rose-400"
                        }`}
                      >
                        {row.status}
                      </span>
                    </div>
                  </div>
                ))}
              </div>

              <div className="border-t border-amber-200 bg-amber-50 px-4 py-2.5 text-xs text-amber-900 dark:border-amber-900/40 dark:bg-amber-950/30 dark:text-amber-200">
                Causa probable: degradación activa en <span className="font-mono font-medium">us-east-1</span> coincide con error 503 en Checkout Webhook.
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Capabilities — lista editorial */}
      <section id="features" className="mx-auto max-w-6xl px-4 py-14 sm:px-6">
        <div className="max-w-xl">
          <h2 className="text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            Qué resuelve cuando cae un servicio
          </h2>
          <p className="mt-2 text-sm text-zinc-600 dark:text-zinc-400">
            Cada módulo responde una pregunta concreta durante un incidente.
          </p>
        </div>

        <div className="mt-8 divide-y divide-zinc-200 border-t border-b border-zinc-200 dark:divide-zinc-800 dark:border-zinc-800">
          {CAPABILITIES.map((cap) => (
            <div
              key={cap.title}
              className="grid gap-2 py-5 md:grid-cols-[0.42fr_0.58fr] md:gap-8"
            >
              <h3 className="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
                {cap.title}
              </h3>
              <p className="text-sm leading-6 text-zinc-600 dark:text-zinc-400">
                {cap.description}
              </p>
            </div>
          ))}
        </div>
      </section>

      {/* Workflow — secuencia lineal sin tarjetas */}
      <section id="how-it-works" className="border-t border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto max-w-6xl px-4 py-14 sm:px-6">
          <h2 className="text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            Cómo funciona
          </h2>
          <ol className="mt-8 grid gap-8 md:grid-cols-3">
            {WORKFLOW_STEPS.map((item) => (
              <li
                key={item.step}
                className="border-t border-zinc-200 pt-4 dark:border-zinc-800"
              >
                <div className="flex items-baseline gap-2">
                  <span className="font-mono text-sm font-semibold text-blue-600 dark:text-blue-400">
                    {item.step}
                  </span>
                  <h3 className="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
                    {item.title}
                  </h3>
                </div>
                <p className="mt-2 text-sm leading-6 text-zinc-600 dark:text-zinc-400">
                  {item.description}
                </p>
              </li>
            ))}
          </ol>
        </div>
      </section>
    </div>
  );
}
