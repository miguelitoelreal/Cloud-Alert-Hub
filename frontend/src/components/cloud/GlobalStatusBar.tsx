import type { CloudStatusOverviewDto } from "../../types/cloudStatus";

export function GlobalStatusBar({
  summary,
  isLoading,
}: {
  summary?: CloudStatusOverviewDto["summary"];
  isLoading: boolean;
}) {
  if (isLoading) {
    return (
      <div className="flex items-center gap-2 rounded-lg border border-zinc-200 bg-zinc-100 px-3 py-2 text-xs text-zinc-600 animate-pulse dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400">
        Cargando estado del ecosistema...
      </div>
    );
  }
  const active = summary?.activeIncidents ?? 0;
  const critical = summary?.criticalOutages ?? 0;
  const total = summary?.totalProviders ?? 0;
  const operational = summary?.operationalServices ?? 0;

  if (active === 0) {
    return (
      <div className="flex items-center gap-2 rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs text-emerald-800 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300">
        <span className="h-2 w-2 rounded-full bg-emerald-600 dark:bg-emerald-400" />
        <span className="font-medium">Todos los servicios operativos</span>
        <span className="text-emerald-700/80 dark:text-emerald-300/80">
          · {operational}/{total} proveedores saludables
        </span>
      </div>
    );
  }
  if (critical > 0) {
    return (
      <div className="flex items-center gap-2 rounded-lg border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-800 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300">
        <span className="h-2 w-2 rounded-full bg-rose-600 animate-pulse dark:bg-rose-400" />
        <span className="font-medium">
          {critical} outage{critical > 1 ? "s" : ""} crítico{critical > 1 ? "s" : ""} activo{critical > 1 ? "s" : ""}
        </span>
        <span className="text-rose-700/80 dark:text-rose-300/80">
          · {active} incidente{active > 1 ? "s" : ""} en total
        </span>
      </div>
    );
  }
  return (
    <div className="flex items-center gap-2 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-800 dark:border-amber-900/40 dark:bg-amber-950/30 dark:text-amber-300">
      <span className="h-2 w-2 rounded-full bg-amber-600 dark:bg-amber-400" />
      <span className="font-medium">
        {active} incidente{active > 1 ? "s" : ""} activo{active > 1 ? "s" : ""}
      </span>
      <span className="text-amber-700/80 dark:text-amber-300/80">
        · {operational}/{total} proveedores operativos
      </span>
    </div>
  );
}
