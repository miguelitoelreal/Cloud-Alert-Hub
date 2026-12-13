import { useMemo, useState } from "react";
import {
  ComposableMap,
  Geographies,
  Geography,
  Marker,
  ZoomableGroup,
} from "react-simple-maps";
import { resolveIncidentLocation } from "../data/cloudRegions";
import { useTheme } from "../hooks/useTheme";
import { CloudIncidentSeverity, type CloudIncidentStatus } from "../types/cloudStatus";

const GEO_URL = "https://cdn.jsdelivr.net/npm/world-atlas@2/countries-110m.json";

export interface MapIncident {
  id: string;
  title: string;
  description: string;
  severity: number;
  status: CloudIncidentStatus;
  region?: string | null;
  isActive: boolean;
  occurredAt: string;
  lastUpdatedAt: string;
  providerName: string;
  providerLogoUrl?: string | null;
}

export interface RegionStats {
  name: string;
  lat: number;
  lon: number;
  totalIncidents: number;
  activeIncidents: number;
  highestSeverity: number;
  providers: Set<string>;
  incidents: MapIncident[];
}

export interface CloudRegionMapProps {
  incidents: MapIncident[];
  onRegionClick?: (stats: RegionStats) => void;
}

function computeRegionStats(incidents: MapIncident[]): RegionStats[] {
  const map = new Map<string, RegionStats>();

  for (const incident of incidents) {
    const loc = resolveIncidentLocation(incident.region, incident.title, incident.description);
    const key = `${loc.lat},${loc.lon}`;
    let entry = map.get(key);
    if (!entry) {
      entry = {
        name: loc.label,
        lat: loc.lat,
        lon: loc.lon,
        totalIncidents: 0,
        activeIncidents: 0,
        highestSeverity: 0,
        providers: new Set<string>(),
        incidents: [],
      };
      map.set(key, entry);
    }

    entry.totalIncidents++;
    if (incident.isActive) entry.activeIncidents++;
    if (incident.severity > entry.highestSeverity) entry.highestSeverity = incident.severity;
    entry.providers.add(incident.providerName);
    entry.incidents.push(incident);
  }

  return Array.from(map.values()).sort(
    (a, b) => b.totalIncidents - a.totalIncidents,
  );
}

function severityColor(severity: number): string {
  switch (severity) {
    case CloudIncidentSeverity.Critical:
      return "#e11d48";
    case CloudIncidentSeverity.Major:
      return "#ea580c";
    case CloudIncidentSeverity.Minor:
      return "#d97706";
    case CloudIncidentSeverity.Informational:
      return "#2563eb";
    default:
      return "#52525b";
  }
}

function severityLabel(severity: number): string {
  switch (severity) {
    case CloudIncidentSeverity.Critical:
      return "Crítica";
    case CloudIncidentSeverity.Major:
      return "Mayor";
    case CloudIncidentSeverity.Minor:
      return "Menor";
    case CloudIncidentSeverity.Informational:
      return "Informativa";
    default:
      return "Sin clasificar";
  }
}

function pulseClass(severity: number): string {
  if (severity >= CloudIncidentSeverity.Critical) return "animate-ping";
  if (severity >= CloudIncidentSeverity.Major) return "animate-pulse";
  return "";
}

export function CloudRegionMap({ incidents, onRegionClick }: CloudRegionMapProps) {
  const { theme } = useTheme();
  const isDark = theme === "dark";
  const regions = useMemo(() => computeRegionStats(incidents), [incidents]);
  const [zoom, setZoom] = useState(1);
  const [center, setCenter] = useState<[number, number]>([10, 22]);
  const [tooltip, setTooltip] = useState<{
    x: number;
    y: number;
    region: RegionStats;
  } | null>(null);

  const maxCount = useMemo(() => {
    return regions.reduce((m, r) => Math.max(m, r.totalIncidents), 1);
  }, [regions]);

  function radiusFor(count: number): number {
    const ratio = count / maxCount;
    return 5 + ratio * 12;
  }

  const hasRegions = regions.length > 0;

  return (
    <div className="relative overflow-hidden rounded-lg border border-zinc-200 dark:border-zinc-800">
      {!hasRegions && (
        <div className="absolute inset-0 z-10 flex items-center justify-center bg-white/70 dark:bg-zinc-950/70">
          <div className="rounded-lg border border-dashed border-zinc-300 bg-white p-6 text-center dark:border-zinc-700 dark:bg-zinc-900">
            <div className="text-sm font-medium text-zinc-900 dark:text-zinc-100">
              No hay incidencias para mostrar en el mapa
            </div>
            <div className="mt-1 max-w-xs text-xs text-zinc-500 dark:text-zinc-400">
              Ajusta los filtros activos para visualizar incidentes por región.
            </div>
          </div>
        </div>
      )}

      {/* Zoom Controls */}
      <div className="absolute right-3 top-3 z-10 flex flex-col gap-1">
        <button
          type="button"
          onClick={() => setZoom((z) => Math.min(8, z * 1.4))}
          className="flex h-7 w-7 items-center justify-center rounded-md border border-zinc-300 bg-white text-xs font-semibold text-zinc-700 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-200 dark:hover:bg-zinc-800"
          title="Acercar"
        >
          +
        </button>
        <button
          type="button"
          onClick={() => setZoom((z) => Math.max(1, z / 1.4))}
          className="flex h-7 w-7 items-center justify-center rounded-md border border-zinc-300 bg-white text-xs font-semibold text-zinc-700 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-200 dark:hover:bg-zinc-800"
          title="Alejar"
        >
          −
        </button>
        <button
          type="button"
          onClick={() => {
            setZoom(1);
            setCenter([10, 22]);
          }}
          className="flex h-7 w-7 items-center justify-center rounded-md border border-zinc-300 bg-white text-[10px] font-medium text-zinc-600 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-300 dark:hover:bg-zinc-800"
          title="Restablecer vista"
        >
          1x
        </button>
      </div>

      <ComposableMap
        projection="geoMercator"
        projectionConfig={{ scale: 135, center: [10, 22] }}
        style={{
          width: "100%",
          height: "460px",
          background: isDark ? "#09090b" : "#f4f4f5",
        }}
      >
        <ZoomableGroup
          zoom={zoom}
          minZoom={1}
          maxZoom={8}
          center={center}
          onMoveEnd={(_event: unknown, pos: { coordinates: [number, number]; zoom: number }) => {
            setCenter(pos.coordinates);
            setZoom(pos.zoom);
          }}
        >
          <Geographies geography={GEO_URL}>
            {({ geographies }) =>
              geographies.map((geo) => (
                <Geography
                  key={geo.rsmKey}
                  geography={geo}
                  fill={isDark ? "#18181b" : "#e4e4e7"}
                  stroke={isDark ? "#27272a" : "#d4d4d8"}
                  strokeWidth={0.6}
                  style={{
                    default: { outline: "none" },
                    hover: { fill: isDark ? "#27272a" : "#d4d4d8", outline: "none" },
                    pressed: { outline: "none" },
                  }}
                />
              ))
            }
          </Geographies>

          {regions.map((region) => {
            const r = radiusFor(region.totalIncidents);
            const color = severityColor(region.highestSeverity);
            const pulse = pulseClass(region.highestSeverity);

            return (
              <Marker
                key={`${region.lat}-${region.lon}`}
                coordinates={[region.lon, region.lat]}
              >
                {region.activeIncidents > 0 && region.highestSeverity >= CloudIncidentSeverity.Major && (
                  <circle
                    cx={0}
                    cy={0}
                    r={r + 5}
                    fill={color}
                    opacity={0.22}
                    className={pulse}
                  />
                )}
                <circle
                  cx={0}
                  cy={0}
                  r={r}
                  fill={color}
                  stroke={isDark ? "#09090b" : "#ffffff"}
                  strokeWidth={1.75}
                  className="cursor-pointer transition-opacity duration-150 hover:opacity-85"
                  onMouseEnter={(e) => {
                    setTooltip({ x: e.clientX, y: e.clientY, region });
                  }}
                  onMouseMove={(e) => {
                    setTooltip({ x: e.clientX, y: e.clientY, region });
                  }}
                  onMouseLeave={() => setTooltip(null)}
                  onClick={() => onRegionClick?.(region)}
                />
                {r > 9 && (
                  <text
                    x={0}
                    y={-r - 6}
                    textAnchor="middle"
                    className="pointer-events-none select-none text-[10px] font-medium"
                    fill={isDark ? "#f4f4f5" : "#18181b"}
                  >
                    {region.name.length > 16 ? region.name.slice(0, 14) + "…" : region.name}
                  </text>
                )}
              </Marker>
            );
          })}
        </ZoomableGroup>
      </ComposableMap>

      {/* Tooltip */}
      {tooltip && (
        <div
          className="pointer-events-none fixed z-50 max-w-xs rounded-lg border border-zinc-200 bg-white p-3 text-xs dark:border-zinc-700 dark:bg-zinc-900"
          style={{
            left: tooltip.x + 12,
            top: tooltip.y - 12,
          }}
        >
          <div className="mb-1 text-sm font-semibold text-zinc-900 dark:text-zinc-100">
            {tooltip.region.name}
          </div>
          <div className="space-y-1 text-zinc-600 dark:text-zinc-300">
            <div className="tabular-nums">
              <span className="font-medium">{tooltip.region.totalIncidents}</span>{" "}
              incidencia{tooltip.region.totalIncidents !== 1 ? "s" : ""}
            </div>
            {tooltip.region.activeIncidents > 0 && (
              <div className="tabular-nums text-amber-600 dark:text-amber-400">
                <span className="font-medium">{tooltip.region.activeIncidents}</span> activa
                {tooltip.region.activeIncidents !== 1 ? "s" : ""}
              </div>
            )}
            <div>
              Severidad máxima:{" "}
              <span
                className="font-semibold"
                style={{ color: severityColor(tooltip.region.highestSeverity) }}
              >
                {severityLabel(tooltip.region.highestSeverity)}
              </span>
            </div>
            <div className="text-zinc-500 dark:text-zinc-400">
              Proveedores: {Array.from(tooltip.region.providers).join(", ")}
            </div>
          </div>
          <div className="mt-1 text-[10px] text-zinc-400 dark:text-zinc-500">Clic para ver detalle</div>
        </div>
      )}

      {/* Legend */}
      <div className="absolute bottom-3 left-3 rounded-md border border-zinc-200 bg-white/95 p-2.5 text-[10px] dark:border-zinc-800 dark:bg-zinc-900/95">
        <div className="mb-1 font-semibold text-zinc-700 dark:text-zinc-300">Severidad</div>
        <div className="space-y-1">
          {[
            { label: "Crítica", color: "#e11d48" },
            { label: "Mayor", color: "#ea580c" },
            { label: "Menor", color: "#d97706" },
            { label: "Informativa", color: "#2563eb" },
          ].map((item) => (
            <div key={item.label} className="flex items-center gap-1.5">
              <span
                className="inline-block h-2 w-2 rounded-full"
                style={{ backgroundColor: item.color }}
              />
              <span className="text-zinc-600 dark:text-zinc-300">{item.label}</span>
            </div>
          ))}
        </div>
        <div className="mt-2 border-t border-zinc-200 pt-1 text-zinc-500 dark:border-zinc-800 dark:text-zinc-400">
          Tamaño = cantidad
        </div>
      </div>
    </div>
  );
}
