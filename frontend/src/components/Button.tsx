type ButtonVariant = "primary" | "secondary" | "danger";

type ButtonProps = {
  children: React.ReactNode;
  type?: "button" | "submit";
  variant?: ButtonVariant;
  disabled?: boolean;
  isLoading?: boolean;
  className?: string;
  onClick?: () => void;
  title?: string;
};

function classesForVariant(variant: ButtonVariant): string {
  switch (variant) {
    case "danger":
      return "bg-rose-600 text-white hover:bg-rose-500 active:scale-[0.99] disabled:bg-rose-600/40 disabled:text-white/60";
    case "secondary":
      return "border border-zinc-300 bg-white text-zinc-800 hover:bg-zinc-50 active:scale-[0.99] disabled:bg-zinc-100 disabled:text-zinc-400 dark:border-zinc-700 dark:bg-zinc-900 dark:text-zinc-100 dark:hover:bg-zinc-800 dark:disabled:bg-zinc-900/50 dark:disabled:text-zinc-600";
    case "primary":
    default:
      return "bg-blue-600 text-white hover:bg-blue-500 active:scale-[0.99] disabled:bg-blue-600/40 disabled:text-white/60";
  }
}

export function Button({
  children,
  type = "button",
  variant = "primary",
  disabled,
  isLoading,
  className,
  onClick,
  title,
}: ButtonProps) {
  const isDisabled = Boolean(disabled || isLoading);

  return (
    <button
      type={type}
      onClick={onClick}
      disabled={isDisabled}
      title={title}
      className={[
        "inline-flex items-center justify-center rounded-md px-3.5 py-2 text-sm font-medium transition-colors duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950 disabled:cursor-not-allowed",
        classesForVariant(variant),
        className ?? "",
      ].join(" ")}
    >
      {isLoading ? "Procesando…" : children}
    </button>
  );
}
