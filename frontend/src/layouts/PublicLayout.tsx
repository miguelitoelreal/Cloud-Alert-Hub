import { Link, Outlet } from "react-router-dom";
import { useAuth } from "../hooks/useAuth";
import { CloudAlertLogo } from "../components/CloudAlertLogo";

export function PublicLayout() {
  const { isAuthenticated } = useAuth();

  return (
    <div className="flex min-h-screen flex-col bg-zinc-50 text-zinc-900 dark:bg-zinc-950 dark:text-zinc-50">
      <header className="sticky top-0 z-30 border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3.5 sm:px-6">
          <Link to="/" className="flex min-w-0 items-center gap-2.5">
            <CloudAlertLogo className="h-7 w-7" />
            <span className="text-sm font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
              Cloud Alert Hub
            </span>
          </Link>

          <nav className="hidden items-center gap-6 text-xs font-medium text-zinc-600 dark:text-zinc-400 md:flex">
            <a href="#features" className="transition-colors hover:text-zinc-900 dark:hover:text-zinc-100">
              Capacidades
            </a>
            <a href="#how-it-works" className="transition-colors hover:text-zinc-900 dark:hover:text-zinc-100">
              Cómo funciona
            </a>
          </nav>

          <div className="flex items-center gap-2.5">
            {isAuthenticated ? (
              <Link
                to="/centro-estado-cloud"
                className="rounded-md bg-blue-600 px-3.5 py-2 text-xs font-medium text-white transition-colors hover:bg-blue-500"
              >
                Ir al panel
              </Link>
            ) : (
              <>
                <Link
                  to="/login"
                  className="rounded-md border border-zinc-300 bg-white px-3.5 py-2 text-xs font-medium text-zinc-700 transition-colors hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-200 dark:hover:bg-zinc-800"
                >
                  Iniciar sesión
                </Link>
                <Link
                  to="/register"
                  className="rounded-md bg-blue-600 px-3.5 py-2 text-xs font-medium text-white transition-colors hover:bg-blue-500"
                >
                  Crear cuenta
                </Link>
              </>
            )}
          </div>
        </div>
      </header>

      <div className="flex-1">
        <Outlet />
      </div>

      <footer className="border-t border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto flex max-w-6xl flex-col gap-4 px-4 py-6 text-xs text-zinc-500 sm:flex-row sm:items-center sm:justify-between sm:px-6 dark:text-zinc-400">
          <div className="flex items-center gap-2.5">
            <CloudAlertLogo className="h-5 w-5" />
            <span className="font-medium text-zinc-900 dark:text-zinc-100">Cloud Alert Hub</span>
            <span className="hidden sm:inline text-zinc-400 dark:text-zinc-600">·</span>
            <span className="hidden sm:inline">Observabilidad cloud en tiempo real</span>
          </div>

          <div className="flex flex-wrap items-center gap-5">
            <Link to="/login" className="transition-colors hover:text-zinc-900 dark:hover:text-zinc-100">
              Iniciar sesión
            </Link>
            <Link to="/register" className="transition-colors hover:text-zinc-900 dark:hover:text-zinc-100">
              Crear cuenta
            </Link>
            <Link to="/centro-estado-cloud" className="transition-colors hover:text-zinc-900 dark:hover:text-zinc-100">
              Centro de Estado Cloud
            </Link>
          </div>
        </div>
      </footer>
    </div>
  );
}
