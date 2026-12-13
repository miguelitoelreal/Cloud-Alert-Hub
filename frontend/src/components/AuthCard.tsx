import { Link } from "react-router-dom";
import { CloudAlertLogo } from "./CloudAlertLogo";
import { FormField } from "./FormField";

function IconMail(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <rect x="2" y="4" width="20" height="16" rx="2" />
      <path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7" />
    </svg>
  );
}
function IconLock(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <rect x="3" y="11" width="18" height="11" rx="2" ry="2" />
      <path d="M7 11V7a5 5 0 0 1 10 0v4" />
    </svg>
  );
}
function IconUser(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
      <circle cx="12" cy="7" r="4" />
    </svg>
  );
}
function IconShieldCheck(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
      <polyline points="9 12 12 15 16 10" />
    </svg>
  );
}
function IconArrowRight(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <line x1="5" y1="12" x2="19" y2="12" />
      <polyline points="12 5 19 12 12 19" />
    </svg>
  );
}
function IconEye(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" />
      <circle cx="12" cy="12" r="3" />
    </svg>
  );
}
function IconEyeOff(props: React.SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19m-6.72-1.07a3 3 0 1 1-4.24-4.24" />
      <line x1="1" y1="1" x2="23" y2="23" />
    </svg>
  );
}

function getFieldIcon(type: string) {
  switch (type) {
    case "email": return IconMail;
    case "password": return IconLock;
    case "name": return IconUser;
    default: return IconShieldCheck;
  }
}

type AuthField = {
  id: string;
  label: string;
  type?: string;
  value: string;
  placeholder?: string;
  autoComplete?: string;
  error?: string | null;
  hint?: string;
  onChange: (value: string) => void;
  onBlur: () => void;
  togglePassword?: () => void;
  passwordVisible?: boolean;
};

type AuthCardProps = {
  eyebrow: string;
  title: string;
  description: string;
  submitLabel: string;
  isSubmitting?: boolean;
  error?: string | null;
  fields: AuthField[];
  footerText: string;
  footerLinkLabel: string;
  footerLinkTo: string;
  onSubmit: (event: React.FormEvent<HTMLFormElement>) => void | Promise<void>;
};

export function AuthCard({
  eyebrow,
  title,
  description,
  submitLabel,
  isSubmitting,
  error,
  fields,
  footerText,
  footerLinkLabel,
  footerLinkTo,
  onSubmit,
}: AuthCardProps) {
  return (
    <div className="mx-auto w-full max-w-md">
      {/* Mobile logo */}
      <div className="mb-8 flex items-center gap-3 lg:hidden">
        <CloudAlertLogo className="h-8 w-8" />
        <div>
          <div className="text-sm font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">Cloud Alert</div>
          <div className="text-[10px] font-medium uppercase tracking-[0.15em] text-zinc-500">Hub</div>
        </div>
      </div>

      <div className="rounded-lg border border-zinc-200 bg-white p-7 dark:border-zinc-800 dark:bg-zinc-900">
        <div className="text-[11px] font-semibold uppercase tracking-[0.14em] text-blue-600 dark:text-blue-400">
          {eyebrow}
        </div>
        <h2 className="mt-2 text-xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">{title}</h2>
        <p className="mt-1.5 text-sm leading-6 text-zinc-500 dark:text-zinc-400">{description}</p>

        <form className="mt-6 space-y-4" onSubmit={onSubmit}>
          {error ? (
            <div className="rounded-md border border-rose-200 bg-rose-50 px-3 py-2.5 text-sm text-rose-700 dark:border-rose-500/30 dark:bg-rose-950/40 dark:text-rose-300">
              {error}
            </div>
          ) : null}

          {fields.map((field) => {
            const FieldIcon = getFieldIcon(field.id.includes("email") ? "email" : field.id.includes("password") ? "password" : field.id.includes("name") ? "name" : "");
            return (
              <FormField
                key={field.id}
                label={field.label}
                htmlFor={field.id}
                error={field.error}
                hint={field.hint}
                labelClassName="text-zinc-700 dark:text-zinc-300 text-xs font-medium"
                hintClassName="text-zinc-500 text-xs"
                errorClassName="text-rose-500 dark:text-rose-400 text-xs"
              >
                <div className="relative">
                  <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3 text-zinc-400 dark:text-zinc-500">
                    <FieldIcon className="h-4 w-4" />
                  </div>
                  <input
                    id={field.id}
                    type={field.type ?? "text"}
                    value={field.value}
                    placeholder={field.placeholder}
                    autoComplete={field.autoComplete}
                    onChange={(event) => field.onChange(event.target.value)}
                    onBlur={field.onBlur}
                    className={`w-full rounded-md border border-zinc-300 bg-white py-2.5 pl-9 text-sm text-zinc-900 placeholder:text-zinc-400 transition-colors focus:border-blue-600 focus:outline-none focus:ring-1 focus:ring-blue-600 dark:border-zinc-700 dark:bg-zinc-950 dark:text-zinc-100 dark:placeholder:text-zinc-600 dark:focus:border-blue-500 dark:focus:ring-blue-500 ${field.togglePassword ? "pr-10" : "pr-3.5"}`}
                  />
                  {field.togglePassword ? (
                    <button
                      type="button"
                      onClick={field.togglePassword}
                      tabIndex={-1}
                      className="absolute inset-y-0 right-0 flex items-center pr-3 text-zinc-400 transition-colors hover:text-zinc-600 dark:text-zinc-500 dark:hover:text-zinc-300"
                      aria-label={field.passwordVisible ? "Ocultar contraseña" : "Mostrar contraseña"}
                    >
                      {field.passwordVisible ? (
                        <IconEyeOff className="h-4 w-4" />
                      ) : (
                        <IconEye className="h-4 w-4" />
                      )}
                    </button>
                  ) : null}
                </div>
              </FormField>
            );
          })}

          <div className="pt-1">
            <button
              type="submit"
              disabled={isSubmitting}
              className="w-full rounded-md bg-blue-600 px-4 py-2.5 text-sm font-medium text-white transition-colors duration-150 hover:bg-blue-500 active:scale-[0.99] disabled:cursor-not-allowed disabled:opacity-60"
            >
              <span className="flex items-center justify-center gap-2">
                {isSubmitting ? (
                  <>
                    <svg className="h-4 w-4 animate-spin" viewBox="0 0 24 24" fill="none">
                      <circle cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" strokeDasharray="60" strokeDashoffset="20" strokeLinecap="round" />
                    </svg>
                    Procesando...
                  </>
                ) : (
                  <>
                    {submitLabel}
                    <IconArrowRight className="h-4 w-4" />
                  </>
                )}
              </span>
            </button>
          </div>
        </form>

        <div className="mt-6 text-center text-sm text-zinc-500 dark:text-zinc-400">
          {footerText}{" "}
          <Link
            to={footerLinkTo}
            className="font-medium text-blue-600 transition-colors hover:text-blue-500 dark:text-blue-400 dark:hover:text-blue-300"
          >
            {footerLinkLabel}
          </Link>
        </div>
      </div>
    </div>
  );
}
