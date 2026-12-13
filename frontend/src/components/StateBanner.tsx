type StateBannerProps = {
  tone: "error" | "info" | "success";
  title: string;
  message?: string;
};

export function StateBanner({ tone, title, message }: StateBannerProps) {
  const classes =
    tone === "error"
      ? "border-rose-200 bg-rose-50 text-rose-800 dark:border-rose-900/40 dark:bg-rose-950/30 dark:text-rose-300"
      : tone === "success"
        ? "border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-900/40 dark:bg-emerald-950/30 dark:text-emerald-300"
        : "border-blue-200 bg-blue-50 text-blue-800 dark:border-blue-900/40 dark:bg-blue-950/30 dark:text-blue-300";

  return (
    <div className={["rounded-lg border p-4 text-sm", classes].join(" ")}>
      <div className="font-semibold">{title}</div>
      {message ? <div className="mt-1 opacity-90">{message}</div> : null}
    </div>
  );
}
