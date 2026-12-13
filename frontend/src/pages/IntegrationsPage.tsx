import { useEffect, useState } from "react";
import {
  getMicrosoftIntegration,
  saveMicrosoftIntegration,
  deleteMicrosoftIntegration,
  testMicrosoftConnection,
  type SaveMicrosoftIntegrationRequest,
} from "../services/microsoftIntegration";
import {
  getManagedCloudProviders,
  createCustomCloudProvider,
  deleteCustomCloudProvider,
  refreshCloudStatus,
  type ManagedCloudProviderDto,
} from "../services/cloudStatus";

const SOURCE_TYPE_OPTIONS = [
  { value: 3, label: "Statuspage API (JSON)" },
  { value: 1, label: "RSS Feed" },
  { value: 2, label: "Atom Feed" },
  { value: 4, label: "JSON API" },
];

const PROVIDER_PRESETS = [
  {
    name: "Stripe",
    sourceType: 3,
    sourceUrl: "https://status.stripe.com/api/v2/incidents.json",
    statusPageUrl: "https://status.stripe.com",
  },
  {
    name: "Supabase",
    sourceType: 3,
    sourceUrl: "https://status.supabase.com/api/v2/incidents.json",
    statusPageUrl: "https://status.supabase.com",
  },
  {
    name: "Datadog",
    sourceType: 3,
    sourceUrl: "https://status.datadoghq.com/api/v2/incidents.json",
    statusPageUrl: "https://status.datadoghq.com",
  },
  {
    name: "Discord",
    sourceType: 3,
    sourceUrl: "https://discordstatus.com/api/v2/incidents.json",
    statusPageUrl: "https://discordstatus.com",
  },
  {
    name: "Atlassian",
    sourceType: 3,
    sourceUrl: "https://status.atlassian.com/api/v2/incidents.json",
    statusPageUrl: "https://status.atlassian.com",
  },
];

export function IntegrationsPage() {
  // Custom cloud providers state
  const [providers, setProviders] = useState<ManagedCloudProviderDto[]>([]);
  const [providersLoading, setProvidersLoading] = useState(true);
  const [providerSaving, setProviderSaving] = useState(false);
  const [providerSyncing, setProviderSyncing] = useState(false);
  const [providerError, setProviderError] = useState<string | null>(null);
  const [providerSuccess, setProviderSuccess] = useState<string | null>(null);
  const [providerForm, setProviderForm] = useState({
    name: "",
    sourceType: 3,
    sourceUrl: "",
    statusPageUrl: "",
  });

  // Microsoft 365 Graph integration state
  const [configured, setConfigured] = useState(false);
  const [microsoftTenantId, setMicrosoftTenantId] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [testing, setTesting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [isEditing, setIsEditing] = useState(false);
  const [showSecret, setShowSecret] = useState(false);
  const [isExpanded, setIsExpanded] = useState(false);

  const [form, setForm] = useState<SaveMicrosoftIntegrationRequest>({
    microsoftTenantId: "",
    clientId: "",
    clientSecret: "",
  });

  const loadProviders = async () => {
    setProvidersLoading(true);
    try {
      const list = await getManagedCloudProviders();
      setProviders(list);
    } catch {
      // Keep UI functional even if provider list fails
    } finally {
      setProvidersLoading(false);
    }
  };

  const loadIntegration = async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await getMicrosoftIntegration();
      setConfigured(data.configured);
      setMicrosoftTenantId(data.microsoftTenantId ?? null);
      if (data.configured && data.microsoftTenantId) {
        setForm((prev) => ({ ...prev, microsoftTenantId: data.microsoftTenantId! }));
      } else {
        setForm({ microsoftTenantId: "", clientId: "", clientSecret: "" });
      }
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "No se pudo cargar la configuración.";
      setError(msg);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadProviders();
    void loadIntegration();
  }, []);

  const handleAddProvider = async (e: React.FormEvent) => {
    e.preventDefault();
    setProviderSaving(true);
    setProviderError(null);
    setProviderSuccess(null);
    try {
      await createCustomCloudProvider({
        name: providerForm.name.trim(),
        sourceType: providerForm.sourceType,
        sourceUrl: providerForm.sourceUrl.trim(),
        statusPageUrl: providerForm.statusPageUrl.trim() || undefined,
      });
      setProviderForm({ name: "", sourceType: 3, sourceUrl: "", statusPageUrl: "" });
      setProviderSuccess("Proveedor agregado. Ya aparece en tu Centro de Estado Cloud.");
      await loadProviders();
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "No se pudo agregar el proveedor.";
      setProviderError(msg);
    } finally {
      setProviderSaving(false);
    }
  };

  const handleDeleteProvider = async (id: string, name: string) => {
    if (!window.confirm(`¿Eliminar el proveedor personalizado "${name}"?`)) return;
    setProviderError(null);
    setProviderSuccess(null);
    try {
      await deleteCustomCloudProvider(id);
      setProviderSuccess(`Proveedor "${name}" eliminado.`);
      await loadProviders();
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "No se pudo eliminar el proveedor.";
      setProviderError(msg);
    }
  };

  const handleSyncNow = async () => {
    setProviderSyncing(true);
    setProviderError(null);
    setProviderSuccess(null);
    try {
      await refreshCloudStatus();
      setProviderSuccess("Sincronización ejecutada correctamente.");
      await loadProviders();
    } catch {
      setProviderError("No se pudo sincronizar en este momento.");
    } finally {
      setProviderSyncing(false);
    }
  };

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setForm((prev) => ({ ...prev, [e.target.name]: e.target.value }));
    setError(null);
    setSuccess(null);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setSuccess(null);
    try {
      await saveMicrosoftIntegration(form);
      await loadIntegration();
      setIsEditing(false);
      setSuccess("Credenciales guardadas correctamente.");
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "No se pudieron guardar las credenciales.";
      setError(msg);
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!window.confirm("¿Seguro que deseas eliminar esta integración?")) return;
    setSaving(true);
    setError(null);
    setSuccess(null);
    try {
      await deleteMicrosoftIntegration();
      await loadIntegration();
      setIsEditing(false);
      setSuccess("Integración eliminada.");
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "No se pudo eliminar la integración.";
      setError(msg);
    } finally {
      setSaving(false);
    }
  };

  const handleTest = async () => {
    setTesting(true);
    setError(null);
    setSuccess(null);
    try {
      const result = await testMicrosoftConnection();
      setSuccess(result.message);
    } catch (err: unknown) {
      const msg =
        (err instanceof Error ? err.message : null) ||
        "La prueba de conexión falló.";
      setError(msg);
    } finally {
      setTesting(false);
    }
  };

  const customProviders = providers.filter((p) => p.isCustom);

  if (loading && providersLoading) {
    return (
      <div className="space-y-4">
        <div className="h-8 w-56 animate-pulse rounded-md bg-zinc-200 dark:bg-zinc-800" />
        <div className="h-44 animate-pulse rounded-lg bg-zinc-200 dark:bg-zinc-800" />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
            Integraciones y Proveedores
          </h1>
          <p className="mt-1 text-sm text-zinc-500 dark:text-zinc-400">
            Agrega cualquier proveedor de estado cloud (Statuspage, RSS, Atom o JSON API) o conecta integraciones empresariales.
          </p>
        </div>
        <button
          type="button"
          onClick={() => void handleSyncNow()}
          disabled={providerSyncing}
          className="rounded-md border border-zinc-300 bg-white px-3.5 py-2 text-xs font-medium text-zinc-700 transition-colors hover:bg-zinc-50 disabled:opacity-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-200 dark:hover:bg-zinc-800"
        >
          {providerSyncing ? "Sincronizando..." : "Sincronizar ahora"}
        </button>
      </div>

      {/* Custom Cloud Providers Section */}
      <div className="rounded-lg border border-zinc-200 bg-white p-5 dark:border-zinc-800 dark:bg-zinc-900">
        <div className="flex flex-wrap items-center justify-between gap-2 pb-4 border-b border-zinc-200 dark:border-zinc-800">
          <div>
            <h2 className="text-base font-semibold text-zinc-900 dark:text-zinc-50">
              Agregar proveedor de preferencia
            </h2>
            <p className="text-xs text-zinc-500 dark:text-zinc-400">
              Elige un preset rápido o ingresa la URL del feed/API de estado de cualquier servicio.
            </p>
          </div>
          <span className="tabular-nums rounded-md border border-zinc-200 bg-zinc-50 px-2.5 py-1 text-xs font-medium text-zinc-600 dark:border-zinc-800 dark:bg-zinc-950 dark:text-zinc-400">
            {customProviders.length} personalizado{customProviders.length === 1 ? "" : "s"}
          </span>
        </div>

        {/* Quick presets */}
        <div className="mt-4 flex flex-wrap items-center gap-1.5">
          <span className="text-xs font-medium text-zinc-500 dark:text-zinc-400 mr-1">Sugeridos:</span>
          {PROVIDER_PRESETS.map((preset) => (
            <button
              key={preset.name}
              type="button"
              onClick={() =>
                setProviderForm({
                  name: preset.name,
                  sourceType: preset.sourceType,
                  sourceUrl: preset.sourceUrl,
                  statusPageUrl: preset.statusPageUrl,
                })
              }
              className="rounded-md border border-zinc-200 bg-zinc-50 px-2.5 py-1 text-xs font-medium text-zinc-700 transition-colors hover:border-blue-500 hover:text-blue-600 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-300 dark:hover:border-blue-500 dark:hover:text-blue-400"
            >
              + {preset.name}
            </button>
          ))}
        </div>

        {providerError && (
          <div className="mt-4 rounded-md border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-800 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300">
            {providerError}
          </div>
        )}
        {providerSuccess && (
          <div className="mt-4 rounded-md border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs text-emerald-800 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300">
            {providerSuccess}
          </div>
        )}

        <form onSubmit={handleAddProvider} className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
              Nombre del proveedor
            </label>
            <input
              type="text"
              required
              placeholder="Ej: Stripe, Railway, AWS..."
              value={providerForm.name}
              onChange={(e) => setProviderForm((p) => ({ ...p, name: e.target.value }))}
              className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 placeholder:text-zinc-400 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100 dark:placeholder:text-zinc-500"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
              Tipo de fuente
            </label>
            <select
              value={providerForm.sourceType}
              onChange={(e) => setProviderForm((p) => ({ ...p, sourceType: Number(e.target.value) }))}
              className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100"
            >
              {SOURCE_TYPE_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
              URL del feed o API de estado
            </label>
            <input
              type="url"
              required
              placeholder="https://status.ejemplo.com/api/v2/incidents.json"
              value={providerForm.sourceUrl}
              onChange={(e) => setProviderForm((p) => ({ ...p, sourceUrl: e.target.value }))}
              className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 placeholder:text-zinc-400 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100 dark:placeholder:text-zinc-500"
            />
          </div>

          <div className="flex items-end gap-2">
            <div className="flex-1">
              <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
                Página pública (opcional)
              </label>
              <input
                type="url"
                placeholder="https://status.ejemplo.com"
                value={providerForm.statusPageUrl}
                onChange={(e) => setProviderForm((p) => ({ ...p, statusPageUrl: e.target.value }))}
                className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 placeholder:text-zinc-400 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100 dark:placeholder:text-zinc-500"
              />
            </div>
            <button
              type="submit"
              disabled={providerSaving}
              className="shrink-0 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white transition-colors hover:bg-blue-500 disabled:opacity-50"
            >
              {providerSaving ? "Agregando..." : "Agregar"}
            </button>
          </div>
        </form>

        {/* Custom providers list */}
        {customProviders.length > 0 && (
          <div className="mt-5 divide-y divide-zinc-200 rounded-md border border-zinc-200 dark:divide-zinc-800 dark:border-zinc-800">
            {customProviders.map((p) => (
              <div key={p.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 text-sm">
                <div className="min-w-0">
                  <div className="font-medium text-zinc-900 dark:text-zinc-100">{p.name}</div>
                  <div className="truncate font-mono text-xs text-zinc-500 dark:text-zinc-400">
                    {p.sourceUrl}
                  </div>
                </div>
                <div className="flex items-center gap-2">
                  <span className="rounded border border-zinc-200 bg-zinc-50 px-2 py-0.5 text-[11px] font-medium text-zinc-600 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-400">
                    {SOURCE_TYPE_OPTIONS.find((o) => o.value === p.sourceType)?.label ?? "Personalizado"}
                  </span>
                  <button
                    type="button"
                    onClick={() => void handleDeleteProvider(p.id, p.name)}
                    className="rounded-md border border-rose-200 bg-rose-50 px-2.5 py-1 text-xs font-medium text-rose-700 hover:bg-rose-100 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300 dark:hover:bg-rose-950/50"
                  >
                    Eliminar
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Microsoft 365 Graph Integration Card */}
      <div className="rounded-lg border border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
        <button
          type="button"
          onClick={() => setIsExpanded((v) => !v)}
          className="flex w-full items-center justify-between gap-4 p-5 text-left"
        >
          <div className="flex items-center gap-3.5">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-md border border-zinc-200 bg-zinc-50 dark:border-zinc-800 dark:bg-zinc-950">
              <svg className="h-5 w-5" viewBox="0 0 21 21" fill="none">
                <rect x="1" y="1" width="9" height="9" fill="#F25022" />
                <rect x="11" y="1" width="9" height="9" fill="#7FBA00" />
                <rect x="1" y="11" width="9" height="9" fill="#00A4EF" />
                <rect x="11" y="11" width="9" height="9" fill="#FFB900" />
              </svg>
            </div>
            <div>
              <div className="flex items-center gap-2.5">
                <span className="text-sm font-semibold text-zinc-900 dark:text-zinc-50">
                  Microsoft 365 (Microsoft Graph)
                </span>
                <span
                  className={`inline-flex items-center gap-1.5 rounded-full px-2 py-0.5 text-[11px] font-medium ${
                    configured
                      ? "bg-emerald-50 text-emerald-700 border border-emerald-200 dark:bg-emerald-950/30 dark:text-emerald-300 dark:border-emerald-900/40"
                      : "bg-zinc-100 text-zinc-600 border border-zinc-200 dark:bg-zinc-800 dark:text-zinc-400 dark:border-zinc-700"
                  }`}
                >
                  <span className={`h-1.5 w-1.5 rounded-full ${configured ? "bg-emerald-500" : "bg-zinc-400"}`} />
                  {configured ? "Conectado" : "Opcional"}
                </span>
              </div>
              <p className="mt-0.5 text-xs text-zinc-500 dark:text-zinc-400">
                Conecta tu tenant de Azure AD para leer Service Health de Microsoft 365.
              </p>
            </div>
          </div>
          <svg
            className={`h-4 w-4 shrink-0 text-zinc-400 transition-transform ${isExpanded ? "rotate-180" : ""}`}
            fill="none"
            viewBox="0 0 24 24"
            stroke="currentColor"
            strokeWidth={2}
          >
            <path strokeLinecap="round" strokeLinejoin="round" d="M19 9l-7 7-7-7" />
          </svg>
        </button>

        {isExpanded && (
          <div className="border-t border-zinc-200 p-5 dark:border-zinc-800 space-y-4">
            {error && (
              <div className="rounded-md border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-800 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300">
                {error}
              </div>
            )}
            {success && (
              <div className="rounded-md border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs text-emerald-800 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300">
                {success}
              </div>
            )}

            {configured && !isEditing ? (
              <div className="space-y-3">
                <div className="rounded-md border border-zinc-200 bg-zinc-50 p-3 dark:border-zinc-800 dark:bg-zinc-950">
                  <div className="text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                    Microsoft Tenant ID
                  </div>
                  <div className="mt-1 font-mono text-xs text-zinc-800 dark:text-zinc-200">
                    {microsoftTenantId}
                  </div>
                </div>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => void handleTest()}
                    disabled={testing}
                    className="rounded-md bg-blue-600 px-3.5 py-2 text-xs font-medium text-white hover:bg-blue-500 disabled:opacity-50"
                  >
                    {testing ? "Probando..." : "Probar conexión"}
                  </button>
                  <button
                    type="button"
                    onClick={() => setIsEditing(true)}
                    className="rounded-md border border-zinc-300 bg-white px-3.5 py-2 text-xs font-medium text-zinc-700 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-200 dark:hover:bg-zinc-800"
                  >
                    Editar credenciales
                  </button>
                  <button
                    type="button"
                    onClick={() => void handleDelete()}
                    disabled={saving}
                    className="rounded-md border border-rose-200 bg-rose-50 px-3.5 py-2 text-xs font-medium text-rose-700 hover:bg-rose-100 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300"
                  >
                    Eliminar
                  </button>
                </div>
              </div>
            ) : (
              <form onSubmit={handleSubmit} className="space-y-3">
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                  <div>
                    <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
                      Tenant ID
                    </label>
                    <input
                      type="text"
                      name="microsoftTenantId"
                      required
                      value={form.microsoftTenantId}
                      onChange={handleChange}
                      placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
                      className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 font-mono text-xs text-zinc-900 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
                      Client ID
                    </label>
                    <input
                      type="text"
                      name="clientId"
                      required
                      value={form.clientId}
                      onChange={handleChange}
                      placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
                      className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 font-mono text-xs text-zinc-900 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block text-xs font-medium text-zinc-700 dark:text-zinc-300">
                      Client Secret
                    </label>
                    <div className="relative">
                      <input
                        type={showSecret ? "text" : "password"}
                        name="clientSecret"
                        required
                        value={form.clientSecret}
                        onChange={handleChange}
                        placeholder="••••••••••••••••"
                        className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2 pr-14 font-mono text-xs text-zinc-900 focus:border-blue-600 focus:outline-none dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100"
                      />
                      <button
                        type="button"
                        onClick={() => setShowSecret((v) => !v)}
                        className="absolute inset-y-0 right-0 px-2.5 text-[11px] font-medium text-zinc-500 hover:text-zinc-800 dark:hover:text-zinc-200"
                      >
                        {showSecret ? "Ocultar" : "Ver"}
                      </button>
                    </div>
                  </div>
                </div>
                <div className="flex items-center gap-2">
                  <button
                    type="submit"
                    disabled={saving}
                    className="rounded-md bg-blue-600 px-4 py-2 text-xs font-medium text-white hover:bg-blue-500 disabled:opacity-50"
                  >
                    {saving ? "Guardando..." : "Guardar credenciales"}
                  </button>
                  {isEditing && (
                    <button
                      type="button"
                      onClick={() => setIsEditing(false)}
                      className="rounded-md border border-zinc-300 bg-white px-3.5 py-2 text-xs font-medium text-zinc-700 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-200"
                    >
                      Cancelar
                    </button>
                  )}
                </div>
              </form>
            )}
          </div>
        )}
      </div>
    </div>
  );
}
