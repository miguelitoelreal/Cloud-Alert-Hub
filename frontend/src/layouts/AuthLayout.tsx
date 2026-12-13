import { Link, Outlet } from "react-router-dom";
import { CloudAlertLogo } from "../components/CloudAlertLogo";

function IconCheck(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2.5} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <polyline points="20 6 9 17 4 12" />
    </svg>
  );
}

export function AuthLayout() {
  return (
    <main className="min-h-screen bg-zinc-50 text-zinc-900 dark:bg-zinc-950 dark:text-zinc-50">
      <div className="mx-auto flex min-h-screen max-w-6xl items-center px-6 py-12">
        <div className="grid w-full gap-12 lg:grid-cols-[1.05fr_0.95fr] lg:items-center">
          {/* Left: Branding */}
          <section className="hidden space-y-8 lg:block">
            <Link
              to="/"
              className="inline-flex items-center gap-2 text-sm font-medium text-zinc-500 transition-colors hover:text-zinc-900 dark:text-zinc-400 dark:hover:text-zinc-100"
            >
              <svg className="h-4 w-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
                <line x1="19" y1="12" x2="5" y2="12" />
                <polyline points="12 19 5 12 12 5" />
              </svg>
              Volver al inicio
            </Link>

            <div className="flex items-center gap-3">
              <CloudAlertLogo className="h-9 w-9" />
              <div>
                <div className="text-sm font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
                  Cloud Alert Hub
                </div>
                <div className="text-[11px] font-medium uppercase tracking-[0.14em] text-zinc-500">
                  Observabilidad Cloud
                </div>
              </div>
            </div>

            <div>
              <h1 className="max-w-xl text-3xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50 md:text-4xl">
                Monitoreo, incidentes y estado cloud en una sola plataforma
              </h1>
              <p className="mt-3 max-w-lg text-sm leading-6 text-zinc-600 dark:text-zinc-400 md:text-base">
                Centraliza uptime de tus endpoints, feeds de proveedores cloud, correlación de incidentes y alertas en tiempo real.
              </p>
            </div>

            <div className="grid gap-3 sm:grid-cols-2">
              {[
                "Centro de Monitoreo con estado operativo",
                "Actualizaciones en vivo con SignalR",
                "Proveedores cloud personalizados",
                "Timeline de incidentes con traducción",
              ].map((item) => (
                <div
                  key={item}
                  className="flex items-start gap-3 rounded-lg border border-zinc-200 bg-white p-3.5 text-sm text-zinc-700 dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-300"
                >
                  <div className="mt-0.5 inline-flex rounded bg-blue-600/10 p-1 dark:bg-blue-500/15">
                    <IconCheck className="h-3.5 w-3.5 text-blue-600 dark:text-blue-400" />
                  </div>
                  <span>{item}</span>
                </div>
              ))}
            </div>
          </section>

          {/* Right: Form */}
          <section className="w-full">
            <Outlet />
          </section>
        </div>
      </div>
    </main>
  );
}
