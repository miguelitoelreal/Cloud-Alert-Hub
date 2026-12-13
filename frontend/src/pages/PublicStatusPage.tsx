import { useEffect, useState } from "react";
import { useParams } from "react-router-dom";
import { API_BASE_URL } from "../config/env";

interface PublicMonitorItem {
  name: string;
  status: string;
  intervalSeconds: number;
  updatedAtUtc: string;
}

interface PublicIncidentItem {
  providerName: string;
  title: string;
  severity: string;
  region: string;
  occurredAtUtc: string;
}

interface PublicStatusSummary {
  workspaceName: string;
  slug: string;
  overallStatus: "operational" | "degraded" | "outage";
  totalMonitors: number;
  onlineMonitors: number;
  offlineMonitors: number;
  activeCloudIncidents: number;
  checkedAtUtc: string;
  monitors: PublicMonitorItem[];
  activeIncidents: PublicIncidentItem[];
}

export function PublicStatusPage() {
  const { slug = "demo-workspace" } = useParams();
  const [data, setData] = useState<PublicStatusSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  const base = API_BASE_URL || window.location.origin;
  const badgeUrl = `${base}/api/public/status/${encodeURIComponent(slug)}/badge.svg`;
  const markdownSnippet = `![Status](${badgeUrl})`;

  useEffect(() => {
    let active = true;
    const load = async () => {
      try {
        const res = await fetch(`${base}/api/public/status/${encodeURIComponent(slug)}`);
        if (!res.ok) {
          throw new Error(res.status === 404 ? "Workspace no encontrado." : "No se pudo cargar el estado público.");
        }
        const json = (await res.json()) as PublicStatusSummary;
        if (active) {
          setData(json);
          setError(null);
        }
      } catch (err) {
        if (active) {
          setError(err instanceof Error ? err.message : "Error cargando estado público.");
        }
      } finally {
        if (active) setLoading(false);
      }
    };

    void load();
    const timer = setInterval(() => void load(), 30_000);
    return () => {
      active = false;
      clearInterval(timer);
    };
  }, [base, slug]);

  if (loading) {
    return (
      <div className="mx-auto max-w-4xl px-4 py-12 sm:px-6 space-y-4">
        <div className="h-12 animate-pulse rounded-lg bg-zinc-200 dark:bg-zinc-800" />
        <div className="h-48 animate-pulse rounded-lg bg-zinc-200 dark:bg-zinc-800" />
      </div>
    );
  }

  if (error || !data) {
    return (
      <div className="mx-auto max-w-4xl px-4 py-12 sm:px-6">
        <div className="rounded-lg border border-rose-200 bg-rose-50 p-6 text-sm text-rose-800 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300">
          {error ?? "Estado no disponible."}
        </div>
      </div>
    );
  }

  const bannerConfig =
    data.overallStatus === "outage"
      ? {
          cls: "border-rose-200 bg-rose-50 text-rose-900 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-200",
          dot: "bg-rose-600 dark:bg-rose-400",
          label: "Interrupción detectada en servicios monitoreados",
        }
      : data.overallStatus === "degraded"
        ? {
            cls: "border-amber-200 bg-amber-50 text-amber-900 dark:border-amber-900/40 dark:bg-amber-950/30 dark:text-amber-200",
            dot: "bg-amber-600 dark:bg-amber-400",
            label: "Degradación externa en proveedores cloud",
          }
        : {
            cls: "border-emerald-200 bg-emerald-50 text-emerald-900 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-200",
            dot: "bg-emerald-600 dark:bg-emerald-400",
            label: "Todos los sistemas operativos",
          };

  return (
    <div className="mx-auto max-w-4xl px-4 py-10 sm:px-6 space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <div className="text-xs font-medium uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
            Status Page Pública
          </div>
          <h1 className="mt-1 text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            {data.workspaceName}
          </h1>
        </div>
        <img src={badgeUrl} alt="Status badge" className="h-5" />
      </div>

      {/* Overall Status Banner */}
      <div className={`flex flex-wrap items-center justify-between gap-3 rounded-lg border p-4 ${bannerConfig.cls}`}>
        <div className="flex items-center gap-3">
          <span className={`h-2.5 w-2.5 rounded-full ${bannerConfig.dot}`} />
          <span className="text-sm font-semibold">{bannerConfig.label}</span>
        </div>
        <span className="tabular-nums text-xs opacity-80">
          {data.onlineMonitors}/{data.totalMonitors} servicios en línea
        </span>
      </div>

      {/* Monitored Services */}
      <div className="rounded-lg border border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
        <div className="border-b border-zinc-200 px-4 py-3 text-sm font-medium text-zinc-900 dark:border-zinc-800 dark:text-zinc-100">
          Servicios monitoreados
        </div>
        {data.monitors.length === 0 ? (
          <div className="p-4 text-sm text-zinc-500 dark:text-zinc-400">
            No hay servicios registrados en este workspace.
          </div>
        ) : (
          <div className="divide-y divide-zinc-200 dark:divide-zinc-800">
            {data.monitors.map((m) => {
              const isOnline = m.status === "online";
              const isOffline = m.status === "offline";
              return (
                <div key={m.name} className="flex items-center justify-between gap-3 px-4 py-3 text-sm">
                  <span className="font-medium text-zinc-900 dark:text-zinc-100">{m.name}</span>
                  <span
                    className={`inline-flex items-center gap-1.5 rounded border px-2 py-0.5 text-xs font-medium ${
                      isOnline
                        ? "border-emerald-200 bg-emerald-50 text-emerald-700 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300"
                        : isOffline
                          ? "border-rose-200 bg-rose-50 text-rose-700 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300"
                          : "border-zinc-200 bg-zinc-50 text-zinc-600 dark:border-zinc-700 dark:bg-zinc-800 dark:text-zinc-400"
                    }`}
                  >
                    <span
                      className={`h-1.5 w-1.5 rounded-full ${
                        isOnline ? "bg-emerald-500" : isOffline ? "bg-rose-500" : "bg-zinc-400"
                      }`}
                    />
                    {isOnline ? "Operativo" : isOffline ? "Caído" : "Verificando"}
                  </span>
                </div>
              );
            })}
          </div>
        )}
      </div>

      {/* Active Cloud Incidents */}
      {data.activeIncidents.length > 0 && (
        <div className="rounded-lg border border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
          <div className="border-b border-zinc-200 px-4 py-3 text-sm font-medium text-zinc-900 dark:border-zinc-800 dark:text-zinc-100">
            Incidentes cloud activos ({data.activeIncidents.length})
          </div>
          <div className="divide-y divide-zinc-200 dark:divide-zinc-800">
            {data.activeIncidents.map((inc, idx) => (
              <div key={idx} className="px-4 py-3 text-sm">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-medium text-zinc-900 dark:text-zinc-100">
                    {inc.providerName} — {inc.title}
                  </span>
                  {inc.region && (
                    <span className="rounded border border-zinc-200 bg-zinc-50 px-2 py-0.5 font-mono text-[11px] text-zinc-600 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-400">
                      {inc.region}
                    </span>
                  )}
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Embeddable Badge */}
      <div className="rounded-lg border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-zinc-900">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <div className="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
              Incrustar badge de estado en tu README
            </div>
            <div className="mt-1 font-mono text-xs text-zinc-500 dark:text-zinc-400 break-all">
              {markdownSnippet}
            </div>
          </div>
          <button
            type="button"
            onClick={() => {
              void navigator.clipboard.writeText(markdownSnippet);
              setCopied(true);
              setTimeout(() => setCopied(false), 2000);
            }}
            className="rounded-md border border-zinc-300 bg-white px-3 py-1.5 text-xs font-medium text-zinc-700 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-200 dark:hover:bg-zinc-800"
          >
            {copied ? "Copiado" : "Copiar Markdown"}
          </button>
        </div>
      </div>
    </div>
  );
}
